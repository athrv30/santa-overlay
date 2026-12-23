import bpy, sys, math, json, os, random
from mathutils import Vector as V, Matrix as M, Euler
from math import sin, cos, pi, radians
a = sys.argv[sys.argv.index('--')+1:]; NAME=a[0]; SEL=a[1]; OUT=os.path.abspath(a[2]); SPP=int(a[3])
random.seed(4)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene; col=sc.collection
def link(o,parent=None):
    col.objects.link(o)
    if parent: o.parent=parent
    return o
def empty(loc=(0,0,0),parent=None):
    o=bpy.data.objects.new('e',None); o.location=loc; return link(o,parent)
# ---------- materials
mats={}
def mat(n,c,rough=.5,metal=0,sheen=0,coat=0,sss=0,emit=0,bump=0,bscale=40,c2=None,cscale=6,trans=0,zgrad=None):
    if n in mats: return mats[n]
    m=bpy.data.materials.new(n); m.use_nodes=True; nt=m.node_tree; b=nt.nodes['Principled BSDF']; I=b.inputs
    I['Base Color'].default_value=(*c,1); I['Roughness'].default_value=rough; I['Metallic'].default_value=metal
    I['Sheen Weight'].default_value=sheen; I['Coat Weight'].default_value=coat; I['Coat Roughness'].default_value=.06
    I['Transmission Weight'].default_value=trans
    if sss: I['Subsurface Weight'].default_value=sss; I['Subsurface Radius'].default_value=(.05,.025,.015); 
    if emit: I['Emission Color'].default_value=(*c,1); I['Emission Strength'].default_value=emit
    tc=nt.nodes.new('ShaderNodeTexCoord')
    if bump:
        t=nt.nodes.new('ShaderNodeTexNoise'); t.inputs['Scale'].default_value=bscale; t.inputs['Detail'].default_value=6
        nt.links.new(tc.outputs['Object'],t.inputs['Vector']); u=nt.nodes.new('ShaderNodeBump'); u.inputs['Strength'].default_value=bump; u.inputs['Distance'].default_value=.02
        nt.links.new(t.outputs['Fac'],u.inputs['Height']); nt.links.new(u.outputs[0],I['Normal'])
    if c2:
        r=nt.nodes.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].color=(*c,1); r.color_ramp.elements[1].color=(*c2,1)
        if zgrad:
            s=nt.nodes.new('ShaderNodeSeparateXYZ'); g=nt.nodes.new('ShaderNodeMapRange'); g.inputs[1].default_value=zgrad[0]; g.inputs[2].default_value=zgrad[1]
            nt.links.new(tc.outputs['Object'],s.inputs[0]); nt.links.new(s.outputs[2],g.inputs[0]); nt.links.new(g.outputs[0],r.inputs[0])
        else:
            t=nt.nodes.new('ShaderNodeTexNoise'); t.inputs['Scale'].default_value=cscale; t.inputs['Detail'].default_value=5
            r.color_ramp.elements[0].position=.35; r.color_ramp.elements[1].position=.65
            nt.links.new(tc.outputs['Object'],t.inputs['Vector']); nt.links.new(t.outputs['Fac'],r.inputs[0])
        nt.links.new(r.outputs[0],I['Base Color'])
    mats[n]=m; return m
velvet=lambda:mat('velvet',(.30,.002,.005),.72,sheen=.05,bump=.35,bscale=22,c2=(.46,.004,.008),cscale=5)
fur=lambda:mat('fur',(.86,.84,.80),.7)
leather=lambda:mat('leather',(.018,.014,.013),.33,bump=.25,bscale=30)
skin=lambda:mat('skin',(.78,.42,.30),.48,sss=.25,bump=.08,bscale=60,c2=(.84,.50,.38),cscale=9)
gold=lambda:mat('gold',(.95,.60,.17),.24,metal=1)
chrome=lambda:mat('chrome',(.78,.80,.83),.14,metal=1)
steel=lambda:mat('steel',(.55,.58,.62),.34,metal=1,bump=.05,bscale=25)
wood=lambda:mat('wood',(.30,.13,.045),.5,bump=.3,bscale=35,c2=(.42,.20,.075),cscale=14)
lacq=lambda:mat('lacq',(.50,.004,.010),.28,coat=1)
snow=lambda:mat('snow',(.90,.94,1.0),.65,sss=.3,bump=.5,bscale=28)
black=lambda:mat('blackgloss',(.004,.004,.005),.08,coat=1)
rubber=lambda:mat('rubber',(.016,.016,.018),.75,bump=.3,bscale=30)
def glow(n,c,e): return mat('glow'+n,c,.3,emit=e)
# ---------- geometry
def meshobj(vs,fs,m,parent=None,smooth=True):
    me=bpy.data.meshes.new('m'); me.from_pydata(vs,[],fs); me.update()
    o=bpy.data.objects.new('o',me); me.materials.append(m)
    if smooth: me.shade_smooth()
    return link(o,parent)
def sph(c,r,rot=(0,0,0),nu=20,nv=12):
    if not hasattr(r,'__len__'): r=(r,r,r)
    R=Euler(rot).to_matrix(); vs=[];fs=[]
    for j in range(nv+1):
        for i in range(nu):
            p=V((sin(pi*j/nv)*cos(2*pi*i/nu)*r[0],sin(pi*j/nv)*sin(2*pi*i/nu)*r[1],cos(pi*j/nv)*r[2])); vs.append(R@p+V(c))
    for j in range(nv):
        for i in range(nu): fs.append((j*nu+i,(j+1)*nu+i,(j+1)*nu+(i+1)%nu,j*nu+(i+1)%nu))
    return vs,fs
def ell(c,r,m,parent=None,rot=(0,0,0)): 
    vs,fs=sph(c,r,rot,36,20); return meshobj(vs,fs,m,parent)
def chain(pts,rs,n=8):
    out=[]
    for k in range(len(pts)-1):
        for i in range(n+(k==len(pts)-2)):
            t=i/n; out.append((V(pts[k]).lerp(V(pts[k+1]),t),rs[k]*(1-t)+rs[k+1]*t))
    return out
def blob(parts,m,parent=None,vox=.018,sm=8,disp=0,dsize=.12):
    vs=[];fs=[]
    for p in parts:
        v,f=sph(*p); k=len(vs); vs+=v; fs+=[tuple(i+k for i in q) for q in f]
    o=meshobj(vs,fs,m); r=o.modifiers.new('r','REMESH'); r.mode='VOXEL'; r.voxel_size=vox; r.use_smooth_shade=True
    s=o.modifiers.new('s','SMOOTH'); s.iterations=sm; s.factor=.5
    if disp:
        t=bpy.data.textures.new('t','CLOUDS'); t.noise_scale=dsize; d=o.modifiers.new('d','DISPLACE'); d.texture=t; d.strength=disp; d.mid_level=.5
    dg=bpy.context.evaluated_depsgraph_get(); me=bpy.data.meshes.new_from_object(o.evaluated_get(dg)); col.objects.unlink(o)
    n=bpy.data.objects.new('b',me); me.shade_smooth()
    return link(n,parent)
