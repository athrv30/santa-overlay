// Christmas desktop overlay (WPF, .NET Framework 4 - built into Windows). Rebuild with build.cmd
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WF = System.Windows.Forms;
using SD = System.Drawing;

[assembly: System.Reflection.AssemblyTitle("Santa Overlay")]
[assembly: System.Reflection.AssemblyProduct("Santa Overlay")]
[assembly: System.Reflection.AssemblyDescription("A Christmas desktop companion")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

enum Scene { None, Sleigh, Scaffold, Shovel, Truck }
enum React { None, Cheer, Fail, Nap, Wake, Cocoa }
enum Quality { Auto, High, Balanced, Light }

// ---------------------------------------------------------------- drawing helpers
static class G
{
    static readonly Dictionary<string, Geometry> geo = new Dictionary<string, Geometry>();
    static readonly Dictionary<string, Brush> br = new Dictionary<string, Brush>();
    static readonly Dictionary<string, Pen> pens = new Dictionary<string, Pen>();
    public static Color C(string s) { return (Color)ColorConverter.ConvertFromString(s); }
    // "#hex" = solid, "#a>#b" = vertical gradient, "#a*#b" = radial
    public static Brush B(string s)
    {
        Brush b;
        if (br.TryGetValue(s, out b)) return b;
        int i;
        if ((i = s.IndexOf('>')) > 0) b = new LinearGradientBrush(C(s.Substring(0, i)), C(s.Substring(i + 1)), 90);
        else if ((i = s.IndexOf('*')) > 0) b = new RadialGradientBrush(C(s.Substring(0, i)), C(s.Substring(i + 1)));
        else b = new SolidColorBrush(C(s));
        b.Freeze(); br[s] = b; return b;
    }
    public static Pen Pn(string c, double w)
    {
        string k = c + "|" + w.ToString(CultureInfo.InvariantCulture);
        Pen p;
        if (pens.TryGetValue(k, out p)) return p;
        p = new Pen(B(c), w);
        p.StartLineCap = p.EndLineCap = PenLineCap.Round; p.LineJoin = PenLineJoin.Round;
        p.Freeze(); pens[k] = p; return p;
    }
    public static void P(DrawingContext d, string path, string fill, string stroke = null, double w = 1)
    {
        Geometry g;
        if (!geo.TryGetValue(path, out g)) { g = Geometry.Parse(path); g.Freeze(); geo[path] = g; }
        d.DrawGeometry(fill == null ? null : B(fill), stroke == null ? null : Pn(stroke, w), g);
    }
    public static void O(DrawingContext d, double x, double y, double rx, double ry, string fill) { d.DrawEllipse(B(fill), null, new Point(x, y), rx, ry); }
    public static void L(DrawingContext d, double x, double y, double x2, double y2, string c, double w) { d.DrawLine(Pn(c, w), new Point(x, y), new Point(x2, y2)); }
    public static void R(DrawingContext d, double x, double y, double w, double h, double r, string fill) { d.DrawRoundedRectangle(B(fill), null, new Rect(x, y, w, h), r, r); }
    public static void Push(DrawingContext d, double x, double y, double deg = 0, double s = 1)
    {
        Matrix m = Matrix.Identity; m.Scale(s, s); m.Rotate(deg); m.Translate(x, y);
        d.PushTransform(new MatrixTransform(m));
    }
    static readonly Dictionary<string, FormattedText> texts = new Dictionary<string, FormattedText>();
    public static FormattedText T(string s, double size, string color)
    {
        string k = s + "|" + size + color; FormattedText f;
        if (texts.TryGetValue(k, out f)) return f;
        if (texts.Count > 200) texts.Clear();
        f = new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, B(color));
        texts[k] = f; return f;
    }
    public static void P2(DrawingContext d, string s, double x, double y, double size) { size = Math.Round(size); d.DrawText(T(s, size, "#90203048"), new Point(x + 1.2, y + 1.2)); d.DrawText(T(s, size, "#FFFFFF"), new Point(x, y)); }
    // speech bubble whose tail points at x,y
    public static void Bubble(DrawingContext d, string s, double x, double y, double maxX, double pop)
    {
        FormattedText f = T(s, 15, "#1D2430"); double w = f.Width + 28, h = f.Height + 16, cx = Math.Max(w / 2 + 8, Math.Min(maxX - w / 2 - 8, x)); y = Math.Max(h + 14, y);
        d.PushTransform(new ScaleTransform(pop, pop, x, y));
        R(d, cx - w / 2 + 1, y - h - 8, w, h, 13, "#38000000"); R(d, cx - w / 2, y - h - 10, w, h, 13, "#FAFFFFFF");
        Push(d, Math.Max(cx - w / 2 + 18, Math.Min(cx + w / 2 - 18, x)), y - 10); P(d, "M-8,-1 L8,-1 L0,10 Z", "#FAFFFFFF"); d.Pop();
        d.DrawText(f, new Point(cx - f.Width / 2, y - h - 10 + 8)); d.Pop();
    }
}

