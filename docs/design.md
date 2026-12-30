# Persiana: design

**Goal:** the light of a window on the wallpaper, where and how the real sun would put it.

**Constraints:** macOS 26 or later, Swift only, the wallpaper itself is never changed, works without a network.

**Approaches considered:** baking the light into a copy of the wallpaper (changes the user's setting, fails with moving wallpapers), a set of ready-made shadow pictures (they cannot follow the sun), a see-through window with one Metal shader (chosen).

**Decisions**
- The sun's position is worked out on the Mac from the date and a place (`Sources/Core/Sun.swift`). Tests compare it with known noons, sunrises and sunsets.
- The place is the city in the Mac's time zone, or one that is typed in. Location Services is not used, so there is no permission to ask for.
- Clouds come from Open-Meteo every half hour, with the position rounded to 0.1 degree. Without an answer, only the sun counts.
- The light is not a physical simulation. The window turns to the sun's side of the day, so there is light from sunrise to sunset.
- Moonlight does not follow the real moon.
- Blind and panes are drawn once a minute. Leaves are drawn 12 times a second, only while the desktop can be seen, and stand still in Low Power Mode and with Reduce Motion.
- The window lies above those of [Vinyl](https://github.com/orlifera/vinyl) and [Oblò](https://github.com/orlifera/oblo), and under the icons.
- The landing page runs the same shader, translated to WebGL by hand, and [the Windows version](windows.md) has it in C#. Change all three.
