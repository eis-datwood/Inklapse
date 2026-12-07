# Inklapse

A cross-platform 2D animation desktop app, starting with a minimal Avalonia workspace.

Requires the .NET 10 SDK.

Run:
    dotnet run --project src/Inklapse.Desktop

Build:
    dotnet build Inklapse.sln

The editor defaults to dark mode and provides a white 1280 x 720 drawing page. Drag with the left mouse button to draw pencil strokes. Undo, Redo, and Clear operate on the current session; Clear can be undone. Resizing fits the page without changing artwork coordinates. Drawings are not saved yet. Timeline, playback, and persistence are planned.

Pull requests run Release builds on Windows, macOS, and Linux. These checks verify compilation; interactive drawing and platform behavior still need manual testing.

If Windows cannot find an installed SDK, check your user installation:
    & "$env:USERPROFILE\.dotnet\dotnet.exe" --list-sdks

Use that executable in place of dotnet, or add its directory to your PATH.

Use feature/feature-name for working branches and open a pull request targeting main.


History: select an entry in the History panel to restore that state. Undo uses Ctrl+Z (Cmd+Z on macOS); redo uses Ctrl+Y or Ctrl+Shift+Z (Cmd equivalents on macOS). Drawing after undo replaces the redo history. History is session-only.

Animation: use + Frame for a blank frame, Duplicate to copy the selected drawing, and Delete frame to remove it (at least one remains). Select a timeline frame to edit it. Play loops at 1-60 FPS; selecting a frame stops playback. Onion skin shows the previous frame in red and next in blue without wrapping at the ends, and is hidden during playback. Frame edits share undo history. Each frame lasts one tick; saving and video export are not available yet.
