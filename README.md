# Inklapse

A cross-platform 2D animation desktop app, starting with a minimal Avalonia workspace.

Requires the .NET 10 SDK.

Run:
    dotnet run --project src/Inklapse.Desktop

Build:
    dotnet build Inklapse.sln

The editor defaults to dark mode and provides a white 1280 x 720 drawing page. Drag with the left mouse button to draw pencil strokes. Undo, Redo, and Clear operate on the current session; Clear can be undone. Resizing fits the page without changing artwork coordinates. Use Open, Save, or Save as for .inklapse projects.

The GitHub Actions workflow runs only when started manually, so pushes to the feature branch do not spend Actions credits. It builds a single Windows MSI with the self-contained app, pinned FFmpeg executable, its GPLv3 license, FFmpeg source archive, and provenance notice. The MSI artifact is retained for one day. The bundled encoder supports MP4/H.264 and WebM/VP9 export. This remains a development artifact until the external codec source and build inputs are reviewed for release. macOS and Linux CI builds are paused to conserve GitHub Actions usage. Interactive drawing and platform behavior still need manual testing.

If Windows cannot find an installed SDK, check your user installation:
    & "$env:USERPROFILE\.dotnet\dotnet.exe" --list-sdks

Use that executable in place of dotnet, or add its directory to your PATH.

Use feature/feature-name for working branches and open a pull request targeting main.


History: select an entry in the History panel to restore that state. Undo uses Ctrl+Z (Cmd+Z on macOS); redo uses Ctrl+Y or Ctrl+Shift+Z (Cmd equivalents on macOS). Drawing after undo replaces the redo history. History is session-only.

Animation: use + Frame for a blank frame, Duplicate to copy the selected drawing, and Delete frame to remove it (at least one remains). Select a timeline frame to edit it. New projects start at 3 FPS; existing projects keep their saved FPS. Play loops at 1-60 FPS; selecting a frame stops playback. Onion skin shows neighboring frame artwork and is hidden during playback. Frame edits share undo history. Export is available from File > Export video.

Project files: Open (Ctrl/Cmd+O), Save (Ctrl/Cmd+S), Save as (Ctrl/Cmd+Shift+S). The app also opens a .inklapse project passed as its first command-line argument, ready for a future Windows file association. The versioned .inklapse format stores all frames, strokes, fixed canvas dimensions, and FPS. History and onion-skin preferences are session-only. A dot beside the filename marks changes; opening another file or closing offers Save, Discard, and Cancel. Save writes a temporary sibling file before replacing the destination. Current limits are 64 MB, 10,000 frames, and 2 million points.

The menu bar provides File (New/Open/Save/Save as/Exit), Edit (Undo/Redo/Clear frame), Animation (playback, frame navigation and edits), and View (onion skin/history panel). Ctrl/Cmd+N starts a new animation with an unsaved-change prompt.

Video export: File > Export video offers MP4/H.264 or WebM/VP9, 720p/1080p, and quality presets. It preserves the project FPS timing and delivers a 30 or 60 FPS video with held frames repeated for player compatibility. One loop is exported without audio or onion skin. For development, install FFmpeg on PATH; packaged builds look for a bundled executable. Encoding runs in the background; the dialog remains open until encoding finishes. FPS stays editable during playback; changing it stops playback.

Frame timing: select a frame and set Hold (ticks). At the default 3 FPS, 6 ticks holds that drawing for two seconds. Holds are saved and included in playback and video export; older projects default to one tick per frame.

Windows packaging: run `./scripts/fetch-ffmpeg-windows.ps1` to download and SHA-256 verify the pinned GPLv3 FFmpeg build, then run `./scripts/package.ps1 -FfmpegBinary artifacts/ffmpeg-input/ffmpeg.exe -FfmpegSourceArchive artifacts/ffmpeg-input/FFmpeg-79619c55e3882426a7e511c5e41186c4ba3b2e12-source.zip -FfmpegLicense artifacts/ffmpeg-input/FFmpeg-LICENSE.txt -FfmpegNotice artifacts/ffmpeg-input/FFmpeg-NOTICE.txt`. The published folder contains `tools/ffmpeg.exe` and `licenses/` with the license, FFmpeg source archive, and provenance notice. The FFmpeg source archive does not include the source for all external libraries linked into this build; collect and review those matching sources and build inputs before making a public release. Ordinary Rider builds can use an FFmpeg executable on PATH or copy the pinned one into `bin/.../tools/`.