def torus(c,R,r,m,parent=None,rot=(0,0,0),nu=48,nv=14):
    X=Euler(rot).to_matrix(); vs=[];fs=[]
    if not hasattr(R,'__len__'): R=(R,R)
    for i in range(nu):
        for j in range(nv):
            u=2*pi*i/nu;w=2*pi*j/nv; vs.append(X@V((cos(u)*(R[0]+r*cos(w)),sin(u)*(R[1]+r*cos(w)),r*sin(w)))+V(c))
            fs.append((i*nv+j,((i+1)%nu)*nv+j,((i+1)%nu)*nv+(j+1)%nv,i*nv+(j+1)%nv))
    return meshobj(vs,fs,m,parent)
def tube(pts,r,m,parent=None,rad=None,cyc=False,vec=False):
    c=bpy.data.curves.new('c','CURVE'); c.dimensions='3D'; c.bevel_depth=r; c.bevel_resolution=5; c.use_fill_caps=True; c.resolution_u=10
    s=c.splines.new('BEZIER'); s.bezier_points.add(len(pts)-1); s.use_cyclic_u=cyc
    for i,p in enumerate(pts):
        b=s.bezier_points[i]; b.co=p; b.handle_left_type=b.handle_right_type='VECTOR' if vec else 'AUTO'; b.radius=rad[i] if rad else 1
    c.materials.append(m); return link(bpy.data.objects.new('c',c),parent)
def prism(pts,y,w,bev,m,parent=None,corner=False):  # x/z outline, centred at y, total width w
    c=bpy.data.curves.new('p','CURVE'); c.dimensions='2D'; c.fill_mode='BOTH'; c.extrude=max(0,w/2-bev); c.bevel_depth=bev; c.bevel_resolution=6; c.offset=-bev; c.resolution_u=12
    s=c.splines.new('BEZIER'); s.bezier_points.add(len(pts)-1); s.use_cyclic_u=True
    for i,p in enumerate(pts):
        b=s.bezier_points[i]; b.co=(p[0],p[1],0); t='VECTOR' if corner or len(p)>2 else 'AUTO'; b.handle_left_type=b.handle_right_type=t
    c.materials.append(m); o=bpy.data.objects.new('p',c); o.rotation_euler=(pi/2,0,0); o.location=(0,y,0); return link(o,parent)
def box(c,s,m,parent=None,bev=.02,rot=(0,0,0)):
    x,y,z=[q/2 for q in s]; vs=[(i*x,j*y,k*z) for i in(-1,1) for j in(-1,1) for k in(-1,1)]
    fs=[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)]
    o=meshobj(vs,fs,m,parent,False); o.location=c; o.rotation_euler=rot; b=o.modifiers.new('b','BEVEL'); b.width=bev; b.segments=4; return o
def band(o,c,n,w,t,m,parent=None,N=72,R=1.2):   # strap that hugs the surface of o in the plane through c with normal n
    n=V(n).normalized(); x=n.orthogonal().normalized(); y=n.cross(x); c=V(c); vs=[]; fs=[]; pts=[]
    for i in range(N):
        d=x*cos(2*pi*i/N)+y*sin(2*pi*i/N); row=[]
        for s in(-1,1):
            q=c+n*s*w/2; ok,p,_,_=o.ray_cast(q+d*R,-d); p=p if ok else q+d*.1; row.append((p-q).length)
        L=max(row); pts.append(c+d*(L+t))
        for s in(-1,1): vs+=[c+n*s*w/2+d*(L-.01),c+n*s*w/2+d*(L+t)]
    for i in range(N):
        a0=i*4;b0=((i+1)%N)*4; fs+=[(a0+1,b0+1,b0+3,a0+3),(a0,b0,b0+1,a0+1),(a0+2,a0+3,b0+3,b0+2)]
    meshobj(vs,fs,m,parent); return pts
def hair(o,m,n,L,r=.0035,kids=12,down=0,rnd=.25,clump=.25,seed=1,x=0):
    if m.name not in [q.name for q in o.data.materials if q]: o.data.materials.append(m)
    ps=o.modifiers.new('h','PARTICLE_SYSTEM').particle_system; s=ps.settings; ps.seed=seed
    s.type='HAIR'; s.count=n; s.hair_length=L; s.use_advanced_hair=True; nf=s.normal_factor
    s.object_align_factor=(x*nf,0,-down*nf); s.factor_random=rnd*nf; s.hair_step=4; s.render_step=4; s.display_step=3
    s.child_type='INTERPOLATED'; s.rendered_child_count=kids; s.child_percent=1; s.clump_factor=clump; s.roughness_2=.02; s.roughness_endpoint=.02; s.child_length=1
    s.root_radius=1; s.tip_radius=.25; s.radius_scale=r; s.material=len(o.data.materials)
    return o
def aim(o,p,q): 
    d=V(q)-V(p); o.matrix_world=M.Translation(V(p))@d.to_track_quat('Z','Y').to_matrix().to_4x4()
def ik(s,h,l1,l2,pole):
    s=V(s);h=V(h);d=h-s;L=min(d.length,(l1+l2)*.999);d.normalize();h=s+d*L
    c=(l1*l1+L*L-l2*l2)/(2*l1*L); c=max(-1,min(1,c)); pl=V(pole); pl=(pl-d*pl.dot(d)).normalized()
    return s+d*l1*c+pl*l1*math.sqrt(1-c*c),h
