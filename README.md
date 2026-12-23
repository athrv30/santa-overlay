# Santa Overlay

A small Santa who lives on your Windows desktop and reacts to what you do. Your clicks go straight through him, so you can keep working while it snows.

![Preview](docs/preview.jpg)

## Get started

1. Unzip the folder anywhere.
2. Double-click `SantaOverlay.exe`. There is nothing to install.
3. Right-click the **Santa hat icon** near the clock for all options. It may be hidden under the `^` arrow.

Needs Windows 10 or 11. It does not run on macOS, Linux or phones.

### "Windows protected your PC"

You will probably see this, because the app is not digitally signed. Click **More info**, then **Run anyway**. If you would rather not trust a download, the full source code is in the repository and `build.cmd` compiles it in a few seconds using the compiler that comes with Windows. PCs with Smart App Control turned on may block the app completely.

## What Santa does

| When | Santa |
|---|---|
| Every so often | Flies past, wipes your screen, shovels snow off your window, or ploughs the taskbar |
| A download finishes | Sends a gift down by parachute |
| Your build passes | Cheers, with confetti |
| Your build fails | Panics |
| You are away for 3 minutes | Takes a nap |
| You have worked for an hour | Brings cocoa and suggests a break |

You can switch off the download, nap and cocoa reactions, or try any of them, under **Santa's reactions** in the menu.

### Snowball fight

Press **Ctrl+Alt+S** and click to throw. If another program already uses that shortcut, Santa picks a different one and shows it in the menu. Press **Esc** or right-click to finish.

### Build reactions (for developers)

Put `santa` in front of any command:

    santa npm run build
    santa dotnet test

Santa cheers if the command succeeds and panics if it fails. The exit code is passed on unchanged. Keep `santa.cmd` in the same folder as `SantaOverlay.exe`, and either add that folder to your PATH or type the full path to `santa.cmd`.

## Slow laptop?

Quality is chosen automatically and drops if the PC struggles. You can also set it yourself under **Quality**: *Light* suits older laptops and battery power. Santa pauses when a full-screen app is in front or the screen is locked.

## Privacy

- The app has no internet features. It sends nothing and saves nothing.
- To react, it checks how long ago you last used the mouse or keyboard (not what you typed or clicked), when a browser finishes a file in your Downloads folder, and the position of the window you are using so snow can sit on it.

## Remove it

Right-click the Santa hat, choose **Exit**, and delete the folder. It does not add itself to startup.

## Known limits

- Shows on the main monitor only.
- If you change display scaling while it is running, restart it.

## Build from source

Run `build.cmd`. The characters are 3D models rendered in Blender; the scripts are in `tools/`:

    cd tools
    mkdir out
    blender -b --factory-startup -P render_characters.py -- cheer all out 64
    python pack_sprites.py

`pack_sprites.py` needs every character rendered first (the names are listed at the top of that file), plus `numpy` and `opencv-python`.

## Licence

MIT. See `LICENSE`. Built with C#, WPF and Blender, with help from Claude Code.
