# Persiana for Windows

The Windows version, in beta. It needs Windows 11.

**What has been tested:** GitHub's Windows machine (Windows Server 2025 build 26100, one display of 1024 x 768 at 100%, no graphics card) builds it on every change and tries it on its desktop. It takes pictures of thirteen wallpapers as Windows draws them: every fit, a plain colour, a photo stored on its side and one with a Display P3 profile, and then of the one Windows comes with. Then Persiana runs, and each must look like the same picture with the light worked out on top of it. Windows shows a JPEG copy of large photos, so there Persiana's colours are very slightly different: they are those of the original. The test also follows a slideshow, opens a file by its icon, uses the panel, restarts Explorer, and checks that the wallpaper is whole after quitting. The light itself is compared with the Mac app's reference pictures.

**What hasn't:** nobody has used it on a real PC. Several displays, scaling above 100%, Windows Spotlight, HDR, HEIC photos, remote desktop, energy saver, a locked screen, a taskbar at another edge, and the Arm build are untested. So is Windows 11 before 24H2, where Explorer builds its desktop in another way.

As on the Mac, the light works mostly by shade: the lit stripes stay close to your wallpaper, and the rest of it gets darker.

## Install

1. Download [x64 or Arm64](https://github.com/orlifera/persiana/releases), from the newest release named *Persiana for Windows*, and unzip it where you want to keep it.
2. Open `Persiana.exe`. It isn't signed, so Windows may warn: **More info**, then **Run anyway**.
3. The sun is next to the clock, perhaps behind the **^**. Drag it out to keep it in sight.

To remove it, switch off *Open when I sign in*, quit it, and delete its folder and `%APPDATA%\Persiana`.

## How it differs from the Mac app

| Mac | Windows |
|---|---|
| A see-through layer over the wallpaper | Windows has no dependable place for one under the icons. Persiana draws your wallpaper again, with the light on it. It reads the wallpaper and never changes it |
| Lies over moving wallpapers too, such as Vinyl | Hides them while the light is on |
| Follows a new wallpaper by itself | Follows it within a few seconds, also in a slideshow |
| Drawn by the graphics card | Drawn by the processor, with the same formulas. On the test machine a still light takes about 0.1% of one core, and moving leaves 2 to 4%. Large displays take more |
| Leaves rest in Low Power Mode and with Reduce Motion | Leaves rest with energy saver and with *Animation effects* switched off |
| The city of the time zone | Windows has fewer time zones than cities, so it also uses the country in Settings. It never asks for your location. If the city is wrong, type yours |
| Enter confirms a city | Enter or the **Set** button |

When there is no light at all, for example at night without the moon, there is no window either: you see Windows' own wallpaper.

Settings are in `%APPDATA%\Persiana\state.json`, and problems are written to `log.txt` next to it. The network is used as on the Mac: [Open-Meteo](https://open-meteo.com) for the city and, every half hour, the clouds, with the position rounded to about 10 km.

## Build it

Needs the .NET 10 SDK, on Windows, macOS or Linux.

    dotnet test windows/tests/Core.Tests
    scripts/build-windows.sh            # or: scripts/build-windows.sh win-arm64

`windows/src/Core` has the logic and the light, `windows/src/App` the app, and `windows/src/Kit` what it shares with my other apps for Windows. `Shade.cs` is the Mac's shader (`Sources/Services/Shade.swift`) translated by hand: change both. `windows/tests/live/live.ps1` is the test on a real desktop. A tag like `windows-v0.1.0` makes a pre-release.

`PERSIANA_DATA=folder` runs it with other settings than your own. For tests, `PERSIANA_TIME`, `PERSIANA_SPEED`, `PERSIANA_CLOUD` and `PERSIANA_LEAVES` fix the clock, the sky and the leaves.