# ---------- Santa
class Santa:
    def __init__(s,root,legs=True,asleep=False):
        s.root=root; s.t=t=empty((0,0,.62),root); K=lambda o:(setattr(o,'location',(0,0,-.62)),o)[1]
        coat=blob([((.05,0,.92),(.33,.32,.30)),((0,0,1.14),(.235,.27,.2))]+[((0,0,z),(.29+.10*(.92-z),.29+.10*(.92-z),.07)) for z in(.62,.67,.72,.77,.82,.88)],velvet(),None,.02,6,.035,.16)
        K(coat).parent=t
        hem=torus((0.01,0,.60),(.315,.315),.055,fur()); hair(hem,fur(),900,.045,kids=14); K(hem).parent=t
        pts=[]
        for i in range(12):
            z=1.22-.6*i/11; ok,p,_,_=coat.ray_cast(V((1.5,0,z)),V((-1,0,0))); pts.append((p,.038) if ok else ((.3,0,z),.04))
        st=blob(pts,fur(),None,.014,4); hair(st,fur(),500,.035,kids=12); K(st).parent=t
        g=empty((0,0,-.62),t)
        band(coat,(0.03,0,.84),(0,0,1),.085,.018,leather(),g)
        ok,p,_,_=coat.ray_cast(V((1.5,0,.84)),V((-1,0,0))); fx=p.x+.045
        tube([(fx,-.075,.78),(fx,.075,.78),(fx,.075,.90),(fx,-.075,.90)],.014,gold(),g,cyc=True,vec=True); box((fx,0,.84),(.02,.1,.018),gold(),g,.005)
        col_=torus((.03,0,1.27),(.15,.17),.045,fur(),None,(0,radians(12),0)); hair(col_,fur(),500,.04,kids=12); K(col_).parent=t
        h=s.h=empty((0.02,0,.70),t); H=lambda o:(setattr(o,'location',(-.02,0,-1.32)),setattr(o,'parent',h),o)[2]
        H(blob([((.06,0,1.43),(.145,.135,.155)),((.15,.06,1.40),(.055,.05,.045)),((.15,-.06,1.40),(.055,.05,.045)),((.17,0,1.45),(.035,.03,.05)),((.215,0,1.415),(.036,.036,.032)),((.15,0,1.49),(.05,.10,.025))],skin(),None,.009,4))
        for y in(-.055,.055):
            if asleep:
                H(ell((.176,y,1.457),(.029,.029,.027),skin())); H(tube([(.198,y*.62,1.452),(.206,y*1.02,1.444),(.188,y*1.42,1.452)],.0045,mat('lash',(.05,.02,.015),.6)))
            else: H(ell((.176,y,1.457),(.026,.026,.026),mat('eyew',(.85,.85,.85),.1,coat=1))); H(ell((.196,y*1.03,1.457),(.011,.0155,.0165),mat('iris',(.03,.06,.12),.05,coat=1)))
            H(blob(chain([(.187,y*.55,1.476),(.183,y*1.0,1.482),(.165,y*1.45,1.472)],[.008,.010,.006]),skin(),None,.004,2))
            b=blob(chain([(.196,y*.5,1.497),(.188,y*1.05,1.508),(.165,y*1.6,1.497)],[.012,.014,.009]),fur(),None,.007,2); H(hair(b,fur(),160,.018,.0022,6,.2,.2))
            mu=blob(chain([(.222,y*.12,1.383),(.217,y*.9,1.372),(.180,y*1.9,1.352),(.150,y*2.3,1.365)],[.020,.026,.018,.007]),fur(),None,.008,3); H(hair(mu,fur(),420,.045,.0024,9,.9,.15,.4))
        H(ell((.196,0,1.345),(.016,.028,.010),mat('lip',(.55,.12,.10),.4)))
        be=blob([((.09,0,1.30),(.105,.130,.07)),((.135,0,1.25),(.095,.125,.10)),((.16,0,1.16),(.075,.095,.10)),((.17,0,1.09),(.05,.06,.07)),((.035,.125,1.385),(.03,.02,.07)),((.035,-.125,1.385),(.03,.02,.07))],fur(),None,.012,5)
        H(hair(be,fur(),2600,.075,.0026,12,1.3,.18,.45))
        ha=blob([((-.065,0,1.42),(.12,.142,.13)),((-.08,0,1.34),(.11,.13,.08))],fur(),None,.014,4); H(hair(ha,fur(),1200,.06,.0026,10,1.2,.18,.4))
        H(blob(chain([(.028,0,1.57),(.015,0,1.66),(-.03,-.01,1.74),(-.12,-.03,1.77),(-.20,-.05,1.70),(-.235,-.07,1.60)],[.150,.125,.092,.066,.046,.028]),velvet(),None,.013,5,.02,.10))
        bd=torus((.03,0,1.560),(.138,.136),.038,fur(),None,(0,radians(-12),0)); H(hair(bd,fur(),900,.032,kids=14))
        pm=ell((-.24,-.075,1.555),.05,fur()); H(hair(pm,fur(),500,.045,kids=12,rnd=.1))
        s.arm=[]; s.leg=[]
        for i in(0,1):
            u=blob(chain([(0,0,0),(0,0,.30)],[.108,.088]),velvet(),root,.014,4,.02,.07); f=blob(chain([(0,0,0),(0,0,.25)],[.088,.078]),velvet(),root,.014,4,.018,.06)
            c=torus((0,0,.25),.062,.036,fur(),f); hair(c,fur(),420,.036,kids=12)
            sg=1 if i else -1
            gl=blob([((0,0,.05),(.062,.052,.065)),((.0,0,.11),(.064,.055,.055)),((.03,.0,.145),(.048,.056,.04)),((.065,0,.08),(.027,.03,.045))],leather(),root,.008,4)
            s.arm.append((u,f,gl))
            if legs:
                th=blob(chain([(0,0,0),(0,0,.27)],[.135,.115]),velvet(),root,.016,4,.02,.08); sh=blob(chain([(0,0,0),(0,0,.22)],[.112,.095]),velvet(),root,.016,4,.02,.08)
                bt=empty((0,0,0),root); blob(chain([(0,0,.21),(0,0,.05)],[.092,.082])+[((.05,0,.045),(.11,.075,.055)),((.10,0,.05),(.085,.074,.05))],leather(),bt,.010,4)
                blob([((.055,0,.004),(.135,.08,.016)),((-.03,0,.012),(.06,.07,.022))],rubber(),bt,.010,2); cf=torus((0,0,.215),.082,.036,fur(),bt); hair(cf,fur(),420,.036,kids=12)
                s.leg.append((th,sh,bt))
    def pose(s,hands,feet=None,lean=0,head=(0,0),dz=0):
        s.t.rotation_euler=(0,lean,0); s.t.location=(0,0,.62+dz); s.h.rotation_euler=(0,head[0],head[1]); bpy.context.view_layer.update()
        R=s.root.matrix_world; T=s.t.matrix_world
        for i,(u,f,g) in enumerate(s.arm):
            sg=1 if i else -1; a=T@V((.0,sg*.235,.545)); e,h=ik(a,R@V(hands[i][0]),.31,.30,R.to_3x3()@V(hands[i][1] if len(hands[i])>1 else (-.4,sg*.6,-1)))
            aim(u,a,e); aim(f,e,h); aim(g,e+(h-e)*.93,h+(h-e)*.5); s.hand=getattr(s,'hand',{}); s.hand[i]=h+(h-e).normalized()*.10
        for i,(th,sh,bt) in enumerate(s.leg):
            sg=1 if i else -1; x,z,rot=feet[i]; hp=R@V((0,sg*.125,.60+dz)); an=R@V((x,sg*.135,z+.2)); k,an=ik(hp,an,.24,.24,R.to_3x3()@V((1,0,0)))
            aim(th,hp,k); aim(sh,k,an); bt.location=(x,sg*.135,z); bt.rotation_euler=(0,rot,0)
def snowblob(parts,parent=None,vox=.03,d=.06,ds=.2): return blob(parts,snow(),parent,vox,5,d,ds)
def gift(c,s,m1,m2,parent,rot):
    g=empty(c,parent); g.rotation_euler=rot; box((0,0,0),s,m1,g,.012); box((0,0,0),(s[0]*1.02,s[1]*.18,s[2]*1.02),m2,g,.004); box((0,0,0),(s[0]*.18,s[1]*1.02,s[2]*1.02),m2,g,.004)
    for r in(-1,1): torus((r*.05,0,s[2]/2+.03),(.045,.02),.012,m2,g,(pi/2,0.5*r,0))
def bulbs(pts,parent,r=.026):
    cs=[('r',(1,.05,.03)),('y',(1,.55,.08)),('b',(.08,.35,1)),('g',(.08,.9,.2))]; pt=[]
    for i,p in enumerate(pts): n,c=cs[i%4]; ell(p,r,glow(n,c,3.2),parent)
