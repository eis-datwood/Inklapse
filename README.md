<div align="center">
  <img src="src/Inklapse.Desktop/Assets/AppIcon.png" alt="Inklapse app icon" width="132" height="132">

  # Inklapse

  **Draw, time, and export 2D animations on your desktop.**

  [![Latest release](https://img.shields.io/github/v/release/eis-datwood/Inklapse?include_prereleases&label=latest%20release)](https://github.com/eis-datwood/Inklapse/releases)
  ![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
  ![Avalonia 12](https://img.shields.io/badge/Avalonia-12-5B2CF4)
  ![Windows MSI](https://img.shields.io/badge/Windows-MSI-0078D4)

  [Download for Windows](https://github.com/eis-datwood/Inklapse/releases) · [Report an issue](https://github.com/eis-datwood/Inklapse/issues)
</div>

Inklapse is an early preview of a cross-platform animation editor. The current release is a Windows MSI. The app runs on .NET 10 with Avalonia; macOS and Linux packages are planned.

## What you can do

- Draw with adjustable brushes and a true eraser, add shapes, editable text, images, and gradients.
- Arrange frame exposures in a stacked timeline. Drag blocks to move them, drag their edges to change duration, and use onion skin while drawing.
- Put artwork on a persistent background, manage drawing colors, and undo or redo up to 100 edits.
- Save editable `.inklapse` projects and export MP4/H.264 or WebM/VP9 video. The Windows MSI includes FFmpeg, so no separate encoder install is needed.
- Use the dockable toolbox and a focused full-screen drawing view for a tablet workflow.

## Install

Download the MSI from [GitHub Releases](https://github.com/eis-datwood/Inklapse/releases). Run it and launch Inklapse from the Start menu. Windows may ask you to choose Inklapse as the default app for `.inklapse` files. The installer is currently unsigned, so Windows may show a publisher warning.

## Quick start

1. Choose a tool from the left toolbox. Use **V** Move, **M** Marquee, **B** Brush, **E** Eraser, **G** Gradient, or **T** Text. Click a tool for its flyout and settings. Click the overlapping color squares to manage foreground and background colors; **X** swaps them and **D** resets them.
2. Draw on the canvas. Add or duplicate frames in the timeline, then drag exposure blocks or their edges to set when artwork appears. Click the background row to edit artwork visible on every frame.
3. Play the animation, save it as an `.inklapse` project, or choose **File → Export video**. New projects start at 3 FPS; you can change FPS in the editor.

Use **Ctrl+Z** to undo and **Ctrl+Y** or **Ctrl+Shift+Z** to redo (use **Cmd** on macOS). **F11** enters or leaves focused editing; **Escape** exits it. **Ctrl+mouse wheel** zooms the canvas or timeline under the pointer.

If you float the toolbox and cannot see it, choose **View → Locate floating toolbox** to bring it beside the main window.

## Build from source

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), then run:

```powershell
dotnet restore src/Inklapse.Desktop/Inklapse.Desktop.csproj
dotnet run --project src/Inklapse.Desktop/Inklapse.Desktop.csproj
```

On some Windows machines, the SDK is installed at `$env:USERPROFILE\.dotnet\dotnet.exe`; use that executable if `dotnet` cannot find the SDK. Development builds can use FFmpeg on `PATH` for video export. Packaged builds use their bundled `tools/ffmpeg.exe`.

## Contributing and releases

Create a `feature/feature-name` branch and open a pull request against `main`. The app version is set by `VersionPrefix` and `VersionSuffix` in [`Inklapse.Desktop.csproj`](src/Inklapse.Desktop/Inklapse.Desktop.csproj). Public releases are created only when requested, from a tagged commit on `main`.

The [Windows build workflow](.github/workflows/build.yml) runs manually to conserve Actions minutes. It packages the self-contained app and pinned FFmpeg build into an MSI. FFmpeg license, source, and provenance information are included with the installer. The project design notes are local and are intentionally outside source control.
