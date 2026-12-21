# Third-party notices

**Vectorite** is © 2026 Per Hejndorf and is licensed under the [MIT License](LICENSE), except where stated below. This file lists the third-party components and assets it uses, each under its own licence. Licence texts and copyright notices are kept by the upstream projects at the *Source* links; where a licence requires its notice to travel with binaries, the upstream package already carries it.

_Last reviewed: 2026-12-21. Versions are the ones resolved in this repository at that date; Dependabot keeps them current, so check the project files for the exact version of a given release._

## Libraries included in the application

| Library | Version | Licence | Source | Modified |
|---|---|---|---|---|
| SkiaSharp (with the native Skia library) | 4.159.0 | MIT (Skia: BSD-3-Clause) | [NuGet](https://www.nuget.org/packages/SkiaSharp/4.159.0) · [source](https://github.com/mono/SkiaSharp) | No |
| SkiaSharp.HarfBuzz | 4.159.0 | MIT | [NuGet](https://www.nuget.org/packages/SkiaSharp.HarfBuzz/4.159.0) · [source](https://github.com/mono/SkiaSharp) | No |
| HarfBuzzSharp (with the native HarfBuzz library) | 15.0.0.100 | MIT (HarfBuzz: Old MIT) | [NuGet](https://www.nuget.org/packages/HarfBuzzSharp/15.0.0.100) · [source](https://github.com/mono/SkiaSharp) · [HarfBuzz](https://github.com/harfbuzz/harfbuzz) | No |
| Svg.Skia, with Svg.Model, Svg.Custom, Svg.SceneGraph, Svg.Animation and ShimSkiaSharp | 6.0.0 | MIT; Svg.Custom contains code from SVG.NET under the Microsoft Public License (MS-PL) | [NuGet](https://www.nuget.org/packages/Svg.Skia/6.0.0) · [source](https://github.com/wieslawsoltes/Svg.Skia) · [SVG.NET](https://github.com/svg-net/SVG) | No |
| ExCSS | 4.3.2 | MIT | [NuGet](https://www.nuget.org/packages/ExCSS/4.3.2) · [source](https://github.com/TylerBrinks/ExCSS) | No |
| Velopack | 1.3.39-g8d2844f | MIT | [NuGet](https://www.nuget.org/packages/Velopack/1.3.39-g8d2844f) · [source](https://github.com/velopack/velopack) | No |

## Assets

| Asset | Licence | Notes |
|---|---|---|
| App icon (`src/Vectorite/app.ico`) | MIT, as this repository | Made for this project |
| Buy Me a Coffee button (`src/Vectorite/Assets/bmc-button.png`) | Buy Me a Coffee brand asset | Used as a link to the author's page |

## Used from Windows, not included

| Component | Notes |
|---|---|
| Segoe UI Emoji and the other installed fonts | Text and emoji are drawn with the fonts on your PC. Saved SVG files and exports contain the drawn outlines or pictures of the glyphs you placed, not the font files. |
| Segoe Fluent Icons | The icons on the title bar |

## Runtime requirements, not included

| Component | Licence | Source |
|---|---|---|
| .NET 10 Desktop Runtime | MIT | [dotnet.microsoft.com](https://dotnet.microsoft.com/download/dotnet/10.0); the installer adds it when missing |