# ---------- scenes: return (per-frame function, frame count, view box u0 u1 v0 v1, px/unit, yaw, marks)
def S_shovel():
    r=empty(); s=Santa(r); g=empty(); top=(.30,-.04,1.02); tip=(.93,-.04,.10)
    tube([top,V(top).lerp(V(tip),.5),tip],.017,wood(),g); tube([(.27,-.12,1.045),(.27,.04,1.045)],.018,leather(),g)
    vs=[];fs=[]
    for i in range(9):
        for j in range(9):
            u=i/8;w=j/8-.5; vs.append((.88+.30*u,w*.48-.04,.035+.20*(1-u)**2.2+.05*(abs(w)*2)**4))
    fs=[(i*9+j,(i+1)*9+j,(i+1)*9+j+1,i*9+j+1) for i in range(8) for j in range(8)]
    b=meshobj(vs,fs,steel(),g); so=b.modifiers.new('s','SOLIDIFY'); so.thickness=.014
    snowblob([((1.07,-.04,.13),(.13,.21,.08)),((1.13,-.12,.11),(.11,.12,.07)),((1.03,.04,.17),(.10,.12,.07)),((1.17,.03,.09),(.10,.13,.06))],g,.018,.07,.07)
    def f(k,n):
        p=2*pi*k/n; ft=[]
        for i in(0,1):
            q=(k/n+i*.5)%1
            if q<.5: x=.20-.8*q; z=0; ro=0
            else: e=(q-.5)*2; x=-.20+.4*(e*e*(3-2*e)); z=.09*sin(pi*e); ro=.35*sin(pi*e)*(1-1.6*e)
            ft.append((x,z,ro))
        d=.018*cos(2*p); g.location=(.03*sin(2*p),0,0); A=V(top);B=V(tip); o=V(g.location)
        s.pose([(A.lerp(B,.16)+o+V((-.02,-.05,.0)),),(A.lerp(B,.48)+o+V((-.02,.06,.02)),)],ft,.24+.02*sin(2*p),(-.10+.03*sin(p),-.42),d-.025)
    return f,16,(-.75,1.4,-.12,1.95),150,24,{}
def deerbuild(root,red):
    c=lambda:mat('hide',(.52,.36,.23),.75,c2=(.20,.095,.045),zgrad=(.72,1.12)); dark=mat('hidedark',(.13,.065,.035),.75,bump=.5,bscale=60)
    b=empty((0,0,0),root)
    body=blob([((0,0,1.0),(.42,.20,.225)),((.30,0,1.01),(.25,.185,.26)),((-.34,0,1.03),(.27,.195,.235)),((.05,0,.9),(.3,.15,.16))]+chain([(.40,0,1.10),(.60,0,1.29),(.78,0,1.50)],[.185,.135,.098])+chain([(.80,0,1.52),(.90,0,1.505),(1.03,0,1.45),(1.10,0,1.425)],[.112,.10,.068,.056])+[((-.28,-.12,.93),(.17,.09,.2)),((-.28,.12,.93),(.17,.09,.2)),((.33,-.12,.93),(.12,.07,.18)),((.33,.12,.93),(.12,.07,.18))],c(),b,.02,6)
    hair(body,c(),5200,.040,.0026,8,.25,.10,.2,x=-1.2)
    ru=blob([((.46,0,1.04),(.15,.14,.20)),((.56,0,1.18),(.12,.12,.15))],mat('ruff',(.66,.55,.43),.8),b,.018,5); hair(ru,mats['ruff'],1500,.09,.0028,9,1.2,.15,.4)
    tl=blob([((-.60,0,1.10),(.07,.045,.09))],mats['ruff'],b,.012,2); hair(tl,mats['ruff'],400,.07,.0028,8,.6)
    n=ell((1.135,0,1.445),(.045,.05,.040),glow('nose',(1,.03,.02),2.2) if red else black(),b)
    for y in(-1,1):
        ell((.905,y*.088,1.545),(.021,.014,.021),black(),b)
        e=blob([((.755,y*.17,1.60),(.035,.095,.045),(y*.45,0,-y*.35))],c(),b,.01,3); hair(e,c(),260,.03,.0024,6)
        an=mat('antler',(.36,.23,.12),.6,bump=.5,bscale=30,c2=(.62,.48,.32),cscale=5)
        tube([(.79,y*.055,1.59),(.68,y*.17,1.78),(.62,y*.31,1.98),(.70,y*.40,2.17),(.86,y*.40,2.30)],.026,an,b,[1.15,1,.85,.65,.25])
        for P in([(.74,y*.10,1.68),(.88,y*.14,1.75),(1.0,y*.13,1.86)],[(.63,y*.27,1.92),(.76,y*.34,1.99),(.86,y*.33,2.09)],[(.64,y*.35,2.06),(.54,y*.42,2.16),(.52,y*.44,2.27)],[(.76,y*.41,2.23),(.72,y*.46,2.33),(.74,y*.47,2.41)]): tube(P,.019,an,b,[1,.75,.25])
    rs=mat('strap',(.45,.008,.012),.42,coat=.4)
    pts=band(body,(.02,0,1.0),(1,0,.05),.065,.045,rs,b); p2=band(body,(.47,0,1.14),(.75,0,.62),.06,.075,rs,b)
    for p in p2[::5]: ell(p,.030,gold(),b)
    for p in pts[::9]: ell(p,.020,gold(),b)
    tube([(.42,-.24,1.06),(.2,-.255,1.03),(0,-.26,1.02),(-.3,-.25,1.02),(-.62,-.22,1.0)],.014,rs,b)
    legs=[]
    for i,(x,z) in enumerate([(.33,.88),(.33,.88),(-.38,.92),(-.38,.92)]):
        y=-.12 if i%2==0 else .12; fr=i<2
        u=blob(chain([(0,0,0),(0,0,.20),(0,0,.40)],[.095 if fr else .125,.066 if fr else .085,.046]),c() if 0 else mat('hideleg',(.21,.10,.05),.8,bump=.6,bscale=70),b,.012,4)
        l=blob(chain([(0,0,0),(0,0,.05),(0,0,.34),(0,0,.38)],[.047,.038,.027,.036]),dark,b,.009,3)
        h=blob([((0,0,0),(.034,.036,.03)),((.02,0,-.04),(.045,.04,.026))],black(),b,.008,2); legs.append((u,l,h,x,y,z,fr))
    return b,legs
def S_deer(red=False):
    r=empty(); b,legs=deerbuild(r,red); mk={'nose':(1.14,0,1.445),'front':(.45,-.24,1.06),'back':(-.62,-.22,1.0)}
    def f(k,n):
        p=2*pi*k/n; b.rotation_euler=(0,.05*sin(p+.5),0); b.location=(0,0,.03*sin(p)); bpy.context.view_layer.update(); B=b.matrix_world
        for i,(u,l,h,x,y,z,fr) in enumerate(legs):
            q=p+(0 if fr else pi*.95)+(.55 if i%2 else 0); up=max(0,cos(q))
            a1=(.72 if fr else .62)*sin(q)+(.10 if fr else .12); a2=a1-((.10+1.25*up) if fr else (.42+.75*up))
            A=V((x,y,z)); K=A+V((sin(a1),0,-cos(a1)))*.42; F=K+V((sin(a2),0,-cos(a2)))*.40
            aim(u,B@A,B@K); aim(l,B@K,B@F); h.matrix_world=B@M.Translation(F)@Euler((0,-a2*.8,0)).to_matrix().to_4x4()
    return f,12,(-1.1,1.55,-.05,2.5),130,16,mk