// ---------------------------------------------------------------- pre-rendered 3D characters (all face right)
class Sprite
{
    public static Sprite Shovel, Deer, DeerFar, Rudolph, Sleigh, Scaffold, Truck, Cheer, Fail, Nap, Cocoa, Hit, Gift;
    ImageSource[] f; double k, ox, oy, w, h; public double Unit;
    readonly Dictionary<string, Point> marks = new Dictionary<string, Point>();
    public static void LoadAll(double dpi)
    {
        System.Reflection.Assembly a = System.Reflection.Assembly.GetExecutingAssembly();
        Dictionary<string, Sprite> all = new Dictionary<string, Sprite>();
        Dictionary<string, double> unit = new Dictionary<string, double> { { "shovel", 76 }, { "deer", 62 }, { "deerfar", 60 }, { "rudolph", 62 }, { "sleigh", 64 }, { "scaffold", 74 }, { "truck", 56 }, { "cheer", 84 }, { "fail", 84 }, { "nap", 84 }, { "cocoa", 84 }, { "hit", 76 }, { "gift", 66 } };
        using (StreamReader t = new StreamReader(a.GetManifestResourceStream("sprites.txt")))
            for (string line; (line = t.ReadLine()) != null; )
            {
                string[] p = line.Split(' '); if (p.Length < 5) continue;
                using (Stream png = a.GetManifestResourceStream(p[0] + ".png")) all[p[0]] = new Sprite(png, p, unit[p[0]], dpi);
            }
        Shovel = all["shovel"]; Deer = all["deer"]; DeerFar = all["deerfar"]; Rudolph = all["rudolph"]; Sleigh = all["sleigh"]; Scaffold = all["scaffold"]; Truck = all["truck"];
        Cheer = all["cheer"]; Fail = all["fail"]; Nap = all["nap"]; Cocoa = all["cocoa"]; Hit = all["hit"]; Gift = all["gift"];
    }
    static double D(string v) { return double.Parse(v, CultureInfo.InvariantCulture); }
    Sprite(Stream png, string[] p, double unit, double dpi)
    {
        Unit = unit; k = unit / D(p[2]); ox = D(p[3]) * k; oy = D(p[4]) * k; int n = int.Parse(p[1]);
        for (int i = 5; i < p.Length; i++) { string[] q = p[i].Split('='); marks[q[0]] = new Point(D(q[1]) * k - ox, D(q[2]) * k - oy); }
        BitmapSource b = BitmapDecoder.Create(png, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        int fh = b.PixelHeight / n; w = b.PixelWidth * k; h = fh * k; f = new ImageSource[n];
        for (int i = 0; i < n; i++)   // scale once to the exact on-screen size, so drawing is a plain copy
        {
            DrawingVisual v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (DrawingContext d = v.RenderOpen()) d.DrawImage(new CroppedBitmap(b, new Int32Rect(0, i * fh, b.PixelWidth, fh)), new Rect(0, 0, w, h));
            RenderTargetBitmap t = new RenderTargetBitmap((int)Math.Ceiling(w * dpi), (int)Math.Ceiling(h * dpi), 96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
            t.Render(v); t.Freeze(); f[i] = t;
        }
    }
    // lift = height (model units) of the point that sits at x,y and that the sprite rotates around
    public void Draw(DrawingContext d, double frame, double x, double y, double deg = 0, double lift = 0)
    {
        int i = (int)Math.Floor(frame) % f.Length; if (i < 0) i += f.Length;
        G.Push(d, x, y, deg); d.DrawImage(f[i], new Rect(-ox, -oy + lift * Unit, f[i].Width, f[i].Height)); d.Pop();
    }
    public Point At(string mark, double x, double y, double deg = 0, double lift = 0)
    {
        Point m = marks[mark]; m.Y += lift * Unit; double a = deg / 57.3;
        return new Point(x + m.X * Math.Cos(a) - m.Y * Math.Sin(a), y + m.X * Math.Sin(a) + m.Y * Math.Cos(a));
    }
}

// ---------------------------------------------------------------- snow that settles on a ledge
class Ledge
{
    const double Col = 4;
    public double[] h = new double[0]; double[] target = new double[0];
    public double Max = 13;
    static Random rnd = new Random(7);
    public void Resize(double width, double fill)
    {
        int n = Math.Max(2, (int)(width / Col) + 1);
        if (n == h.Length) return;
        double[] nh = new double[n]; target = new double[n];
        for (int i = 0; i < n; i++)
        {
            target[i] = Max * (0.62 + 0.22 * Math.Sin(i * 0.11) + 0.12 * Math.Sin(i * 0.37 + 1) + 0.06 * rnd.NextDouble());
            nh[i] = i < h.Length ? h[i] : target[i] * fill;
        }
        h = nh;
    }
    public void Grow(double dt) { for (int i = 0; i < h.Length; i++) h[i] = Math.Min(target[i], h[i] + dt * 0.35); }
    public double Clear(double x0, double x1)
    {
        double sum = 0;
        for (int i = Math.Max(0, (int)(x0 / Col)); i < h.Length && i * Col <= x1; i++) { sum += h[i]; h[i] = 0; }
        return sum;
    }
    public void Draw(DrawingContext d, double ox, double oy)
    {
        StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(new Point(ox, oy + 1), true, true);
            int n = h.Length;
            for (int i = 0; i < n; i++)
            {
                double edge = Math.Min(1, Math.Min(i, n - 1 - i) / 4.0);
                double v = (h[Math.Max(0, i - 1)] + h[i] + h[Math.Min(n - 1, i + 1)]) / 3 * Math.Sqrt(edge);
                c.LineTo(new Point(ox + i * Col, oy - v), true, true);
            }
            c.LineTo(new Point(ox + (n - 1) * Col, oy + 1), true, true);
        }
        g.Freeze();
        d.DrawGeometry(G.B("#FFFFFF>#C6D8EC"), G.Pn("#50A8C0DC", 1), g);
    }
}

// ---------------------------------------------------------------- everything on screen
class Stage
{
    struct Bit { public double x, y, vx, vy, life, max, r; public bool gold; public string c; }
    class Parcel { public double x, y, land, sway; }
    class Ball { public double x0, y0, x, y, t; }
    struct Splat { public double x, y, r, life; public int seed; }
    class Flake { public double x, y, v, r, ph; public string c; }
    readonly Random rnd = new Random();
    readonly List<Bit> bits = new List<Bit>();
    readonly List<Flake> flakes = new List<Flake>();
    readonly Ledge ground = new Ledge(), roof = new Ledge();
    public double W, H, Floor, Top;
    public Rect Win = Rect.Empty; IntPtr winId = IntPtr.Zero;
    public bool Snow = true, Lights = true; public double Density = 1;   // share of flakes and particles drawn
    public Scene Now = Scene.None;
    double t, st, wait = 2.5, px, ax, ay, vy; int next; Geometry wire; double wireKey;