Windows MSI: after packaging, run `./scripts/build-msi.ps1`. The single-file installer is written to `artifacts/installer/Inklapse-<version>-win-x64.msi`. It installs the self-contained app and FFmpeg, adds a Start menu shortcut, and registers Inklapse as a handler for `.inklapse` files. Windows may ask the user to choose it as the default app. The MSI uses pinned WiX Toolset v5, which predates the v6 maintenance fee and is out of community support; upgrade the installer tool before a long-term release. The MSI version uses `VersionPrefix`; the preview suffix appears in the filename.

To test locally, double-click the MSI in `artifacts/installer`, complete the install, open Inklapse from Start, and check that File > Export video produces an MP4. Right-click a `.inklapse` project and use **Open with > Inklapse** if Windows has not selected it as the default. Uninstall through Windows Settings > Installed apps. The MSI is unsigned, so Windows may show a publisher warning. `build-msi.ps1` embeds its cabinets in the single MSI file.

Development export uses tools/ffmpeg beside the app when packaged, then an FFmpeg executable on PATH. If neither exists, the export dialog reports the missing encoder without crashing. FFmpeg 9.1 was used to verify a short MP4 export locally.

Drawing tools: the left toolbox shows Move (V), Marquee (M), Brush (B), Eraser (E), Gradient (G), and Text (T); shapes and image placement are under More tools. Drag the toolbox header or click its arrow to float it, then use the arrow to dock it again. Click the overlapping color squares to edit foreground and background colors; X swaps them and D resets them. Drag a marquee to select a rectangular area; Delete removes fully enclosed strokes and objects, while Ctrl/Cmd+D clears the selection. Drag the Gradient tool to place an editable rectangle using the two selected colors. Brush size and presets remain in the Brushes flyout. New strokes keep their own color and width when saved or exported. The timeline displays held frames as wider blocks; Hold (ticks) remains the precise duration control.

The Tools panel now has vector icons and direct color swatches. Edit background lets you draw and place editable images or text on a persistent background visible on every frame; turn it off to edit the selected frame. The background is saved in .inklapse files and included in video export. The timeline separates the background from foreground exposures; a frame's Hold (ticks) sets when the following foreground drawing starts.

Timeline rows have an ∞ checkbox that keeps the last block on that row visible through the current end of the animation, including as you add later frames. Use Animation > Extend all rows to end (once) to lengthen each row's last block to the current end without enabling future automatic extension. Both changes can be undone and are saved with the project.

The drawing workspace uses a compact icon rail with a Brushes flyout containing stroke previews, size, opacity, and color. Fine liner, Hard round, Marker, and Broad stroke presets set real stroke size and opacity. The selected preset highlight clears when size or opacity is customized. Opacity is saved per stroke and used in video export.

## Versioning and releases

The application version has one source of truth: `VersionPrefix` and `VersionSuffix` in `src/Inklapse.Desktop/Inklapse.Desktop.csproj`. It is shown in Help > About Inklapse and in the published assembly metadata. Use `MAJOR.MINOR.PATCH` for stable releases and `MAJOR.MINOR.PATCH-preview.N` for test releases. The `.inklapse` project file's `Version` field is a separate format version; change it only when the file format requires migration.

When a release is ready, update the project version in a PR, merge to `main`, then create a matching annotated Git tag such as `v0.1.0-preview.1` on the merged commit. Create the GitHub Release from that tag and mark preview versions as prereleases. Do not tag a feature branch or reuse a tag for a different build. Attach tested platform packages built from that commit. The existing `scripts/package.ps1` requires an FFmpeg binary plus its corresponding source archive and license; those dependencies and platform packages must be prepared before publishing a release.

Timeline: each foreground drawing occupies its own row. Rows are staggered according to their start time, and each block's width represents its hold. Drag the light right-edge handle to change the hold; release creates one undoable edit. Hover a block to see start and duration in seconds. Click a row to edit that frame, or click the background row to edit artwork visible throughout. The numeric Hold control remains available for precise values.
