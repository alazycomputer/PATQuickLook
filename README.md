# PATQuickLook

Select a `.pat` hatch file in Windows File Explorer and press **Space**. PATQuickLook draws the pattern directly from its line definitions in [QuickLook](https://github.com/QL-Win/QuickLook). It runs offline without AutoCAD or a companion image.

[**Download the plugin**](https://github.com/alazycomputer/PATQuickLook/releases/latest/download/QuickLook.Plugin.PATPreview.qlplugin) · [Download all eight sample files](https://github.com/alazycomputer/PATQuickLook/releases/latest/download/PATQuickLook-examples.zip) · [Release notes](https://github.com/alazycomputer/PATQuickLook/releases)

## Install

1. Install and start QuickLook for Windows.
2. Download the `.qlplugin` file above. Select it in Explorer and press **Space**.
3. Choose **Install** or **Update**, then quit QuickLook from the system tray and reopen it.
4. Extract the sample ZIP. Select a PAT file and press **Space**.

Scroll over the pattern to change its scale. Double-click to return to **1.00×**. The scale is relative to the initial preview and has no physical units.

## Gallery

These images show the plugin’s WPF view at its default scale. Select an image to inspect it at full size or a filename to open its PAT definition.

| Arabesque · [`Ar11.pat`](examples/Ar11.pat) | Traced weave · [`V_MB_WEAVE_FIXED2.PAT`](examples/V_MB_WEAVE_FIXED2.PAT) |
| --- | --- |
| [![Eight-pointed stars framed by interlocking octagons](docs/previews/Ar11.png)](docs/previews/Ar11.png) | [![Irregular woven strands built from short strokes](docs/previews/V_MB_WEAVE_FIXED2.png)](docs/previews/V_MB_WEAVE_FIXED2.png) |

| Flemish cross bond · [`crossf.pat`](examples/crossf.pat) | Gravel · [`GRAVEL.PAT`](examples/GRAVEL.PAT) |
| --- | --- |
| [![Brick courses with alternating dotted headers](docs/previews/crossf.png)](docs/previews/crossf.png) | [![Closely spaced angular stones](docs/previews/GRAVEL.png)](docs/previews/GRAVEL.png) |

| Linked diamonds · [`138.pat`](examples/138.pat) | Basket weave · [`WEAVE3.PAT`](examples/WEAVE3.PAT) |
| --- | --- |
| [![Offset rows of diamonds with short horizontal connectors](docs/previews/138.png)](docs/previews/138.png) | [![Diagonal and orthogonal interlocking bands](docs/previews/WEAVE3.png)](docs/previews/WEAVE3.png) |

| Stepped grid · [`037.pat`](examples/037.pat) | Square tiles · [`043.pat`](examples/043.pat) |
| --- | --- |
| [![Repeating stepped squares with diagonals](docs/previews/037.png)](docs/previews/037.png) | [![Regular square tiles with narrow joints](docs/previews/043.png)](docs/previews/043.png) |

## How it works

The parser reads line angles, origins, offsets and signed dash sequences. The renderer clips parallel lines to a finite preview area and caches the resulting vectors. When you zoom out, it generates more geometry as needed. Pen widths stay in display units.

For files with several definitions, the viewer displays the first valid one. It reports skipped rows and unsupported SHX references. Very dense files may reach a detail limit. For traced patterns with long gaps, the renderer estimates the view from the repeat steps to avoid evaluating large empty regions.

## Build and check the examples

Use Windows, a .NET SDK with the .NET Framework 4.6.2 targeting pack, and PowerShell. Run from the repository root.

```powershell
dotnet build .\src\QuickLook.Plugin.PATPreview.csproj -c Release
if ($LASTEXITCODE) { throw "Release build failed" }
.\src\Scripts\pack-zip.ps1
.\tools\previews.ps1
```

The package is written to `src/QuickLook.Plugin.PATPreview.qlplugin`. The preview tool runs the built viewer on the [sample files](examples), checks for visible strokes, sends a wheel event and verifies that reset restores the original pattern pixels. It writes the default views to [docs/previews](docs/previews). To check another collection without replacing the gallery, supply both folders.

```powershell
.\tools\previews.ps1 -InputFolder 'C:\Hatches' -OutputFolder '.\artifacts\previews'
```

The plugin uses [QuickLook.Common 4.5.0](https://www.nuget.org/packages/QuickLook.Common/4.5.0). See [third-party notices](THIRD-PARTY-NOTICES.txt).