    public Stage(double w, double h, double floor, double top)
    {
        SetArea(w, h, floor, top);
        for (int i = 0; i < (int)(w * h / 9500); i++)
        {
            double z = rnd.NextDouble();
            flakes.Add(new Flake { x = rnd.NextDouble() * w, y = rnd.NextDouble() * h, v = 22 + z * 48, r = 0.9 + z * z * 2.5, ph = rnd.NextDouble() * 7, c = z > 0.6 ? "#F0F4F9FF" : z > 0.3 ? "#C0EAF2FF" : "#90DCE8F8" });
        }
    }
    public void SetArea(double w, double h, double floor, double top) { W = w; H = h; Floor = floor; Top = top; ground.Resize(w, 0.75); }
    public void SetWindow(IntPtr id, Rect r)
    {
        if (r.IsEmpty || r.Top < Top + 24 || r.Top > Floor - 60 || r.Width < 200) { Win = Rect.Empty; return; }
        if (id != winId) { winId = id; roof.h = new double[0]; roof.Max = 11; roof.Resize(r.Width, 0.35); }
        else roof.Resize(r.Width, 0.35);
        Win = r;
    }
    // ---- reactions: Santa pops out of the snow on the taskbar, next to whatever else is going on
    readonly List<Parcel> parcels = new List<Parcel>(); readonly List<Ball> balls = new List<Ball>(); readonly List<Splat> splats = new List<Splat>();
    public React Mood = React.None; React queued = React.None; double rt, rx, stun, kick, sayT; string say; bool sayMood;
    public bool Fight; public int Hits, Throws;
    static readonly string[] Cheers = { "Build passed!", "It works! Ship it!", "All green! Ho ho ho!" }, Fails = { "Oh no... it broke!", "Build failed. Deep breath.", "Let's read that error..." },
        Ouch = { "Hey!", "Ho ho... ow!", "Right in the beard!", "You're on the naughty list!", "Nice throw!" };
    string Pick(string[] a) { return a[rnd.Next(a.Length)]; }
    void Say(string s, bool mood) { say = s; sayMood = mood; sayT = 0; }
    public void Ask(React r)
    {
        if (r == React.Nap && Mood != React.None) return;
        if (Mood == React.Nap) { Mood = React.None; }
        if (Mood != React.None) { queued = r; return; }
        Mood = r; rt = 0; rx = r == React.Cocoa ? W * 0.30 : W - 190;
        if (r == React.Cheer) Say(Pick(Cheers), true); if (r == React.Fail) Say(Pick(Fails), true); if (r == React.Wake) Say("I wasn't sleeping!", true);
        if (r == React.Cocoa) Say("An hour already! Time for a break?", true);
    }
    public void Wake() { if (Mood == React.Nap) { Mood = React.None; Ask(React.Wake); } }
    public void Deliver()
    {
        if (parcels.Count >= 5) return;
        bool air = Now == Scene.Sleigh && px > 40 && px < W - 60;
        parcels.Add(new Parcel { x = air ? px - 40 : W * (0.25 + 0.5 * rnd.NextDouble()), y = air ? SleighY(px) + 40 : -10, sway = rnd.NextDouble() * 6 });
    }
    double MoodTime { get { return Mood == React.Cocoa ? 13 : Mood == React.Wake ? 2.8 : Mood == React.Nap ? 1e9 : 5.5; } }
    double Sunk { get { double a = Math.Min(1, rt / 0.45), b = Math.Max(0, Math.Min(1, (rt - MoodTime + 0.5) / 0.5)); return 190 * (Math.Pow(1 - a, 3) + b * b); } }
    void UpdateMood(double dt)
    {
        sayT += dt; if (say != null && sayT > (sayMood ? Math.Min(MoodTime - 0.6, 7) : 1.6)) say = null;
        if (Mood != React.None)
        {
            rt += dt;
            if (Mood == React.Cocoa && rt < 5) rx += 52 * dt;
            if (Mood == React.Cheer && rt < 3.2 && rnd.NextDouble() < dt * 45 * Density)
            {
                string[] c = { "#FF5A4F", "#FFD45C", "#5CC8FF", "#3FD07A", "#FF8AD0" };
                Emit(rx + N(70), Floor - 150, N(120), -120 - rnd.NextDouble() * 170, 3, 2 + rnd.NextDouble() * 1.8, false); Bit b = bits[bits.Count - 1]; b.c = c[rnd.Next(5)]; bits[bits.Count - 1] = b;
            }
            if (rt > MoodTime) { Mood = React.None; if (queued != React.None) { React q = queued; queued = React.None; Ask(q); } }
        }
        for (int i = parcels.Count - 1; i >= 0; i--)
        {
            Parcel p = parcels[i];
            if (p.land == 0)
            {
                p.y += 95 * dt; p.x += Math.Sin(t * 1.6 + p.sway) * 16 * dt;
                if (p.y >= Floor) { p.y = Floor; p.land = 0.001; for (int k = 0; k < 14; k++) Emit(p.x + N(24), Floor - 3, N(110), -60 - rnd.NextDouble() * 80, 1.2, 1 + rnd.NextDouble() * 2, false); }
            }
            else if ((p.land += dt) > 7) { for (int k = 0; k < 26; k++) Emit(p.x + N(22), Floor - 6 - rnd.NextDouble() * 34, N(90), -20 - rnd.NextDouble() * 60, 0.8 + rnd.NextDouble(), 1 + rnd.NextDouble() * 1.8, true); parcels.RemoveAt(i); }
        }
        kick *= Math.Max(0, 1 - 0.9 * dt); stun = Math.Max(0, stun - dt);
        for (int i = balls.Count - 1; i >= 0; i--) { Ball b = balls[i]; b.t += dt / 0.42; if (b.t >= 1) { balls.RemoveAt(i); Land(b.x, b.y); } }
        for (int i = splats.Count - 1; i >= 0; i--) { Splat q = splats[i]; q.life -= dt; q.y += 7 * dt; if (q.life <= 0) splats.RemoveAt(i); else splats[i] = q; }
    }
    // ---- snowball fight
    public void Throw(double x, double y) { if (balls.Count < 12) { balls.Add(new Ball { x0 = W / 2 + (x - W / 2) * 0.35, y0 = H + 20, x = x, y = y }); Throws++; } }
    static bool In(double x, double y, double l, double t, double w, double h) { return x >= l && x <= l + w && y >= t && y <= t + h; }
    void Land(double x, double y)
    {
        for (int i = 0; i < 20; i++) Emit(x + N(6), y + N(6), N(190), -40 + N(150), 1.2, 1.2 + rnd.NextDouble() * 2.6, false);
        bool hit = true;
        if (Mood != React.None && In(x, y, rx - 60, Floor - 175, 120, 175)) { if (Mood == React.Nap) Wake(); else Say(Pick(Ouch), true); }
        else if (Now == Scene.Shovel && In(x, y, ax - 48, ay - 148, 116, 150)) { stun = 1.1; Say(Pick(Ouch), false); }
        else if (Now == Scene.Scaffold && In(x, y, ax - 112, Top + Rope - 145, 224, 165)) { kick = 9; Say("Whoa! Hold the rope!", false); }
        else if (Now == Scene.Sleigh && In(x, y, px - 112, SleighY(px) - 125, 620, 200)) { Say(x > px + 100 ? "Not the reindeer!" : "You made me drop one!", false); if (x <= px + 100) Deliver(); }
        else if (Now == Scene.Truck && In(x, y, px - 178, Floor - 225, 356, 225)) Say("Beep beep!", false);
        else { hit = false; if (splats.Count < 30) splats.Add(new Splat { x = x, y = y, r = 13 + rnd.NextDouble() * 7, life = 2.6, seed = rnd.Next(1000) }); }
        if (hit) Hits++;
    }
    void DrawMood(DrawingContext d)
    {
        if (Mood == React.None) return;
        d.PushClip(new RectangleGeometry(new Rect(-50, -50, W + 100, Floor + 53))); double y = Floor + 1 + Sunk;
        switch (Mood)
        {
            case React.Cheer: Sprite.Cheer.Draw(d, rt * 22, rx, y); break;
            case React.Fail: case React.Wake: Sprite.Fail.Draw(d, rt * 9, rx, y); break;
            case React.Nap: Sprite.Nap.Draw(d, rt * 4.4, rx, y); break;
            case React.Cocoa:
                Sprite.Cocoa.Draw(d, rt < 5 ? rt * 52 / 61 * 16 : 0, rx, y); Point m = Sprite.Cocoa.At("mug", rx, y);
                for (int i = 0; i < 3; i++) { double u = (rt * 0.55 + i / 3.0) % 1, r = 3 + u * 6; G.O(d, m.X + Math.Sin(u * 6 + i * 2) * 4, m.Y - u * 34, r, r, u < 0.35 ? "#60FFFFFF" : u < 0.7 ? "#40FFFFFF" : "#1CFFFFFF"); }
                break;
        }
        d.Pop();
    }
    void DrawOver(DrawingContext d)   // parcels, sleepy Zs, speech and snowballs
    {
        foreach (Parcel p in parcels) if (p.land == 0) Sprite.Gift.Draw(d, 0, p.x, p.y, Math.Sin(t * 1.6 + p.sway) * 7, 1.3); else { double s = Math.Max(0, 1 - p.land * 5) * 0.12; G.Push(d, p.x, p.y + 2, 0, 1 + s); Sprite.Gift.Draw(d, 1, 0, 0); d.Pop(); }
        foreach (Parcel p in parcels) if (p.land > 0.2 && p.land < 5) G.Bubble(d, "Download finished!", p.x, Floor - 46, W, Math.Min(1, (p.land - 0.2) * 6));
        if (Mood == React.Nap) for (int i = 0; i < 3; i++)
        {
            double u = (rt * 0.28 + i / 3.0) % 1; Point h = Sprite.Nap.At("head", rx, Floor);
            d.PushOpacity(Math.Min(1, 4 * u * (1 - u))); double z = 13 + u * 15; G.P2(d, "Z", h.X + 26 + u * 34 + Math.Sin(u * 7) * 5, h.Y - 46 - u * 62, z); d.Pop();
        }
        if (say != null && !(sayMood && Mood == React.None))
        {
            double x, y;
            if (sayMood) { x = rx + 6; y = Floor - (Mood == React.Cheer ? 205 : 158) + Sunk; }
            else if (Now == Scene.Shovel) { x = ax + 6; y = ay - 146; } else if (Now == Scene.Scaffold) { x = ax; y = Top + Rope - 140; }
            else if (Now == Scene.Sleigh) { x = px; y = SleighY(px) - 88; } else if (Now == Scene.Truck) { x = px + 30; y = Floor - 140; } else { x = -999; y = 0; }
            if (x > 0) G.Bubble(d, say, x, y, W, Math.Min(1, 0.4 + sayT * 5));
        }
        foreach (Splat q in splats)
        {
            Random r = new Random(q.seed); d.PushOpacity(Math.Min(1, q.life)); G.O(d, q.x, q.y, q.r, q.r * 0.9, "#F4F9FCFF"); G.O(d, q.x, q.y + q.r * 0.8, q.r * 0.45, q.r * 0.9, "#E8F4F9FF");
            for (int i = 0; i < 8; i++) { double a = r.NextDouble() * 6.3, l = q.r * (0.8 + r.NextDouble() * 0.8), z = 1.5 + r.NextDouble() * 4; G.O(d, q.x + Math.Cos(a) * l, q.y + Math.Sin(a) * l, z, z, "#F0F6FAFF"); }
            d.Pop();
        }
        foreach (Ball b in balls)
        {
            double u = b.t, x = b.x0 + (b.x - b.x0) * u, y = b.y0 + (b.y - b.y0) * u - Math.Sin(u * Math.PI) * 90, z = 30 - 19 * u;
            G.O(d, x, y, z, z, "#D3E1F0"); G.O(d, x - z * 0.12, y - z * 0.14, z * 0.84, z * 0.84, "#FFFFFF"); G.O(d, x + z * 0.3, y + z * 0.35, z * 0.16, z * 0.12, "#C4D5E8");
        }
        if (Fight)
        {
            FormattedText f = G.T("Snowball fight!   Hits " + Hits + " / " + Throws + "   \u00B7   click to throw   \u00B7   Esc to finish", 16, "#FFFFFF");
            G.R(d, W / 2 - f.Width / 2 - 20, Top + 40, f.Width + 40, f.Height + 16, 18, "#D0141A24"); d.DrawText(f, new Point(W / 2 - f.Width / 2, Top + 48));
        }
    }
    public void Play(Scene s)
    {
        Now = s; st = 0; vy = 0; px = s == Scene.Truck ? -240 : -590;
        if (s == Scene.Scaffold) ax = W * (0.15 + 0.65 * rnd.NextDouble());
        if (s == Scene.Shovel)
        {
            bool onWin = !Win.IsEmpty && Win.Top > Top + 110;
            ax = onWin ? Math.Max(30, Win.Left + 40) : -50; ay = onWin ? -10 : Floor;
        }
    }
    void Emit(double x, double y, double vx, double vyy, double life, double r, bool gold)
    {
        if (bits.Count < 1100) bits.Add(new Bit { x = x, y = y, vx = vx, vy = vyy, life = life, max = life, r = r, gold = gold });
    }
    double N(double a) { return (rnd.NextDouble() * 2 - 1) * a; }
    double SleighY(double x) { return Top + (Floor - Top) * 0.27 + Math.Sin(x / 210) * 24 - Math.Sin(Math.PI * Math.Max(0, Math.Min(1, x / W))) * 40; }
    double Tilt(double x) { return Math.Atan((SleighY(x + 4) - SleighY(x - 4)) / 8) * 57.3; }
    double Rope { get { double e = Math.Min(1, st / 4), o = Math.Max(0, Math.Min(1, (st - 15) / 4)); e = e * e * (3 - 2 * e); o = o * o * (3 - 2 * o); return -30 + ((Floor - Top) * 0.42 + 30) * (e - o); } }
    double Swing { get { return Math.Sin(st * 1.25) * 3.4 + Math.Sin(st * 5) * kick; } }

