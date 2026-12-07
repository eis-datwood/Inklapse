# Inklapse

A cross-platform 2D animation desktop app, starting with a minimal Avalonia workspace.

Requires the .NET 10 SDK.

Run:
    dotnet run --project src/Inklapse.Desktop

Build:
    dotnet build Inklapse.sln

The editor defaults to dark mode and provides a white 1280 x 720 drawing page. Drag with the left mouse button to draw pencil strokes. Undo, Redo, and Clear operate on the current session; Clear can be undone. Resizing fits the page without changing artwork coordinates. Use Open, Save, or Save as for .inklapse projects.

Pull requests run Release builds on Windows, macOS, and Linux. These checks verify compilation; interactive drawing and platform behavior still need manual testing.

If Windows cannot find an installed SDK, check your user installation:
    & "$env:USERPROFILE\.dotnet\dotnet.exe" --list-sdks

Use that executable in place of dotnet, or add its directory to your PATH.

Use feature/feature-name for working branches and open a pull request targeting main.


History: select an entry in the History panel to restore that state. Undo uses Ctrl+Z (Cmd+Z on macOS); redo uses Ctrl+Y or Ctrl+Shift+Z (Cmd equivalents on macOS). Drawing after undo replaces the redo history. History is session-only.

Animation: use + Frame for a blank frame, Duplicate to copy the selected drawing, and Delete frame to remove it (at least one remains). Select a timeline frame to edit it. Play loops at 1-60 FPS; selecting a frame stops playback. Onion skin shows the previous frame in red and next in blue without wrapping at the ends, and is hidden during playback. Frame edits share undo history. Each frame lasts one tick; video export is not available yet.

Project files: Open (Ctrl/Cmd+O), Save (Ctrl/Cmd+S), Save as (Ctrl/Cmd+Shift+S). The versioned .inklapse format stores all frames, strokes, fixed canvas dimensions, and FPS. History and onion-skin preferences are session-only. A dot beside the filename marks changes; opening another file or closing offers Save, Discard, and Cancel. Save writes a temporary sibling file before replacing the destination. Current limits are 64 MB, 10,000 frames, and 2 million points.

The menu bar provides File (New/Open/Save/Save as/Exit), Edit (Undo/Redo/Clear frame), Animation (playback, frame navigation and edits), and View (onion skin/history panel). Ctrl/Cmd+N starts a new animation with an unsaved-change prompt.

Video export: File > Export video offers MP4/H.264 or WebM/VP9, 720p/1080p, and quality presets. Uses the project FPS and exports one loop without audio or onion skin. Install FFmpeg separately and make it available on PATH, or enter its executable path in the dialog. Encoding runs in the background; the dialog remains open until encoding finishes. FPS stays editable during playback; changing it stops playback.

Frame timing: select a frame and set Hold (ticks). At 12 FPS, 24 ticks holds that drawing for two seconds. Holds are saved and included in playback and video export; older projects default to one tick per frame.

Release packaging: scripts/package.ps1 publishes a self-contained app and copies an FFmpeg executable, its exact corresponding source archive, and license into the release folder. Provide all three paths. Choose an FFmpeg build with libx264 and libvpx-vp9; review its GPL obligations before distributing. The ordinary development build contains no FFmpeg binary.

Development export uses tools/ffmpeg beside the app when packaged, then an FFmpeg executable on PATH. If neither exists, the export dialog reports the missing encoder without crashing. FFmpeg 9.1 was used to verify a short MP4 export locally.

Drawing tools: choose Pencil, Line, Rectangle, or Ellipse from the Tools panel. Set stroke width and choose a color preset, or click Choose color for a visual spectrum, hue slider, RGB/HSV controls, and hex entry. New strokes keep their own color and width when saved or exported. The timeline displays held frames as wider blocks; Hold (ticks) remains the precise duration control.

The Tools panel now has vector icons and direct color swatches. Edit background draws persistent artwork that appears on every frame; turn it off to edit the selected frame. The background is saved in .inklapse files and included in video export. The timeline separates the background from foreground exposures; a frame's Hold (ticks) sets when the following foreground drawing starts.

The drawing workspace now uses a compact icon rail and a separate scrollable Brushes panel with stroke previews. Fine liner, Hard round, Marker, and Broad stroke presets set real stroke size and opacity; manual controls can refine either value. Color swatches and custom hex remain available. The selected preset highlight clears when size or opacity is customized. Opacity is saved per stroke and used in video export.

Timeline: each foreground drawing occupies its own row. Rows are staggered according to their start time, and each block's width represents its hold. Drag the light right-edge handle to change the hold; release creates one undoable edit. Hover a block to see start and duration in seconds. Click a row to edit that frame, or click the background row to edit artwork visible throughout. The numeric Hold control remains available for precise values.