def S_sleigh():
    top=[(-1.18,1.22),(-1.02,1.27),(-.80,1.12),(-.62,.86),(-.34,.78),(.10,.79),(.55,.80),(.86,.88),(1.12,1.10)]
    bot=[(1.20,1.02),(1.10,.62),(.82,.37),(.40,.30),(-.45,.30),(-.86,.40),(-1.03,.74)]
    for y in(-.44,.44):
        prism(top+bot,y,.07,.03,lacq()); s=-1 if y<0 else 1; Y=y+s*.045
        tube([(p[0],y,p[1]+.012) for p in top],.030,gold())
        tube([(-1.0,Y,.95),(-.86,Y,.52),(-.45,Y,.38),(.40,Y,.38),(.78,Y,.44),(1.02,Y,.66),(1.08,Y,.92)],.010,gold())
        for cx,sg in((-.45,1),(.42,-1)):
            tube([(cx+sg*(.42-.075*i)*0+sg*.30*(1-i/16)*cos(i*.62)-0,Y,.585+.135*(1-i/18)*sin(i*.62)) for i in range(15)],.011,gold())
        ell((0,Y,.585),(.05,.02,.05),gold())
        tube([(-1.25,y,.06),(-.6,y,.04),(.4,y,.04),(1.05,y,.07),(1.45,y,.28),(1.50,y,.58),(1.32,y,.72),(1.20,y,.60),(1.29,y,.50)],.034,gold())
        for x in(-.70,-.05,.62): tube([(x-.05,y,.33),(x+.02,y,.2),(x,y,.05)],.022,gold())
    prism([(-1.0,.95),(-.72,.78),(-.4,.62),(.55,.62),(1.12,.98),(1.08,.62),(.82,.38),(.4,.31),(-.45,.31),(-.86,.41)],0,.86,.02,mat('inner',(.16,.01,.01),.7))
    prism([(-1.12,1.2),(-1.02,1.26),(-.86,1.14),(-.72,.86),(-.80,.70),(-.98,.74)],0,.84,.03,lacq())
    snowblob([((x+.09,-.44,z+.025),(.09,.055,.035)) for x,z in top[0:2]]+[((x,-.44,.835),(.09,.05,.03)) for x in(-.35,-.2,-.05)]+[((x,.44,.85),(.1,.05,.035)) for x in(.4,.55,.7)],None,.016,.03,.08)
    sack=mat('sack',(.045,.13,.055),.85,sheen=.3,bump=.4,bscale=50); blob([((-.52,.05,.98),(.34,.36,.34)),((-.52,.05,1.20),(.27,.28,.2))],sack,None,.02,6,.07,.17)
    torus((-.52,.05,1.36),(.21,.22),.045,sack)
    G=mat('gg',(.02,.22,.07),.3,coat=.6);W=mat('gw',(.8,.8,.78),.4,coat=.3);Bq=mat('gb',(.03,.12,.42),.3,coat=.6);Y_=gold();Rr=lacq()
    gift((-.63,-.09,1.47),(.26,.24,.26),G,Y_,None,(.1,-.25,.3)); gift((-.38,.02,1.50),(.22,.22,.30),Bq,W,None,(0,.2,-.2)); gift((-.55,.20,1.60),(.24,.2,.24),W,Rr,None,(.1,.1,.5)); gift((-.80,.05,1.40),(.2,.2,.2),Rr,Y_,None,(0,-.5,.1))
    for x,y,a_ in((-.28,-.10,.25),(-.72,.16,-.3)):
        e=empty((x,y,1.40)); e.rotation_euler=(0,a_,.4); P=[V((0,0,0)),V((0,0,.18)),V((0,0,.36)),V((.05,0,.44)),V((.12,0,.42)),V((.14,0,.34))]
        tube(P,.024,mat('gw',(.8,.8,.78)),e)
        for i in range(7): torus((0,0,.03+i*.05),.014,.0145,Rr,e,(.5,0,0),20,8)
    r=empty((.12,-.02,.12)); s=Santa(r,False)
    tube([(.62,-.16,1.10),(.95,-.17,1.14),(1.55,-.2,1.05)],.010,mat('strap',(.45,.008,.012),.42)); 
    def f(k,n):
        p=2*pi*k/n; s.pose([((.47+.05*sin(p),-.40,1.52+.02*cos(p)),(-.3,-1,-.7)),((.50,.12,.98+.025*sin(p)),)],None,.03*sin(p),(.02*sin(p),-.48),.0)
    return f,12,(-1.5,1.75,-.12,2.05),130,16,{'rein':(1.55,-.2,1.05)}
def pine(pts,parent,r,L,n,dens=10):
    g=mat('needle',(.012,.075,.025),.6,c2=(.03,.15,.045),cscale=8); o=blob(chain(pts,[r]*len(pts),4),g,parent,.02,2); return hair(o,g,n,L,.0042,dens,.15,.5,.1)
def S_scaffold():
    R=lacq(); box((0,0,-.045),(2.5,.86,.09),R,None,.02); 
    for y in(-.30,-.1,.1,.30): box((0,y,.008),(2.42,.18,.02),wood(),None,.006)
    for y in(-.435,): box((0,y,-.045),(2.52,.02,.03),gold(),None,.005)
    for x in(-1.17,1.17):
        for y in(-.38,.38): tube([(x,y,0),(x,y,.4),(x,y,.80)],.030,R); ell((x,y,.84),.052,gold())
        tube([(x,-.38,.66),(x,0,.66),(x,.38,.66)],.02,R); torus((x,0,.72),.05,.014,gold(),None,(pi/2,0,0))
    for y in(-.38,.38): tube([(-1.17,y,.66),(0,y,.66),(1.17,y,.66)],.020,R)
    tube([(-1.17,.38,.35),(0,.38,.35),(1.17,.38,.35)],.016,R)
    P=[(-1.17+2.34*i/24,-.40,.655-.13*abs(sin(i*pi/8))) for i in range(25)]; pine(P,None,.030,.075,1700); 
    bulbs([(p[0],-.475,p[2]-.02) for p in P[1::2]],None,.024)
    for i,x in enumerate((-1.17,-.39,.39,1.17)):
        for s in(-1,1): blob(chain([(x,-.47,.64),(x+s*.08,-.48,.68),(x+s*.11,-.48,.62),(x,-.47,.63)],[.02,.028,.025,.02]),R,None,.01,2)
        tube([(x,-.47,.63),(x-.04,-.48,.54),(x-.06,-.48,.47)],.014,R); tube([(x,-.47,.63),(x+.04,-.48,.54),(x+.05,-.48,.48)],.014,R)
    snowblob([((x,-.42,.0),(.13,.05,.045)) for x in(-1.1,-.95,-.8,-.35,-.2,.35,.5,1.05)]+[((x,.2,.02),(.2,.15,.05)) for x in(-.95,-.6,.95)],None,.018,.05,.09)
    for i in range(16): x=-1.18+i*.157; L=.07+.09*random.random(); tube([(x,-.425,-.08),(x,-.425,-.08-L/2),(x,-.425,-.08-L)],.016,mat('ice',(.8,.9,1),.06,coat=1,trans=.6),None,[1,.6,.1])
    bk=empty((.86,-.08,.02)); vs=[];N=32
    for z,q in((0,.105),(.24,.14),(.235,.13),(.02,.098)): vs+=[(q*cos(2*pi*i/N),q*sin(2*pi*i/N),z) for i in range(N)]
    meshobj(vs,[(j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i) for j in range(3) for i in range(N)],steel(),bk); torus((0,0,.24),.138,.008,steel(),bk); snowblob([((0,0,.21),(.12,.12,.06))],bk,.014,.03,.06)
    r=empty((-.12,.0,.02)); r.rotation_euler=(0,0,radians(-44)); s=Santa(r); q=empty()
    tube([(0,0,-.10),(0,0,.1),(0,0,.26)],.015,wood(),q); box((0,0,.28),(.34,.03,.035),steel(),q,.006); box((0,-.004,.31),(.36,.012,.035),rubber(),q,.003)
    def f(k,n):
        p=2*pi*k/n; hw=V((.27+.09*cos(p),-.42,1.42+.10*sin(p))); inv=r.matrix_world.inverted()
        s.pose([(inv@hw,(-.2,-.8,-1)),((.34,.25,.80),)],[(.04,0,0),(-.05,0,0)],.03+.03*cos(p),(-.05,-.12+.12*cos(p)),0)
        q.location=s.hand[0]+V((0,-.01,.0)); q.rotation_euler=(.12,.35*cos(p)+.15,0)
    return f,16,(-1.5,1.5,-.32,1.95),140,14,{'l':(-1.17,0,.77),'r':(1.17,0,.77)}
