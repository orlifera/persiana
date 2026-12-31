<div align="center">

<img src="docs/images/icon.png" width="112" alt="">

# Persiana

[![Tests](https://raw.githubusercontent.com/orlifera/persiana/badges/tests.svg)](https://github.com/orlifera/persiana/actions/workflows/tests.yml) [![Core coverage](https://raw.githubusercontent.com/orlifera/persiana/badges/coverage.svg)](#tests) [![Version](https://raw.githubusercontent.com/orlifera/persiana/badges/version.svg)](https://github.com/orlifera/persiana/releases/latest)

**The light of a window across your wallpaper. It follows the real sun and the clouds.**

Native Swift and Metal, for macOS 26 and later on Apple silicon. There is a [version for Windows 11](docs/windows.md) too, in beta.

</div>

| | |
|---|---|
| <img src="docs/images/morning.webp" alt="Stripes of light from a blind, leaning in from the left"><br>Morning, blind | <img src="docs/images/noon.webp" alt="Straight white light through six panes"><br>Noon, panes |
| <img src="docs/images/evening.webp" alt="Warm low light with the shadow of a branch"><br>Evening, leaves | <img src="docs/images/moon.webp" alt="Pale blue light at night"><br>Moonlight, panes |

*The pictures are the app's own light, drawn over a print by Hokusai.*

*Persiana* is Italian for *shutter*. The light lies over whatever wallpaper you use, underneath your icons, on every Space and display. The wallpaper itself is not changed.

From the menu bar you choose a blind, panes or leaves, and how strong the light is. You can switch off the moonlight and the weather, or type in another city.

## Install

    brew install xcodegen
    ./scripts/install.sh         # build, sign with your own certificate if you have one, install

For Windows, see [Persiana for Windows](docs/windows.md).

## Privacy

No account. Persiana takes the city from your Mac's time zone, or the one you type, and asks [Open-Meteo](https://open-meteo.com) where it is. Every half hour it asks for the clouds there, with the position rounded to about 10 km. Switch off "Follow the clouds" and it stops asking; it only goes online again if you type in a city.

Settings are in `~/Library/Application Support/Persiana`.

## Work on it

    ./scripts/test.sh
    xcodegen && open Persiana.xcodeproj

Set `PERSIANA_DATA=/some/folder` to run with other settings than your own. In a debug build, `ALWAYS_VISIBLE=1` keeps it drawing behind other windows.

The reasons behind it all are in [docs/design.md](docs/design.md).

Push a tag like `v1.0.0` and GitHub builds a release. `scripts/deploy-site.sh` then publishes `site/` with it. A build from `install.sh` contains the name on your certificate, so don't share it.

## Tests

GitHub runs the tests on every push. Core coverage is the share of lines in `Sources/Core`, the app's logic, that they run. Windows and calls to macOS are left out of that number. The run fails if it drops below 100%.

GitHub also draws the main screens with invented data and compares them, pixel by pixel, with the pictures in `Tests/Screens`. After a change you want, let GitHub draw the new ones, take them with `swift -O scripts/screens.swift accept`, look at them and commit them.

## License

[MIT](LICENSE).
