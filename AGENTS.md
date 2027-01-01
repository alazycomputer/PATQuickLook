# Working on PATQuickLook

This repository is the development checkout for the Windows QuickLook PAT viewer. The complete working plugin lives in `src/Plugin.cs`. See [the development guide](docs/development.md) for the data flow and regression history.

- Inspect the current branch and local changes before editing. Work from this checkout. A previous chat, handoff archive, local QuickLook installation and private pattern library are unnecessary.
- Preserve the compact WPF layout, clipped white canvas, dark strokes, wheel scaling and double-click reset. Keep the default views of 037 and 043 stable. Avoid changes to the renderer unrelated to the requested fix.
- Test the actual viewer. `Plugin.View` builds `PatCanvas`. The separate bitmap helper in `PatRenderer` is not the live preview.
- On Windows, run `./build.ps1` from PowerShell. It verifies the package, geometry, viewer interaction and checked-in images. Outputs go under `artifacts/` and the plugin package under `src/`.
- On other systems, use the Windows build and preview checks workflow for the branch or pull request. Check the commit the run tested. State which tests ran and which remain unverified.
- Treat `docs/previews/` as reviewed references. Inspect generated images before committing any intentional baseline change. Do not replace references simply to make a failing test pass.
- Keep local hatch collections, private drawings, user paths and installation backups out of the public repository. Only add samples cleared for publication.
- Keep the two metadata files and the assembly and file versions in sync for releases. Tests and documentation changes do not require a plugin version bump.