def S_truck():
    R=lacq(); C=chrome(); K=mat('under',(.02,.02,.022),.6); gl=mat('glass',(.02,.035,.05),.04,coat=1); W=.74
    box((-.1,0,.52),(4.5,1.1,.16),K,None,.03)
    # cab, hood
    prism([(-.55,.55,1),(-.60,1.35),(-.56,2.02),(-.38,2.30),(0,2.36),(.38,2.30),(.60,2.02),(.80,1.50),(.84,.55,1)],0,1.52,.13,R)
    prism([(.70,.55,1),(.70,1.46),(1.1,1.50),(1.65,1.44),(2.02,1.30),(2.16,1.02),(2.16,.55,1)],0,1.06,.17,R)
    prism([(-.43,1.50),(-.44,2.0),(-.30,2.14),(0,2.17),(.28,2.13),(.42,1.97),(.60,1.52),(.1,1.49)],-.765,.03,.012,gl)
    tube([(-.43,-.775,1.50),(-.44,-.775,2.0),(-.30,-.775,2.14),(0,-.775,2.17),(.28,-.775,2.13),(.42,-.775,1.97),(.60,-.775,1.52),(.1,-.775,1.49)],.018,C,cyc=True,vec=True); tube([(.30,-.78,1.52),(.29,-.78,1.8),(.28,-.78,2.11)],.012,C)
    # windscreen
    a0=V((.795,0,1.56));a1=V((.50,0,2.18)); ws=[(a0.x,-.56,a0.z),(a0.x,.56,a0.z),(a1.x,.47,a1.z),(a1.x,-.47,a1.z)]
    o=meshobj([V(p)+V((.045,0,.02)) for p in ws],[(0,1,2,3)],gl,None,False); tube([V(p)+V((.045,0,.02)) for p in ws],.018,C,cyc=True,vec=True); tube([a0+V((.05,0,.02)),a0.lerp(a1,.5)+V((.05,0,.02)),a1+V((.05,0,.02))],.012,C)
    # door seam, handle, mirror
    for P in([(-.47,.62),(-.47,1.42)],[(.66,.62),(.66,1.42)]): tube([(p[0],-.766,p[1]) for p in P],.007,K)
    tube([(-.36,-.79,1.30),(-.28,-.80,1.31),(-.18,-.79,1.30)],.022,C); tube([(.66,-.77,1.50),(.74,-.88,1.60),(.76,-.93,1.68)],.012,C); ell((.77,-.95,1.74),(.03,.085,.075),C)
    # bed
    for y in(-.70,.70): box((-1.62,y,1.02),(1.98,.08,.72),R,None,.03); tube([(-2.60,y,1.40),(-1.6,y,1.40),(-.64,y,1.40)],.042,R)
    for z in(.86,1.05,1.24): tube([(-2.52,-.745,z),(-1.6,-.745,z),(-.72,-.745,z)],.014,R)
    box((-2.58,0,1.02),(.07,1.42,.72),R,None,.03); box((-1.62,0,.74),(1.95,1.36,.08),K); tube([(-2.6,-.7,1.4),(-2.6,0,1.4),(-2.6,.7,1.4)],.042,R)
    # fenders, boards, wheels
    wheels=[]
    for y in(-1,1):
        for x in(-1.5,1.5):
            blob([((x+.60*cos(t),y*.80,.43+.60*sin(t)),(.115,.20,.115)) for t in[pi*(-.02+1.04*i/22) for i in range(23)]],R,None,.024,8)
            prism([(x-.5,.5),(x-.35,.86),(x,1.0),(x+.35,.86),(x+.5,.5)],y*.72,.12,.02,K)
            w=empty((x,y*.80,.43)); wheels.append(w); torus((0,0,0),(.315,.315),.115,rubber(),w,(pi/2,0,0),64,18)
            torus((0,y*.098,0),(.30,.30),.022,mat('ww',(.75,.74,.70),.6),w,(pi/2,0,0),64,10); ell((0,0,0),(.235,.085,.235),R,w); ell((0,y*.055,0),(.125,.065,.125),C,w); torus((0,y*.07,0),(.215,.215),.016,C,w,(pi/2,0,0))
            for i in range(6): ell((.165*cos(i*pi/3),y*.075,.165*sin(i*pi/3)),(.022,.03,.022),C,w)
        box((0,y*.84,.50),(1.75,.26,.06),K,None,.025); tube([(-.86,y*.965,.51),(0,y*.965,.51),(.86,y*.965,.51)],.02,C)
        ell((1.93,y*.68,1.16),(.20,.145,.15),R); ell((2.06,y*.68,1.16),(.09,.128,.128),C); ell((2.10,y*.68,1.16),(.07,.108,.108),glow('head',(1,.82,.50),3.5))
    # grille + bumper
    for i in range(9): yy=-.36+i*.09; tube([(2.14,yy,.62),(2.175,yy,.9),(2.13,yy,1.20)],.017,C)
    tube([(2.14,-.42,.6),(2.17,-.42,.95),(2.10,-.30,1.25),(2.10,.30,1.25),(2.17,.42,.95),(2.14,.42,.6)],.024,C)
    tube([(2.2,-.98,.52),(2.36,-.6,.52),(2.40,0,.52),(2.36,.6,.52),(2.2,.98,.52)],.065,C); tube([(-2.72,-.8,.55),(-2.76,0,.55),(-2.72,.8,.55)],.055,C)
    ell((-2.63,-.62,.92),(.03,.05,.08),glow('tail',(1,.03,.02),1.5))
    # plough
    Y=mat('plough',(.85,.38,.02),.38,coat=.5,bump=.1,bscale=9); vs=[];n=14
    for i in range(n+1):
        t=i/n
        for j in range(17): w=j/8-1; vs.append((2.98-.20*sin(t*pi)+.22*t*t-.10*w,w*1.12,.04+.86*t))
    pl=meshobj(vs,[(i*17+j,i*17+j+1,(i+1)*17+j+1,(i+1)*17+j) for i in range(n) for j in range(16)],Y); s=pl.modifiers.new('s','SOLIDIFY'); s.thickness=.05
    for y in(-.45,.45): tube([(2.2,y,.42),(2.5,y,.36),(2.84,y,.36)],.045,K)
    snowblob([((3.18+.10*cos(i*2.4),-1.05+i*.13,.13+.07*sin(i*1.7)),(.27,.19,.20+.07*sin(i*2.1))) for i in range(17)]+[((3.42,-.9+i*.2,.06),(.2,.17,.1)) for i in range(10)],None,.03,.16,.13)
    # snow caps
    snowblob([((-.28+.11*i,y,2.36-.012*(i-3)**2*.6),(.17,.19,.075)) for i in range(5) for y in(-.42,-.15,.15,.42)],None,.025,.06,.2)
    snowblob([((1.0+.13*i,y,1.50-.010*i*i*.35),(.15,.14,.05)) for i in range(6) for y in(-.22,0,.22)],None,.022,.05,.18)
    snowblob([((-1.5+.42*cos(t)*1.0,-.86,.52+.60*sin(t)),(.13,.13,.05)) for t in(pi*.40,pi*.5,pi*.6)]+[((1.5+.42*cos(t),-.86,.52+.60*sin(t)),(.13,.13,.05)) for t in(pi*.42,pi*.52,pi*.62)]+[((-2.4+.16*i,-.70,1.44),(.12,.06,.035)) for i in range(5)],None,.02,.04,.12)
    # tree
    T=empty((-1.55,0,.85)); g=mat('needle',(.012,.075,.025),.6,c2=(.03,.15,.045),cscale=8); tube([(0,0,-.1),(0,0,1),(0,0,2.6)],.06,wood(),T,[1,.7,.2])
    rnd=random.Random(3); tips=[]
    for lv in range(15):
        z=.42+lv*.158; Rr=.80*(1-lv/15.5)+.05; nb=max(5,int(15*(1-lv/18)))
        parts=[]
        for i in range(nb):
            t=2*pi*(i+rnd.random()*.5)/nb+lv; L=Rr*(.88+.24*rnd.random()); e=(L*cos(t),L*sin(t),z-.20*L-.03); parts+=chain([(0,0,z+.05),(L*.55*cos(t),L*.55*sin(t),z+.0),e],[.030,.026,.016],5)
            tips.append(e)
        o=blob(parts,g,T,.02,1); hair(o,g,1500,.11,.0052,9,.1,.6,.05,seed=lv)
    fr=[p for p in tips if (p[1]<.12 or p[0]>.3) and p[2]>.66]; rnd.shuffle(fr)
    bulbs([V(p)*1.0+V((0,-.03,-.02)) for p in fr[:34]],T,.036)
    bm=[lacq(),gold(),mat('bb',(.03,.12,.42),.2,metal=.6,coat=1)]
    for i,p in enumerate(fr[34:56]): ell(V(p)+V((0,-.02,-.07)),.062,bm[i%3],T)
    st=empty((0,-.02,2.86),T); vs=[(0,-.06,0),(0,.06,0)]+[((.20 if i%2==0 else .085)*sin(pi*i/5),0,(.20 if i%2==0 else .085)*cos(pi*i/5)) for i in range(10)]
    meshobj(vs,[(0,2+i,2+(i+1)%10) for i in range(10)]+[(1,2+(i+1)%10,2+i) for i in range(10)],mat('star',(1,.62,.12),.25,metal=.7,emit=.35),st,False)
    def f(k,n):
        for w in wheels: w.rotation_euler=(0,pi/3*k/n,0)
    return f,6,(-3.2,4.0,-.6,3.95),120,20,{'star':(-1.55,0,3.71),'lamp':(2.16,-.68,1.16)}
