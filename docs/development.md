# Developing PATQuickLook from a clean checkout

## Start on another computer

Open [alazycomputer/PATQuickLook](https://github.com/alazycomputer/PATQuickLook) in a Codex environment with access to the repository, or clone it and open the cloned directory in Codex. Your account needs write access to push a branch. The repository includes [project instructions](../AGENTS.md), source, test inputs and reviewed preview images.

A useful first request for Codex is “Read AGENTS.md and docs/development.md, inspect the current branch and run the Windows checks before changing the renderer.”

### Windows

Use 64-bit Windows with Git, PowerShell, a current .NET SDK (10 or newer) and the .NET Framework 4.x desktop runtime with WPF. The test scripts use the framework compiler under the Windows directory. The first restore needs access to NuGet. The targeting assemblies and QuickLook.Common are NuGet dependencies, so a separate QuickLook or AutoCAD installation is unnecessary for the build.

```powershell
git clone https://github.com/alazycomputer/PATQuickLook.git
Set-Location PATQuickLook
.\build.ps1
```

The script restores the versions in [packages.lock.json](../src/packages.lock.json), builds Release, checks the metadata version, packages the plugin and verifies the three extracted files against the build. It tests the packaged DLL in a separate WPF process. Find the installable file at `src/QuickLook.Plugin.PATPreview.qlplugin`. Test PNGs appear in `artifacts/previews/`. The build leaves installed plugins and gallery images untouched.

When intentionally changing a package version, edit the project, run `dotnet restore ./src/QuickLook.Plugin.PATPreview.csproj --force-evaluate`, review the lockfile change and run the full build.

### Other computers and cloud workspaces

Edit the same checkout on macOS or Linux. Push the branch or open a pull request to run [Windows build and preview checks](https://github.com/alazycomputer/PATQuickLook/actions/workflows/windows.yml). The workflow can also be started manually on GitHub. Open the run for your commit to inspect logs and download the **PATQuickLook** and **preview-images** artifacts. Extract the artifact ZIP to get the plugin file. CI builds do not publish releases.

For GitHub CLI users, these commands show the run for a pushed commit.

```sh
gh run list --workflow windows.yml --commit "$(git rev-parse HEAD)"
gh run watch RUN_ID --exit-status
gh run download RUN_ID -D artifacts/ci
```

Live Explorer testing requires Windows and QuickLook. Follow the [installation steps](../README.md#install), then try Space on 037, 043 and the traced weave. Check wheel zoom, double-click reset, clipping and switching between files.

## Renderer and historical failures

1. `Plugin.View` reads the file through `PatParser`, displays the first usable definition and places the preview in a bordered grid. Malformed rows and SHX shape references are reported. External shape files are unsupported.
2. `PatRenderer` projects the sample bounds onto each family’s normal. Delta Y is perpendicular spacing. Delta X shifts the dash sequence along the tangent. Signed dash lengths encode strokes and gaps. Zero produces a visible dot. A repeat is clipped to the finite sample before display.
3. The old smallest-offset heuristic could land entirely inside a gap. The 1.2.0 implementation estimates the view from typical cycle area and density. It bounds work separately from output to avoid silent loss of late families. Use the supplied traced weave to exercise the 1.2.1 fallback for long blank tails.
4. `PatCanvas` freezes the default drawing and caches additional paths for zoom. The viewport remains clipped and pen widths stay in display units. Reset also restores the original footer to prevent a wrapped line from shifting the canvas.

## Regression checks

[Regression.cs](../tests/Regression.cs) generates small fixtures for inline comments, invalid numbers, negative and zero spacing, distant origins, dots, tiny units, gap-only work limits and long descriptions. [Preview.cs](../tools/Preview.cs) invokes the viewer, checks visible marks, sends a wheel event and checks the reset pixels. An offscreen event test does not test the Windows shell hook.

The suite compares the pattern region of each generated 760 × 620 PNG against the [gallery](previews), excluding the title and footer. Mean grayscale error must stay below 1 on a 0–255 scale. Inspect differences on a failed run. Never use the generated output directory as the reference directory. For an intentional change, review the affected images and copy only the approved ones into the gallery.

### Optional local collections

After building, pass a directory containing additional PAT files. These previews are local and ignored by Git.

```powershell
.\tools\previews.ps1 -InputFolder 'D:\Hatches' -OutputFolder '.\artifacts\local'
```

To test a specific installation, also pass `-PluginDirectory` pointing to the plugin folder and optionally `-CommonDll` pointing to the host's QuickLook.Common.dll. The script copies the binaries into an isolated runner folder. Only use trusted assemblies. The gallery comparison is enabled by the main build for the bundled samples. External collections use visibility, zoom and reset checks.

## Release checklist

Update both metadata files and both version attributes in Plugin.cs together. Run the Windows build, inspect the affected patterns and test the downloaded package on Windows. Tag the verified commit and attach the .qlplugin and an examples ZIP to its GitHub release. Keep previous release tags intact. The plugin is built from the current checkout, not a local installation.