    public void Update(double dt)
    {
        t += dt; st += dt; UpdateMood(dt);
        if (Snow)
        {
            ground.Grow(dt); if (!Win.IsEmpty) roof.Grow(dt);
            for (int n = 0, m = (int)(flakes.Count * Density); n < m; n++)
            {
                Flake f = flakes[n];
                f.y += f.v * dt; f.x += (Math.Sin(t * 0.8 + f.ph) * 14 + 5) * dt;
                if (f.y > Floor) { f.y = Top - 5; f.x = rnd.NextDouble() * W; }
                if (f.x > W + 5) f.x = -5;
            }
        }
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit b = bits[i];
            b.life -= dt; b.vy += (b.gold ? 26 : b.c != null ? 190 : 420) * dt; b.x += b.vx * dt; b.y += b.vy * dt;
            if (b.gold) b.vx *= 1 - 1.4 * dt;
            if (b.life <= 0 || b.y > Floor) { bits[i] = bits[bits.Count - 1]; bits.RemoveAt(bits.Count - 1); } else bits[i] = b;
        }
        switch (Now)
        {
            case Scene.None:
                if (Mood == React.Nap) st = 0;            // let him sleep
                if (st > (Fight ? 0.6 : wait)) { Play((Scene)(1 + next % 4)); next++; }
                break;
            case Scene.Sleigh:
                px += 215 * dt;
                for (int i = 0; i < 4; i++) if (rnd.NextDouble() < dt * 30 * Density) Emit(px - 72 + N(10), SleighY(px) + 22 + N(16), -30 + N(30), N(16), 1.2 + rnd.NextDouble() * 1.5, 0.8 + rnd.NextDouble() * 1.7, true);
                if (px > W + 120) Done();
                break;
            case Scene.Scaffold:
                if (st > 3.5 && st < 15.5)
                {
                    double a = Swing / 57.3, r = Rope;
                    double lx = 26 + N(20), ly = r - 122 + N(12);
                    if (rnd.NextDouble() < dt * 22 * Density) Emit(ax + lx * Math.Cos(a) - ly * Math.Sin(a), Top + lx * Math.Sin(a) + ly * Math.Cos(a), 25 + N(45), N(30), 3, 1 + rnd.NextDouble() * 2.2, false);
                }
                if (st > 19.2) Done();
                break;
            case Scene.Shovel:
                bool over = !Win.IsEmpty && ax > Win.Left - 8 && ax < Win.Right + 8;
                double surf = over && ay <= Win.Top + 14 ? Win.Top : Floor;
                if (ay < surf - 1) { vy += 900 * dt; ay = Math.Min(surf, ay + vy * dt); if (ay >= surf) for (int i = 0; i < 22; i++) Emit(ax + N(18), ay - 3, N(110), -60 - rnd.NextDouble() * 90, 1.4, 1 + rnd.NextDouble() * 2, false); }
                else
                {
                    ay = surf; vy = 0; if (stun > 0) break;
                    double v = 50 + 14 * Math.Sin(ax / 27); ax += v * dt;
                    bool w = surf != Floor; double blade = ax + 86, off = w ? Win.Left : 0;
                    double got = (w ? roof : ground).Clear(blade - off - 14, blade - off);
                    for (int i = 0; i < Math.Min(9, 1 + (int)got); i++) Emit(blade + N(6), ay - 6 + N(5), w ? 20 + N(40) : 55 + N(45), w ? -40 + N(40) : -110 + N(60), 4, 1 + rnd.NextDouble() * 2.6, false);
                }
                if (ax > W + 80) Done();
                break;
            case Scene.Truck:
                px += 135 * dt;
                double nose = px + 176; ground.Clear(nose - 16, nose);
                for (int i = 0; i < 4; i++) if (rnd.NextDouble() < dt * 30 * Density) Emit(nose + N(8), Floor - 8 - rnd.NextDouble() * 12, 80 + N(70), -110 + N(80), 2, 1 + rnd.NextDouble() * 2.6, false);
                if (px > W + 200) Done();
                break;
        }
    }
    void Done() { Now = Scene.None; st = 0; wait = 4 + rnd.NextDouble() * 5; }