def walkfeet(k,n):
    ft=[]
    for i in(0,1):
        q=(k/n+i*.5)%1
        if q<.5: x=.20-.8*q; z=0; ro=0
        else: e=(q-.5)*2; x=-.20+.4*(e*e*(3-2*e)); z=.09*sin(pi*e); ro=.35*sin(pi*e)*(1-1.6*e)
        ft.append((x,z,ro))
    return ft
BOX=(-1.0,1.0,-.12,2.45)
def S_cheer():
    r=empty(); r.rotation_euler=(0,0,radians(-48)); s=Santa(r)
    def f(k,n):
        p=2*pi*k/n; up=max(0,sin(p)); cr=max(0,-sin(p)); r.location=(0,0,.36*up); w=.05*sin(2*p)
        s.pose([((.10+w,-.40,1.66-.12*cr),),((.10-w,.40,1.66-.12*cr),)],[(.03+.05*up,0,.25*up),(-.03-.08*up,0,.5*up)],.02-.05*up,(-.10,-.10+.12*sin(p)),-.09*cr)
    return f,16,BOX,150,24,{}
def S_fail():
    r=empty(); r.rotation_euler=(0,0,radians(-52)); s=Santa(r)
    def f(k,n):
        p=2*pi*k/n; s.pose([((.19,-.235,1.36),(.1,-1,-.5)),((.19,.235,1.36),(.1,1,-.5))],[(.04,0,0),(-.04,0,0)],.05+.01*sin(2*p),(.03,.24*sin(p)),0)
    return f,12,BOX,150,24,{}
def S_nap():
    r=empty(); r.rotation_euler=(0,0,radians(-22)); s=Santa(r,True,True)
    blob([((-.62,.05,.42),(.36,.40,.42)),((-.60,.05,.74),(.28,.30,.22))],mat('sack',(.045,.13,.055),.85,sheen=.3,bump=.4,bscale=50),r,.02,6,.07,.17); torus((-.60,.05,.92),(.17,.18),.05,mats['sack'],r)
    def f(k,n):
        p=2*pi*k/n; b=sin(p); s.pose([((.43+.012*b,-.075,.57+.012*b),(-.2,-1,-.4)),((.44+.012*b,.075,.61+.012*b),(-.2,1,-.4))],[(.45,0,-.35),(.43,0,-.45)],-.13-.018*b,(.36+.045*b,-.30),-.42)
    return f,16,(-1.25,1.05,-.15,1.75),150,24,{'head':(.12,-.1,1.25)}
def S_cocoa():
    r=empty(); s=Santa(r); m=empty(); R=lacq(); wv=mat('gw',(.8,.8,.78),.4,coat=.3)
    N=40; prof=[(.0,0),(.072,0),(.080,.015),(.080,.17),(.070,.17),(.068,.13)]
    meshobj([(a_*cos(2*pi*i/N),a_*sin(2*pi*i/N),z) for a_,z in prof for i in range(N)],[(j*N+i,j*N+(i+1)%N,(j+1)*N+(i+1)%N,(j+1)*N+i) for j in range(len(prof)-1) for i in range(N)],R,m)
    ell((0,0,.142),(.069,.069,.010),mat('choc',(.10,.035,.012),.3),m); torus((0,0,.085),.080,.010,wv,m)
    for x,y in((.025,.02),(-.028,.01),(.0,-.032)): box((x,y,.160),(.036,.036,.03),wv,m,.010,(.2,.1,x*20))
    torus((.10,0,.085),(.035,.045),.012,R,m,(pi/2,0,0))
    def f(k,n):
        p=2*pi*k/n; bob=.012*cos(2*p); s.pose([((.44,-.24,1.00+bob),),((.10+.16*sin(p),.40,.74),)],walkfeet(k,n),.05,(-.05,-.45+.05*sin(p)),bob)
        m.location=s.hand[0]+V((.05,-.03,-.03)); m.rotation_euler=(0,.04*sin(p),.6)
    return f,16,(-.9,1.0,-.12,1.95),150,24,{'mug':(.56,-.27,1.16)}
