# Waltz and Jam ultrawide (21:9) fix

A small BepInEx plugin that makes Waltz and Jam render at your monitor's native resolution, with the UI at its normal size.

The game only offers 16:9 resolutions (plus 3840x1440), so on a 3440x1440 monitor it runs at 2560x1440 with black bars on both sides.

| Before | After |
| --- | --- |
| ![Gameplay at 2560x1440 with black bars](images/before-gameplay.jpg) | ![Same room at 3440x1440](images/after-gameplay.jpg) |

![Main menu at 3440x1440](images/after-menu.jpg)

![Shop at 3440x1440](images/after-shop.jpg)

Tested with:

- Game version 1.0.0 r59899 (Steam), Unity 6000.0.74f1, IL2CPP
- BepInEx 6.0.0-be.793 (Unity IL2CPP, win-x64)
- 3440x1440 monitor, fullscreen mode

It should work on other wide resolutions (2560x1080, 5120x1440), but only 3440x1440 was tested.

This is an unofficial fan mod, not affiliated with Flyway Games. No game file is modified.

## What the mod does

1. **Forces the resolution.** Once per second it checks whether the game is in fullscreen at a resolution other than the target, and calls `Screen.SetResolution` with the monitor's native size. It also patches `Screen.SetResolution` and the game's own `GGameSettingManager.ApplyResolution`, so any later attempt to go back to 2560x1440 is rewritten.
2. **Fixes UI scaling.** A few canvases (main menu, loading screen and others) scale with screen *width*, which makes them about 34% too big at 21:9; the logo overlaps the Start button. The mod switches those canvases to scale with *height* instead. Most of the in-game UI already uses Unity's `Expand` mode and needs no change.

The cameras need no fix. They are perspective cameras with a fixed vertical FOV, so a wider screen simply shows more of the scene on the sides.

## Why editing the config file is not enough

The game stores its settings in `%USERPROFILE%\AppData\LocalLow\Flyway Games\WaltzAndJam\Save\RELEASE\<steam id>\Common\GGameConfigData.dat`, a gzip-compressed JSON file with `screenWidth` and `screenHeight` fields.

Changing those to 3440x1440 does nothing visible. The game keeps the value in the file, but it still starts at the last resolution Unity saved (2560x1440), and whenever it applies a resolution it normalises it back to its own supported list. Unity then letterboxes that 16:9 image inside the fullscreen window. So the fix has to run inside the game.

## Requirements

- [BepInEx 6 bleeding edge build](https://builds.bepinex.dev/projects/bepinex_be), the file named `BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.XXX.zip`
- [.NET SDK](https://dotnet.microsoft.com/download) 6 or newer, to compile the plugin

## Step 1: install BepInEx

1. Close the game.
2. On the BepInEx builds page, expand the newest build and download `BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.XXX.zip`.

   ![BepInEx builds page](images/01-bepinex-builds.png)

3. Extract the zip into the game folder, next to `WaltzAndJam.exe`. By default that is `C:\Program Files (x86)\Steam\steamapps\common\WaltzAndJam`.

   ![Game folder after extracting BepInEx](images/02-game-folder.png)

4. Start the game once from Steam. The first launch takes a few minutes: BepInEx downloads the Unity base libraries and generates the interop assemblies in `BepInEx\interop`.
5. When you reach the main menu, close the game. Check that `BepInEx\LogOutput.log` ends with `Chainloader startup complete`.

Optional: to hide the console window that opens with the game, set `Enabled = false` under `[Logging.Console]` in `BepInEx\config\BepInEx.cfg`.

## Step 2: get the plugin source

Download or clone this repository. The plugin is two files in [`src`](src):

- [`WaltzAndJamUltrawide.csproj`](src/WaltzAndJamUltrawide.csproj): if your game is not in the default Steam folder, edit the `GameDir` line.
- [`Plugin.cs`](src/Plugin.cs)

The project references the DLLs that BepInEx generated in step 1, so step 1 has to be done first.

## Step 3: build and install

Open a terminal in the `src` folder and run:

```
dotnet build -c Release
```

![dotnet build output](images/03-build.png)

Copy `bin\Release\net6.0\WaltzAndJamUltrawide.dll` into `BepInEx\plugins\WaltzAndJamUltrawide\` inside the game folder (create the folder).

![Plugin folder](images/04-plugin-folder.png)

## Step 4: play

Start the game from Steam in fullscreen. About a second after launch the image switches to your native resolution and fills the screen.

After the first run, the options are in `BepInEx\config\community.waltzandjam.ultrawide.cfg`:

- `Enabled`: turn the resolution override on or off
- `Width` / `Height`: set a specific resolution; `0` means native
- `ScaleWithHeight`: turn the UI scaling fix on or off

## Known limitations

- The in-game options menu still shows 2560x1440, because the game's resolution list is not changed. The actual render resolution is the forced one.
- The mod only acts in fullscreen. Windowed mode is left alone.
- Not every screen and cutscene was checked at 21:9. UI elements pinned to the screen edge may sit differently than at 16:9.
- After a game update, the first launch is slow again while BepInEx regenerates its files. If the update renames `GGameSettingManager.ApplyResolution`, rebuild the plugin; the periodic check alone is enough to keep the fix working, so you can also delete that patch class.

## How the patch points were found

For anyone who wants to do the same for another Unity IL2CPP game:

1. `WaltzAndJam_Data\il2cpp_data\Metadata\global-metadata.dat` contains every class and method name as plain text. Searching it for "Resolution" showed `GGameSettingManager`, `ScreenResolutionOption` (the hard-coded list) and `ApplyResolution`.
2. After BepInEx runs once, `BepInEx\interop\Assembly-CSharp.dll` has the full method signatures. Any .NET decompiler (ILSpy, dnSpy) opens it; there are no method bodies, but the names and parameters are enough to write Harmony patches.
3. A throwaway plugin that logged `Screen.width`, `Screen.height` and each camera's `rect` and `aspect` every few seconds showed that the cameras were fine and only the back buffer was stuck at 2560x1440. Logging every `CanvasScaler` showed which canvases scaled with width.

## Uninstall

Delete from the game folder: the `BepInEx` and `dotnet` folders, and the files `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version` and `changelog.txt`.

## Steam guide version

[`STEAM_GUIDE.txt`](STEAM_GUIDE.txt) is the same tutorial in Steam's guide markup.