    // Six layers, back to front. Each is redrawn separately, so a frame only touches the part of the screen that changed.
    public const int Layers = 6;
    public bool Acting { get { return Now != Scene.None || bits.Count > 0 || Busy; } }
    public bool Busy { get { return (Mood != React.None && Mood != React.Nap) || parcels.Count + balls.Count + splats.Count > 0 || say != null || Fight || (Mood == React.Nap && rt < 1); } }
    public bool Drowsy { get { return Mood == React.Nap; } }
    public bool Clearing { get { return Now == Scene.Shovel || Now == Scene.Truck; } }
    public void Render(DrawingContext d) { for (int i = 0; i < Layers; i++) Render(d, i); }
    public void Render(DrawingContext d, int layer)
    {
        switch (layer)
        {
            case 0: if (Snow) for (int n = 0, m = (int)(flakes.Count * Density); n < m; n++) { Flake f = flakes[n]; G.O(d, f.x, f.y, f.r, f.r, f.c); } break;
            case 1: if (Snow && !Win.IsEmpty) roof.Draw(d, Win.Left, Win.Top); break;
            case 2: if (Now == Scene.Truck) DrawTruck(d); if (Now == Scene.Shovel) DrawShovel(d); DrawMood(d); break;
            case 3: if (Snow) ground.Draw(d, 0, Floor); break;
            case 4:
                foreach (Bit b in bits)
                {
                    double a = b.life / b.max;
                    if (b.c != null) { G.Push(d, b.x, b.y, b.life * 400 + b.r * 90); G.R(d, -b.r, -b.r * 0.55, b.r * 2, b.r * 1.1, 0.6, b.c); d.Pop(); }
                    else if (b.gold) G.O(d, b.x, b.y, b.r, b.r, Math.Sin(b.life * 19 + b.r * 9) > 0.55 ? "#FFFFF6D0" : a > 0.5 ? "#F0FFD45C" : a > 0.2 ? "#A0F4B93A" : "#50F4B93A");
                    else G.O(d, b.x, b.y, b.r, b.r, a > 0.25 ? "#F4F8FBFF" : "#90F8FBFF");
                }
                if (Now == Scene.Sleigh) DrawSleigh(d);
                if (Now == Scene.Scaffold) DrawScaffold(d);
                DrawOver(d);
                break;
            case 5: if (Lights) DrawLights(d); break;
        }
    }
    void DrawScaffold(DrawingContext d)
    {
        double r = Rope; G.Push(d, ax, Top, Swing);
        foreach (string m in new string[] { "l", "r" })
        {
            Point p = Sprite.Scaffold.At(m, 0, r); if (p.Y < 0) continue;
            double x2 = p.X * 0.72; G.L(d, p.X, p.Y, x2, -20, "#6B4E2A", 4); G.L(d, p.X - 0.6, p.Y, x2 - 0.6, -20, "#C9A468", 2);
            for (double q = 0; q < p.Y + 10; q += 7) { double u = q / (p.Y + 20), x = p.X + (x2 - p.X) * u; G.L(d, x - 1.6, p.Y - q, x + 1.6, p.Y - q - 3.5, "#7A5A32", 1); }
        }
        Sprite.Scaffold.Draw(d, st * 13, 0, r); d.Pop();
    }
    void DrawShovel(DrawingContext d)
    {
        bool air = ay < Floor - 1 && (Win.IsEmpty || Math.Abs(ay - Win.Top) > 2);
        if (stun > 0 && !air) { Sprite.Hit.Draw(d, Math.Min(7, (1.1 - stun) * 9), ax, ay + 1); return; }
        Sprite.Shovel.Draw(d, air ? 6 : ax / 55 * 16, ax, ay + 1, air ? -7 : 0);   // frame follows distance, so boots never slide
    }
    void DrawTruck(DrawingContext d)
    {
        double y = Floor - 4 + Math.Sin(t * 21) * 0.5; const double lean = -2.2;
        G.O(d, px, Floor, 170, 6, "#70000000*#00000000");
        Sprite.Truck.Draw(d, px / 23.6 * 6, px, y, lean);
        Point s = Sprite.Truck.At("star", px, y, lean), l = Sprite.Truck.At("lamp", px, y, lean); double g = 24 + 5 * Math.Sin(t * 3);
        G.O(d, s.X, s.Y, g, g, "#90FFE08A*#00FFE08A"); G.O(d, l.X + 3, l.Y, 30, 30, "#B0FFF0C0*#00FFF0C0");
    }
    void DrawSleigh(DrawingContext d)
    {
        const double lift = 0.95; double y0 = SleighY(px), a0 = Tilt(px);
        for (int i = 0; i < 3; i++) { double x = px + 186 + i * 128; Sprite.DeerFar.Draw(d, t * 24 + i * 4 + 7, x, SleighY(x) - 12, Tilt(x), lift); }
        Point rein = Sprite.Sleigh.At("rein", px, y0, a0, lift);
        for (int i = 0; i < 3; i++)
        {
            double x = px + 174 + i * 128, y = SleighY(x), a = Tilt(x); Sprite s = i == 2 ? Sprite.Rudolph : Sprite.Deer;
            Point b = s.At("back", x, y, a, lift);
            G.L(d, rein.X, rein.Y, b.X, b.Y, "#8E0C18", 1.8);
            s.Draw(d, t * 24 + i * 4, x, y, a, lift); rein = s.At("front", x, y, a, lift);
            if (i == 2) { Point n = s.At("nose", x, y, a, lift); G.O(d, n.X, n.Y, 17, 17, "#C0FF4038*#00FF4038"); }
        }
        Sprite.Sleigh.Draw(d, st * 11, px, y0, a0, lift);
    }
    void DrawLights(DrawingContext d)
    {
        int n = Math.Max(4, (int)(W / 120)); double sw = W / n;
        if (wire == null || wireKey != W + Top * 10000)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(new Point(0, Top), false, false);
                for (int i = 0; i < n; i++) c.QuadraticBezierTo(new Point((i + 0.5) * sw, Top + 22), new Point((i + 1) * sw, Top), true, true);
            }
            g.Freeze(); wire = g; wireKey = W + Top * 10000;
        }
        d.DrawGeometry(null, G.Pn("#1F5A34", 2.2), wire);
        string[] on = { "#FF4B42", "#FFC93C", "#3FD07A", "#4DB4FF", "#FF7AC6" };
        string[] glow = { "#B0FF4B42*#00FF4B42", "#B0FFC93C*#00FFC93C", "#B03FD07A*#003FD07A", "#B04DB4FF*#004DB4FF", "#B0FF7AC6*#00FF7AC6" };
        for (int i = 0; i < n * 5; i++)
        {
            double u = (i % 5 + 0.5) / 5, x = (i / 5 + u) * sw, y = Top + 44 * u * (1 - u); int k = i % 5;
            double b = 0.5 + 0.5 * Math.Sin(t * 2.6 + i * 2.4);
            if (b > 0.25) G.O(d, x, y + 8, 7 + 7 * b, 7 + 7 * b, glow[k]);
            G.R(d, x - 1.8, y - 0.5, 3.6, 4.5, 1, "#1C3D28");
            G.O(d, x, y + 8.2, 3.1, 4.8, on[k]); G.O(d, x - 1, y + 6.6, 0.9, 1.5, "#C0FFFFFF");
        }
    }
}