def S_hit():
    r=empty(); r.rotation_euler=(0,0,radians(-30)); s=Santa(r)
    sp=snowblob([((.20,0,1.43),(.055,.085,.075)),((.19,.07,1.47),(.04,.05,.04)),((.19,-.06,1.37),(.045,.05,.05)),((.17,-.09,1.46),(.03,.04,.03)),((.17,.02,1.54),(.04,.07,.03))],None,.010,.03,.04); sp.location=(-.02,0,-1.32); sp.parent=s.h
    def f(k,n):
        e=k/(n-1); w=sin(e*pi*3)*(1-e*.6); s.pose([((.18,-.52,1.32+.10*w),),((.20,.52,1.36-.10*w),)],[(.16,.0,-.2*(1-e)),(-.10,0,0)],-.30*(1-e*.55)+.04*w,(-.25*(1-e),-.1+.15*w),-.03)
    return f,8,BOX,150,24,{}
def S_gift():
    g=empty(); gift((0,0,.27),(.52,.50,.52),mat('gg',(.02,.22,.07),.3,coat=.6),gold(),g,(0,0,.35)); snowblob([((.08,.05,.54),(.17,.15,.03))],g,.02,.03,.08)
    c=empty(); wv=mat('gw',(.8,.8,.78),.4,coat=.3); nu,nv=12,10
    for q in range(10):
        vs=[]
        for j in range(nv+1):
            for i in range(nu+1):
                u=i/nu; a_=2*pi*(q+u)/10; t=pi/2*1.12*j/nv; puff=1+.06*sin(pi*u)*sin(min(t,pi/2)); vs.append((.82*sin(t)*cos(a_)*puff,.82*sin(t)*sin(a_)*puff,1.62+.60*cos(t)*puff+(.05*sin(pi*u) if j==nv else 0)))
        o=meshobj(vs,[(j*(nu+1)+i,(j+1)*(nu+1)+i,(j+1)*(nu+1)+i+1,j*(nu+1)+i+1) for j in range(nv) for i in range(nu)],lacq() if q%2 else wv,c); m=o.modifiers.new('s','SOLIDIFY'); m.thickness=.012
        a_=2*pi*q/10; tube([(.80*cos(a_),.80*sin(a_),1.52),(.4*cos(a_),.4*sin(a_),1.05),(.03*cos(a_),.03*sin(a_),.60)],.006,wv,c)
    def f(k,n): c.location=(0,0,0 if k==0 else 60)
    return f,2,(-.98,.98,-.12,2.4),150,20,{}
SC={'shovel':S_shovel,'deer':S_deer,'rudolph':lambda:S_deer(True),'sleigh':S_sleigh,'scaffold':S_scaffold,'truck':S_truck,'cheer':S_cheer,'fail':S_fail,'nap':S_nap,'cocoa':S_cocoa,'hit':S_hit,'gift':S_gift}
f,n,(u0,u1,v0,v1),ppu,yaw,marks=SC[NAME]()
# ---------- camera, light, render
pitch=radians(6); yw=radians(yaw); cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam')); link(cam); sc.camera=cam
rot=Euler((pi/2-pitch,0,yw)).to_matrix(); U,Vv,B=rot.col[0],rot.col[1],rot.col[2]
cam.data.type='ORTHO'; cam.data.clip_end=100; cam.data.ortho_scale=max(u1-u0,v1-v0); cam.matrix_world=M.Translation(U*(u0+u1)/2+Vv*(v0+v1)/2+B*20)@rot.to_4x4()
def light(loc,e,size,c):
    l=bpy.data.lights.new('l','AREA'); l.energy=e; l.size=size; l.color=c; o=link(bpy.data.objects.new('l',l)); o.location=U*loc[0]+Vv*loc[1]+B*loc[2]; o.rotation_euler=(-o.location+V((0,0,1))).to_track_quat('-Z','Y').to_euler()
k=1.6 if NAME=='truck' else 1
light((-4*k,6*k,6*k),900*k*k,3*k,(1,.93,.84)); light((6*k,2*k,5*k),260*k*k,5*k,(.80,.88,1)); light((3*k,5*k,-6*k),700*k*k,3*k,(.72,.84,1)); light((-5*k,2*k,-4*k),300*k*k,3*k,(1,.85,.7))
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; nt=w.node_tree; bg=nt.nodes['Background']; bg.inputs[1].default_value=.55
g=nt.nodes.new('ShaderNodeTexGradient'); mp=nt.nodes.new('ShaderNodeMapping'); tc=nt.nodes.new('ShaderNodeTexCoord'); rp=nt.nodes.new('ShaderNodeValToRGB')
mp.inputs['Rotation'].default_value=(0,pi/2,0); mp.inputs['Location'].default_value=(.5,0,0); mp.inputs['Scale'].default_value=(.5,.5,.5)
rp.color_ramp.elements[0].color=(.05,.055,.07,1); rp.color_ramp.elements[1].color=(1,1,1.05,1); rp.color_ramp.elements[0].position=.42; rp.color_ramp.elements[1].position=.62
nt.links.new(tc.outputs['Generated'],mp.inputs[0]); nt.links.new(mp.outputs[0],g.inputs[0]); nt.links.new(g.outputs[0],rp.inputs[0]); nt.links.new(rp.outputs[0],bg.inputs[0])
sc.render.engine='CYCLES'; cy=sc.cycles; dev='CPU'
pr=bpy.context.preferences.addons['cycles'].preferences
for t in('OPTIX','CUDA'):
    try:
        pr.compute_device_type=t; pr.get_devices(); ds=[d for d in pr.devices if d.type==t]
        if ds:
            for d in pr.devices: d.use=d.type==t
            dev='GPU'; break
    except Exception as e: print('dev',t,e)
print('DEVICE',dev,pr.compute_device_type); cy.device=dev; cy.samples=SPP; cy.use_denoising=True; cy.denoiser='OPENIMAGEDENOISE'; cy.max_bounces=6; cy.transparent_max_bounces=8
r=sc.render; r.film_transparent=True; r.resolution_x=round((u1-u0)*ppu); r.resolution_y=round((v1-v0)*ppu); r.image_settings.file_format='PNG'; r.image_settings.color_mode='RGBA'; r.use_persistent_data=False
sc.view_settings.view_transform='AgX'
try: sc.view_settings.look='AgX - Medium High Contrast'
except Exception as e: print(e)
sc.view_settings.exposure=.35
sc.cycles_curves.shape='RIBBONS'
fr=range(n) if SEL=='all' else [int(q) for q in SEL.split(',')]
px=lambda p:((V(p).dot(U)-u0)*ppu,(v1-V(p).dot(Vv))*ppu)
json.dump({'n':n,'ppu':ppu,'origin':px((0,0,0)),'marks':{a:px(b) for a,b in marks.items()}},open(f'{OUT}/{NAME}.json','w'))
import time
for i in fr:
    t=time.time(); f(i,n); bpy.context.view_layer.update(); r.filepath=f'{OUT}/{NAME}_{i:02d}.png'; bpy.ops.render.render(write_still=True); print('FRAME',NAME,i,round(time.time()-t,1),flush=True)
