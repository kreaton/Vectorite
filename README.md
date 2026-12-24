# Vectorite

[![Release](https://img.shields.io/github/v/release/kreaton/Vectorite)](https://github.com/kreaton/Vectorite/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
![Windows](https://img.shields.io/badge/platform-Windows-lightgrey)
![.NET 10](https://img.shields.io/badge/.NET-10-lightgrey)
![WPF](https://img.shields.io/badge/UI-WPF-lightgrey)
[![GitHub stars](https://img.shields.io/github/stars/kreaton/Vectorite?style=flat&logo=github&color=yellow)](https://github.com/kreaton/Vectorite/stargazers)

⭐ If Vectorite earns a place on your machine, [star it on GitHub](https://github.com/kreaton/Vectorite). It's free, made by one developer, and stars are how other people find it. I'd also be grateful if you <a href="https://www.buymeacoffee.com/phejndorf"><img src="https://img.shields.io/badge/buy%20me%20a%20coffee-FFDD00?style=flat&logo=buymeacoffee&logoColor=black" alt="buy me a coffee ☕" align="top"></a> to show your appreciation.

⬇️ **[Download the installer](https://github.com/kreaton/Vectorite/releases/latest/download/Vectorite-win-Setup.exe)** · [How to install](#install)

![Vectorite with a sailing-boat logo on the canvas, the drawing tools on the left and the layers on the right](images/screenshot.png)

**A vector editor for logos and icons, for Windows.**

Draw with rectangles, ellipses, stars, hearts, polygons, lines, text, emoji and the pen, combine shapes into new ones, line them up, and give them fills, gradients and outlines. Save the drawing as SVG and export it as a PNG of any size, a multi-size `.ico`, or a whole set of app-icon PNGs from 16 to 1024 px in one go.

## Install

**[Download the installer](https://github.com/kreaton/Vectorite/releases/latest/download/Vectorite-win-Setup.exe)** and run it. If your PC doesn't have the .NET 10 Desktop Runtime yet, the installer adds it.

The installer isn't code-signed and not many people have downloaded it yet, so expect warnings along the way.

The [illustrated install guide](https://kreaton.github.io/WindowsApps/#install) shows each step, and also covers [other blockers](https://kreaton.github.io/WindowsApps/#blocked) such as Smart App Control, antivirus and work PCs.

**You only need to install it once: the app updates itself.** It checks for a newer version each time it starts, downloads it in the background and installs it when you close the app.

## What it does

- Shapes: rectangle, rounded rectangle, ellipse, line, triangle, polygon, star and heart, plus text, emoji and images
- Pen: click for corners, drag for curves, click the first point to close, Enter to finish an open line
- Combine shapes: union, subtract, intersect, exclude
- Align left, centre, right, top, middle or bottom; one object (or one group) aligns to the canvas
- Group and ungroup, bring forward and send back, flip and rotate, and a layer list
- Fills, two-colour gradients at any angle, outlines and opacity. The colour picker has a palette, hue, saturation, brightness, transparency and hex, and new shapes get the colours you picked last
- Grid, and snapping to objects and the grid
- Import images, SVG files and icons. Simple SVG shapes become editable, with gradients replaced by a single colour (Vectorite tells you when it does this); files using text, CSS or clipping are placed as one scalable graphic that you can move, resize and rotate
- Save as SVG; export a PNG at any size, a multi-size `.ico`, or a PNG set for app icons; copy the canvas to the clipboard as PNG

## Keyboard shortcuts

| Key | Action |
| --- | --- |
| V, R, U, E, L, S, T, P | Select, rectangle, rounded, ellipse, line, star, text, pen |
| Ctrl+N, Ctrl+O | New, open |
| Ctrl+S, Ctrl+Shift+S | Save SVG, save as |
| Ctrl+I | Import image, SVG or icon |
| Ctrl+E | Export PNG |
| Ctrl+Z, Ctrl+Y | Undo, redo |
| Ctrl+X, Ctrl+C, Ctrl+V | Cut, copy, paste |
| Ctrl+D, Del | Duplicate, delete |
| Ctrl+A | Select all |
| Ctrl+G, Ctrl+Shift+G | Group, ungroup |
| Ctrl+] / Ctrl+[ | Bring forward / send backward (with Shift: to front / to back) |
| Ctrl++, Ctrl+-, Ctrl+0 | Zoom in, zoom out, fit to window |
| Arrows | Nudge by 1 px (Shift: 10 px) |
| Enter, Esc | Finish or cancel a pen line |
| F1 | About |

Shift keeps proportions, straight lines and 15° rotation steps while you drag. Text, emoji and images keep their proportions unless Shift is held. The mouse wheel zooms; drag with the middle button, or hold Space and drag, to pan.

## Good to know

- The blue bar at the top holds the menu and the tools: **New**, **Open** and **Save**; **PNG** and **ICO** export; **Undo** and **Redo**; the six align buttons; and **Fit**. The name of the open file is in the middle, **About** at the right.
- Saved SVG files store text and emoji as outlines, so they look the same on a PC without your fonts. The editable text is kept inside the file for Vectorite, so it stays editable when you open the file again. Files saved under its earlier name, Logo Studio, open too.
- Emoji with flat colour layers are saved as vectors; any other colour glyph is embedded as a picture.
- The only network traffic is the update check against this repository's releases.
- The version is shown in **About**, with the build time and commit.

## Credits

Made by Per Hejndorf, with Claude (Anthropic). **About** lists the libraries too.

- [SkiaSharp](https://github.com/mono/SkiaSharp) (MIT), for drawing, path operations and export
- [HarfBuzz](https://github.com/harfbuzz/harfbuzz) through HarfBuzzSharp (MIT), for shaping text
- [Svg.Skia](https://github.com/wieslawsoltes/Svg.Skia) by Wiesław Šoltés (MIT), for importing SVG files
- [Velopack](https://velopack.io), for installs and updates

© 2026 Per Hejndorf

---

## For developers

The app is built with WPF on .NET 10. Drawing, text and export use SkiaSharp, and installs and updates use Velopack.

| Folder | What's there |
|---|---|
| `src/Vectorite.Core` | The document model, geometry, colours, text layout and colour fonts, rendering, PNG and ICO export, SVG save and import. No WPF |
| `src/Vectorite/MainWindow` | Title bar with the menu and tools, the property panel, layers, commands and keyboard shortcuts |
| `src/Vectorite/CanvasView`, `Editor` | The drawing canvas with its tools, and the selection and undo history |
| `src/Vectorite/ColorPicker`, `Dialogs`, `EmojiWindow` | The colour picker, the New and export dialogs, the emoji picker |
| `src/Vectorite/AboutWindow`, `BuildInfo`, `Updater`, `Program` | About, version stamping, background updates and Velopack's start-up hook |

### Build and run

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). You can also open `Vectorite.slnx` in a Visual Studio version that supports .NET 10.

```powershell
dotnet build Vectorite.slnx
```

```powershell
dotnet run --project src/Vectorite
```

### Releases

Every push to `main` builds and publishes the next version as a GitHub release (`.github/workflows/release.yml`, which runs `src/Vectorite/BuildRelease.ps1` with [Velopack](https://velopack.io)). To push without releasing, add `[skip ci]` to the commit message. To build an installer locally without publishing, run `src\Vectorite\BuildRelease.ps1 -LocalOnly`. It needs the vpk tool at the same version as the Velopack package:

```powershell
dotnet tool install -g vpk --version 1.3.39-g8d2844f
```

The repository must stay public, because the update check reads its releases without logging in.

### Versioning

Major.Minor is set by hand in [`Directory.Build.props`](Directory.Build.props). `BuildRelease.ps1` continues the patch number from the latest GitHub release with that Major.Minor; local builds are x.y.0. The .NET SDK adds the git commit, and `Directory.Build.props` stamps the build time.

## Changelog

See [CHANGELOG.md](https://github.com/kreaton/Vectorite/blob/changelog/CHANGELOG.md) for what changed in each release. It is rebuilt from the commit history after every release (`.github/workflows/changelog.yml`).

## License & Authorship

This project is distributed under the terms of the [MIT License](LICENSE).

**AI authorship note:** Most of the source code in this repository was generated with AI coding agents (Claude Code), under my direction and review. Purely AI-generated material may not be eligible for copyright protection in some jurisdictions. To the extent any part of this project is protected by copyright, it is licensed under the MIT License, and the license's warranty and liability disclaimers apply to the project as a whole.

<!-- notices:start -->
### Independent development

Vectorite is an independent, personal project developed by Per Hejndorf. It is not affiliated with, endorsed by or sponsored by Microsoft or any other rights holder. Product names and logos are trademarks of their respective owners and are used only to identify the services and tools the project works with.

### Third-party notices and asset provenance

[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) lists every third-party library the project uses, with version, licence, source and whether it was modified. It also records where the icon and images came from and how they are licensed.
<!-- notices:end -->