// ---------------------------------------------------------------- transparent click-through window
class Overlay : Window
{
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int n);
    struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);

    class Host : FrameworkElement
    {
        public readonly DrawingVisual[] V = new DrawingVisual[Stage.Layers];
        public Host(double zoom) { for (int i = 0; i < V.Length; i++) { V[i] = new DrawingVisual(); V[i].Transform = new ScaleTransform(zoom, zoom); AddVisualChild(V[i]); } IsHitTestVisible = false; }
        protected override int VisualChildrenCount { get { return V.Length; } }
        protected override Visual GetVisualChild(int i) { return V[i]; }
    }
    Host host; public Stage S; public bool Paused;
    IntPtr me; double scale = 1; public readonly double Zoom;
    bool locked, running; double due, fpsTime, cpuMark, wallMark, wanted; int frames, strikes; Quality level; public Quality Mode = Quality.Auto;
    static readonly double[] Fps = { 0, 60, 30, 24 }, SnowFps = { 0, 30, 20, 12 }, LightFps = { 0, 15, 10, 5 }, Share = { 0, 1, 0.75, 0.45 };
    readonly double[] next = new double[Stage.Layers]; bool acted; Rect drawnWin;

    // Everything is laid out for an 864-high screen and scaled, so characters keep the same proportions on any display
    public static double ZoomFor(double h) { return Math.Max(0.8, Math.Min(2.5, h / 864)); }

    public Overlay()
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize;
        Topmost = true; ShowInTaskbar = false; ShowActivated = false; Title = "Santa Overlay";
        Zoom = ZoomFor(SystemParameters.PrimaryScreenHeight); Content = host = new Host(Zoom);
        Fit(); SetQuality(Quality.Auto);
        SourceInitialized += delegate
        {
            me = new WindowInteropHelper(this).Handle;
            SetWindowLong(me, -20, GetWindowLong(me, -20) | 0x20 | 0x80 | 0x80000 | 0x8000000); // click-through, no alt-tab, no focus
            scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
            HwndSource.FromHwnd(me).AddHook(Hook); foreach (char k in "SBTY") if (RegisterHotKey(me, 1, 0x4003, k)) { FightKey = "  (Ctrl+Alt+" + k + ")"; break; } // first one no other program is using
            HwndSource.FromHwnd(me).CompositionTarget.RenderMode = RenderMode.SoftwareOnly; // smoother and lighter than the GPU for a see-through window
        };
        Microsoft.Win32.SystemEvents.SessionSwitch += delegate(object o, Microsoft.Win32.SessionSwitchEventArgs e)
        {
            if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) locked = true;
            if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) locked = false;
        };
        Microsoft.Win32.SystemEvents.PowerModeChanged += delegate { Dispatcher.BeginInvoke(new Action(delegate { if (Mode == Quality.Auto) SetQuality(Quality.Auto); })); };
        System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Send); // must still run when the PC is overloaded
        t.Interval = TimeSpan.FromSeconds(1); t.Tick += delegate { Housekeeping(); }; t.Start();
        Loaded += delegate { Housekeeping(); };
    }
    public Quality Level { get { return level; } }
    public void SetQuality(Quality q)
    {
        Mode = q;
        if (q == Quality.Auto)
        {
            bool battery = WF.SystemInformation.PowerStatus.PowerLineStatus == WF.PowerLineStatus.Offline;
            bool weak = (RenderCapability.Tier >> 16) < 2 || Environment.ProcessorCount <= 4;
            q = weak && battery ? Quality.Light : weak || battery ? Quality.Balanced : Quality.High;
        }
        Apply(q);
    }
    void Apply(Quality q) { level = q; S.Density = Share[(int)q]; strikes = 0; frames = 0; fpsTime = 0; wanted = 0; }

    // once a second: stop completely when nobody can see it, keep on top, and step quality down if this PC struggles
    void Housekeeping()
    {
        Sense();
        bool want = !Paused && !locked && !FullscreenApp();
        if (want != running)
        {
            running = want; due = 0; last = 0; frames = 0; fpsTime = 0; wanted = 0; Array.Clear(next, 0, next.Length);
            if (want) { Show(); CompositionTarget.Rendering += Tick; } else { CompositionTarget.Rendering -= Tick; Hide(); }
        }
        if (!running) return;
        Fit(); SetWindowPos(me, new IntPtr(-1), 0, 0, 0, 0, 0x13);
        if (Mode != Quality.Auto || level == Quality.Light || fpsTime < 3) return;
        double cpu; using (System.Diagnostics.Process p = System.Diagnostics.Process.GetCurrentProcess()) cpu = p.TotalProcessorTime.TotalSeconds;
        double wall = Environment.TickCount / 1000.0, load = (cpu - cpuMark) / Math.Max(1, wall - wallMark) / Environment.ProcessorCount, kept = frames / wanted; bool first = cpuMark == 0; cpuMark = cpu; wallMark = wall; frames = 0; fpsTime = 0; wanted = 0;
        if (first) return;
        strikes = kept < 0.7 || load > 0.12 ? strikes + 1 : 0;
        if (strikes >= 2) Apply(level + 1);
    }
    // ---- what Santa reacts to. Only looks at: seconds since last input, and files finishing in Downloads. Nothing is stored or sent.
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public uint size, time; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT l);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern string SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token);
    public bool Downloads = true, Naps = true, Breaks = true; public int NapAfter = 180, BreakAfter = 3600; int active, gifts, fightIdle; React pending = React.None;
    FileSystemWatcher watch; readonly List<EventWaitHandle> signals = new List<EventWaitHandle>();
    static bool Temp(string f) { string e = Path.GetExtension(f).ToLowerInvariant(); return e == ".crdownload" || e == ".part" || e == ".partial" || e == ".download" || e == ".opdownload"; }
    public void Listen()
    {
        try
        {
            watch = new FileSystemWatcher(SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero)); watch.NotifyFilter = NotifyFilters.FileName;
            watch.Renamed += delegate(object o, RenamedEventArgs e) { if (e.OldName != null && e.Name != null && Temp(e.OldName) && !Temp(e.Name)) Dispatcher.BeginInvoke(new Action(delegate { if (Downloads) gifts = Math.Min(5, gifts + 1); })); };
            watch.EnableRaisingEvents = true;
        }
        catch (Exception) { watch = null; } // no Downloads folder: everything else still works
        Signal("SantaOverlay.Pass", React.Cheer); Signal("SantaOverlay.Fail", React.Fail);
    }
    void Signal(string name, React r)
    {
        EventWaitHandle h = new EventWaitHandle(false, EventResetMode.AutoReset, name); signals.Add(h);
        ThreadPool.RegisterWaitForSingleObject(h, delegate { Dispatcher.BeginInvoke(new Action(delegate { pending = r; Sense(); })); }, null, -1, false);
    }
    void Sense()
    {
        LASTINPUT l = new LASTINPUT(); l.size = 8; GetLastInputInfo(ref l); double idle = unchecked((uint)Environment.TickCount - l.time) / 1000.0;
        if (DateTime.UtcNow.Second != second) { second = DateTime.UtcNow.Second; if (idle < 60) active++; else if (idle > 300) active = 0; if (S.Fight && ++fightIdle > 30) SetFight(false); }
        if (!running) { if (S.Fight) SetFight(false); return; }          // anything that happens meanwhile waits until you can see it
        if (pending != React.None) { S.Ask(pending); pending = React.None; }
        while (gifts > 0) { gifts--; S.Deliver(); }
        if (Breaks && active >= BreakAfter) { active = 0; S.Ask(React.Cocoa); }
        if (Naps && idle > NapAfter && !S.Fight) S.Ask(React.Nap); else if (S.Drowsy && idle < 3 && !tryNap) S.Wake();
        if (S.Drowsy && idle > 5) tryNap = false;
    }
    public string FightKey = ""; int second = -1; bool tryNap;
    public void TryNap() { S.Ask(React.Nap); tryNap = true; }
    // During a snowball fight the window catches the mouse; the rest of the time clicks go straight through
    public void SetFight(bool on)
    {
        if (on == S.Fight || me == IntPtr.Zero || (on && !running)) return;
        S.Fight = on; fightIdle = 0; int ex = GetWindowLong(me, -20); SetWindowLong(me, -20, on ? ex & ~0x20 : ex | 0x20);
        Background = on ? new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) : Brushes.Transparent; Cursor = on ? System.Windows.Input.Cursors.Cross : null;
        if (on) { S.Hits = S.Throws = 0; S.Wake(); RegisterHotKey(me, 2, 0, 0x1B); } else UnregisterHotKey(me, 2);
    }
    protected override void OnMouseLeftButtonDown(System.Windows.Input.MouseButtonEventArgs e) { if (S.Fight) { fightIdle = 0; Point p = e.GetPosition(this); S.Throw(p.X / Zoom, p.Y / Zoom); } }
    protected override void OnMouseRightButtonUp(System.Windows.Input.MouseButtonEventArgs e) { SetFight(false); }
    IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done)
    {
        if (msg == 0x312) { SetFight(w.ToInt32() == 1 && !S.Fight); done = true; }
        return IntPtr.Zero;
    }
    void Fit()
    {
        double w = SystemParameters.PrimaryScreenWidth, h = SystemParameters.PrimaryScreenHeight; Rect a = SystemParameters.WorkArea;
        if (Width != w || Height != h) { Left = 0; Top = 0; Width = w; Height = h; }
        if (S == null) S = new Stage(w / Zoom, h / Zoom, a.Bottom / Zoom, a.Top / Zoom); else S.SetArea(w / Zoom, h / Zoom, a.Bottom / Zoom, a.Top / Zoom);
    }
    double last;
    void Tick(object o, EventArgs e)
    {
        int q = (int)level; bool act = S.Acting;
        double now = ((RenderingEventArgs)e).RenderingTime.TotalSeconds, rate = act ? Fps[q] : SnowFps[q], step = 1 / rate;
        if (now == last || now < due - 0.005) return;       // keeps a steady beat instead of drifting past screen refreshes
        due = due == 0 || now - due > step ? now + step : due + step;
        double real = now - last, dt = Math.Min(real, 0.1); if (act && acted && last > 0 && real < 5) { frames++; fpsTime += real; wanted += real * rate; } last = now;
        Track(); S.Update(dt);
        Layer(0, now, SnowFps[q], false); Layer(5, now, LightFps[q], false);
        Layer(1, now, 2, S.Clearing || S.Win != drawnWin); drawnWin = S.Win; Layer(3, now, 2, S.Clearing);
        if (act || acted || S.Drowsy) { Layer(2, now, 0, true); Layer(4, now, 0, true); }
        acted = act;
    }
    void Layer(int i, double now, double rate, bool force)
    {
        if (!force && now < next[i] - 0.005) return;
        if (rate > 0) next[i] = now - next[i] > 1 / rate ? now + 1 / rate : next[i] + 1 / rate;
        using (DrawingContext d = host.V[i].RenderOpen()) S.Render(d, i);
    }
    bool FullscreenApp()
    {
        IntPtr h = GetForegroundWindow(); RECT r;
        if (h == IntPtr.Zero || h == me || !GetWindowRect(h, out r) || (GetWindowLong(h, -16) & 0xC00000) == 0xC00000) return false;
        System.Text.StringBuilder c = new System.Text.StringBuilder(64); GetClassName(h, c, 64); string n = c.ToString();
        if (n == "Progman" || n == "WorkerW" || n.StartsWith("Shell_") || n == "Windows.UI.Core.CoreWindow" || n == "XamlExplorerHostIslandWindow" || n == "ForegroundStaging") return false;
        SD.Rectangle b = WF.Screen.PrimaryScreen.Bounds; return r.L <= b.Left && r.T <= b.Top && r.R >= b.Right && r.B >= b.Bottom;
    }
    void Track()
    {
        IntPtr h = GetForegroundWindow(); RECT r; Rect w = Rect.Empty;
        if (h != IntPtr.Zero && h != me && !IsIconic(h) && !IsZoomed(h))
        {
            System.Text.StringBuilder s = new System.Text.StringBuilder(64); GetClassName(h, s, 64); string c = s.ToString();
            if (c != "Progman" && c != "WorkerW" && !c.StartsWith("Shell_") && c != "Windows.UI.Core.CoreWindow" && c != "XamlExplorerHostIslandWindow"
                && DwmGetWindowAttribute(h, 9, out r, 16) == 0 && r.R > r.L)
                { double k = scale * Zoom; w = new Rect(r.L / k, r.T / k, (r.R - r.L) / k, (r.B - r.T) / k); }
        }
        S.SetWindow(h, w);
    }
    public void Redraw() { Array.Clear(next, 0, next.Length); }
    public void SetPaused(bool p) { Paused = p; Housekeeping(); }
}

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        double dpi; using (SD.Graphics g = SD.Graphics.FromHwnd(IntPtr.Zero)) dpi = Math.Max(1, g.DpiX / 96.0);
        if (args.Length == 2 && args[0] == "--shots") { Sprite.LoadAll(1); Shots(args[1]); return; }
        if (args.Length == 1 && (args[0] == "--pass" || args[0] == "--fail"))
        {
            EventWaitHandle h; if (EventWaitHandle.TryOpenExisting(args[0] == "--pass" ? "SantaOverlay.Pass" : "SantaOverlay.Fail", out h)) { h.Set(); h.Dispose(); }
            return;
        }
        bool first; Mutex m = new Mutex(true, "SantaOverlay.Single", out first); if (!first) return; Sprite.LoadAll(dpi * Overlay.ZoomFor(SystemParameters.PrimaryScreenHeight));
        Application app = new Application(); Overlay w = new Overlay(); w.Listen(); w.Show();
        WF.NotifyIcon ni = new WF.NotifyIcon(); ni.Text = "Santa Overlay - right-click for options"; ni.Icon = MakeIcon(); ni.Visible = true;
        WF.ContextMenuStrip menu = new WF.ContextMenuStrip();
        string[] names = { "Fly the sleigh", "Santa on the scaffold", "Santa shovels snow", "Snow plough truck" };
        for (int i = 0; i < 4; i++) { Scene s = (Scene)(i + 1); menu.Items.Add(names[i], null, delegate { w.S.Play(s); }); }
        menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add("Snowball fight!" + w.FightKey, null, delegate { w.SetFight(true); });
        WF.ToolStripMenuItem rm = new WF.ToolStripMenuItem("Santa's reactions");
        Toggle(rm.DropDown, "Gift when a download finishes", true, delegate(bool v) { w.Downloads = v; });
        Toggle(rm.DropDown, "Nap when I'm away", true, delegate(bool v) { w.Naps = v; });
        Toggle(rm.DropDown, "Cocoa break every hour", true, delegate(bool v) { w.Breaks = v; });
        rm.DropDownItems.Add(new WF.ToolStripSeparator());
        rm.DropDownItems.Add("Try: download finished", null, delegate { w.S.Deliver(); });
        rm.DropDownItems.Add("Try: build passed", null, delegate { w.S.Ask(React.Cheer); });
        rm.DropDownItems.Add("Try: build failed", null, delegate { w.S.Ask(React.Fail); });
        rm.DropDownItems.Add("Try: nap", null, delegate { w.TryNap(); });
        rm.DropDownItems.Add("Try: cocoa break", null, delegate { w.S.Ask(React.Cocoa); });
        menu.Items.Add(rm); menu.Items.Add(new WF.ToolStripSeparator());
        Toggle(menu, "Snow", true, delegate(bool v) { w.S.Snow = v; w.Redraw(); });
        Toggle(menu, "String lights", true, delegate(bool v) { w.S.Lights = v; w.Redraw(); });
        Toggle(menu, "Pause / hide", false, delegate(bool v) { w.SetPaused(v); });
        WF.ToolStripMenuItem qm = new WF.ToolStripMenuItem("Quality");
        foreach (Quality q in Enum.GetValues(typeof(Quality)))
        {
            Quality k = q; WF.ToolStripMenuItem it = new WF.ToolStripMenuItem(k == Quality.Auto ? "Auto (recommended)" : k == Quality.Light ? "Light (older laptops, battery)" : k.ToString());
            it.Tag = k; it.Click += delegate { w.SetQuality(k); }; qm.DropDownItems.Add(it);
        }
        qm.DropDownOpening += delegate { foreach (WF.ToolStripMenuItem it in qm.DropDownItems) it.Checked = (Quality)it.Tag == w.Mode; };
        menu.Items.Add(qm); menu.Items.Add(new WF.ToolStripSeparator());
        menu.Items.Add("Exit", null, delegate { ni.Visible = false; app.Shutdown(); });
        ni.ContextMenuStrip = menu;
        app.Run(); ni.Dispose(); GC.KeepAlive(m);
    }
    static void Toggle(WF.ToolStrip menu, string name, bool on, Action<bool> set)
    {
        WF.ToolStripMenuItem it = new WF.ToolStripMenuItem(name); it.Checked = on; it.CheckOnClick = true;
        it.CheckedChanged += delegate { set(it.Checked); }; menu.Items.Add(it);
    }
    static SD.Icon MakeIcon()
    {
        SD.Bitmap b = new SD.Bitmap(32, 32);
        using (SD.Graphics g = SD.Graphics.FromImage(b))
        {
            g.SmoothingMode = SD.Drawing2D.SmoothingMode.AntiAlias;
            g.FillPolygon(SD.Brushes.Crimson, new SD.Point[] { new SD.Point(4, 23), new SD.Point(16, 3), new SD.Point(27, 10), new SD.Point(27, 23) });
            g.FillEllipse(SD.Brushes.White, 23, 6, 9, 9); g.FillEllipse(SD.Brushes.White, 1, 20, 10, 10); g.FillEllipse(SD.Brushes.White, 21, 20, 10, 10); g.FillRectangle(SD.Brushes.White, 6, 20, 20, 10);
        }
        return SD.Icon.FromHandle(b.GetHicon());
    }
    // self-test: renders each scene to PNG over a fake desktop, without showing anything
    static void Shots(string dir)
    {
        double[] at = { 0, 5.4, 7, 6, 6, 1.7, 2, 4, 6.5, 9, 3.2 };
        for (int i = 1; i <= 10; i++)
        {
            Stage s = new Stage(1280, 720, 676, 0); Rect win = new Rect(180, 300, 620, 340);
            s.SetWindow(new IntPtr(1), win);
            for (int k = 0; k < 300; k++) { s.Now = Scene.None; s.Update(0.001); }
            if (i <= 4) s.Play((Scene)i); else if (i <= 8) s.Ask(new React[] { React.Cheer, React.Fail, React.Nap, React.Cocoa }[i - 5]); else if (i == 9) s.Deliver(); else { s.Fight = true; s.Play(Scene.Shovel); }
            for (double q = 0; q < at[i]; q += 0.033)
            {
                s.Update(0.033); if (i > 4 && i < 10 && s.Now != Scene.None) s.Now = Scene.None;
                if (i == 9 && Math.Abs(q - 5.94) < 0.017) s.Deliver();
                if (i == 10 && Math.Abs(q - 2.31) < 0.017) { s.Throw(700, 200); s.Throw(300, 230); } if (i == 10 && Math.Abs(q - 2.97) < 0.017) s.Throw(560, 330);
            }
            DrawingVisual v = new DrawingVisual();
            using (DrawingContext d = v.RenderOpen())
            {
                d.DrawRectangle(G.B("#2B3A55>#4A5E7E"), null, new Rect(0, 0, 1280, 720)); d.DrawRectangle(G.B("#E9ECF0"), null, new Rect(860, 0, 420, 676));
                d.DrawRectangle(G.B("#1E1E22"), null, win); d.DrawRectangle(G.B("#15171C"), null, new Rect(0, 676, 1280, 44)); s.Render(d);
            }
            RenderTargetBitmap b = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32); b.Render(v);
            PngBitmapEncoder p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b));
            using (FileStream f = File.Create(Path.Combine(dir, "s" + i + ".png"))) p.Save(f);
        }
    }
}
