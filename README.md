# Inklapse

A cross-platform 2D animation desktop app, starting with a minimal Avalonia workspace.

Requires the .NET 10 SDK.

Run:
    dotnet run --project src/Inklapse.Desktop

Build:
    dotnet build Inklapse.sln

The current shell contains a blank stage. Drawing, timeline, playback, and persistence are planned.

Pull requests run Release builds on Windows, macOS, and Linux. These checks verify compilation; interactive drawing and platform behavior still need manual testing.

If Windows cannot find an installed SDK, check your user installation:
    & "$env:USERPROFILE\.dotnet\dotnet.exe" --list-sdks

Use that executable in place of dotnet, or add its directory to your PATH.

Use feature/feature-name for working branches and open a pull request targeting main.
