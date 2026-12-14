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

## See it in action

Each animation below is an editable `.inklapse` project in the [`samples`](samples) folder next to its GIF: open one in Inklapse, change anything, export your own.

**New: rigged characters and keyframe animation**

<div align="center">
  <img src="samples/cat-family.gif" alt="Three cartoon cats, Juniper, Biscuit and Mochi, walk, hop and wave in a backyard" width="560">
</div>

**Cat family**: three rigged cats (Mochi, Biscuit and Juniper) built from filled Bezier shapes with parent links and joints. Shading, cheek blush and tail rings are shapes clipped to their parent; brows, whiskers and smiles are tapered strokes; eyelids and mouths are swap drawings. Saved clips (Idle, Walk, Wave, Hop, Talk) and poses (Neutral, Surprised, Giggle) are laid onto the cats at different ticks. Open [`cat-family.inklapse`](samples/cat-family.inklapse) to see the keys on the timeline. To use the cats in your own animation, choose **View > Characters…**, **Import characters…**, pick [`cat-characters.json`](samples/cat-characters.json), then **Place in scene** and **Apply clip to selection**. Draw your own parts with the **Pen** tool (P) and reshape them with the **Direct Selection** tool (A).

**New: layers, masks and blend modes**

| | |
| --- | --- |
| ![Spotlight](samples/spotlight-layers.gif) **Spotlight** (layers): a masked darkness layer with a soft hole that follows the light, and a Screen-blended glow over a shared stage. | ![Day to night](samples/day-to-night-masks.gif) **Day to night** (masks): a circle mask opens onto the night layer, under a Multiply vignette and an Overlay colour grade. |

<div align="center">
  <img src="samples/cosmic-mandala.gif" alt="A rainbow mandala of seven nested polygons builds up, spins, and glows against a starfield" width="640">
</div>

**Cosmic mandala**: seven nested polygons that build ring by ring and counter-rotate, each ring flood-filled by the Paint Bucket in a drifting spectrum colour, with soft airbrush glow, orbiting Custom Shape sparkles, a brush-engine starfield, a radial gradient sky and a title card.

| | |
| --- | --- |
| ![Bouncing ball](samples/bouncing-ball.gif) **Bouncing ball**: squash and stretch, held frames, soft shadows, Paint Bucket fills. | ![Sunrise](samples/sunrise.gif) **Sunrise**: gradient sky, Custom Shape sun, filled hills, twinkling stars, birds and text. |
| ![Brushes and eraser](samples/brushes-and-eraser.gif) **Brushes and eraser**: chalk, scatter, airbrush and splatter tips, then a hard and a feathered eraser sweep. | ![Shapes and gradients](samples/shapes-and-gradients.gif) **Shapes and gradients**: linear, radial, angle and reflected gradients beside a morphing Polygon. |

## What you can do

- Draw with a Photoshop-style **Brush**: tip shapes, shape dynamics, scattering, color dynamics, transfer, texture, noise, dual brush, build-up and smoothing, with presets and a live preview. The Brush panel (**F5**) is dockable: float it or dock it beside the canvas. Also a hard **Pencil**, **Color Replacement** and **Mixer Brush**.
- Erase with the **Eraser**, **Background Eraser** (removes one color) and **Magic Eraser** (removes an object or one continuous stroke). The Eraser leaves your strokes intact and hides what it passes over with a mask, so its edge is clean (hardness feathers it); undo brings the stroke back. Right-click the canvas with an eraser to change its size and hardness.
- Add shapes (rectangle, rounded rectangle, ellipse, line, **Polygon** with corner radius and star mode, **Custom Shape** with a picker of 14 shapes), editable text, images, and **gradients** (linear, radial, angle, reflected, with presets). Gradients and images stack like layers: they cover the strokes you had drawn when you added them, and anything you draw afterwards goes on top. Change that per object under **Stacking** in its properties. The **Paint Bucket** flood-fills the enclosed area under your click, beneath your line art (with adjustable gap closing); Alt+click recolours a stroke or object instead, and the Magic Eraser removes a fill.
- Shape tools have Photoshop-style options: a fill color, stroke width and a solid, dashed or dotted line (dots and dashes are spaced to land on every corner). A filled shape is grouped with its outline.
- Drag a corner of a selected group or several items to scale it, or the round handle to rotate it. Copy, Cut and Paste work on selected items and bring back the real strokes, text and objects, even in another animation. Drop image files onto the canvas to add them. **File > Open Recent** lists your last projects. The selected object's size, rotation, font and stacking are in the bar under the menu.
- Type tools (**T**, right-click for the rest): Horizontal and Vertical Type make editable text, and the Horizontal and Vertical Type Mask tools turn what you type into a text-shaped selection that the Marquee tools can move and that **Ctrl+X**, **Ctrl+C**, **Delete** and **Alt+Backspace** (Fill selection) work on.
- Marquees (rectangular and elliptical): dragging a box selects every stroke and object completely inside it (a group only when all its members are inside) and keeps the Marquee tool, so you can drag, group or delete them straight away. When nothing is fully inside, the box stays a region like Photoshop's: drag inside it to move it, **Ctrl+C** copies what the active layer shows there, **Ctrl+X** or **Delete** clears it exactly along the edge, **Ctrl+V** pastes the copy as an image object, and **Ctrl+A** selects the page. Images, text and fills that cross a cut edge are left as they are. Pick colors with the Eyedropper, pan with the Hand tool, zoom with the Zoom tool.
- Draw **shapes** with the **Pen** (**P**): click for a corner, click and drag for a curve, close a path to fill it. Reshape them with the **Direct Selection** tool (**A**): drag nodes and handles, click an outline to add a node, Alt+click a node to smooth or corner it. A shape has a fill, an outline, an optional **taper** on open lines, and can be **clipped to its parent** shape for shading and markings.
- **Rig** and **animate** drawings: make strokes into an **object**, give parts a **parent** and a **pivot** (joint), and keyframe them on the timeline with **Auto-key**, easing curves and a draggable **playhead**. Save a rig as a **character**, with named **clips** and **poses**, in **View → Characters…** and reuse it in any animation. See [Make your first character](#make-your-first-character).
- Arrange frame exposures in a stacked timeline. Drag blocks to move them, drag their edges to change duration, and use onion skin while drawing.
- Work in **layers** (Layers panel, next to History): add, duplicate, drag to reorder, rename (double-click), hide, lock, fade and **blend** them (Multiply, Screen, Overlay and more). Give a layer a **mask** to hide parts of it without erasing: tick *Paint on mask*, then the Pencil reveals and the Eraser hides, or use *Hide all* / *Show all*. A layer has its own drawing on every frame; a **shared** layer (marked ∞, like the old background) shows one drawing on every frame. Old projects open with their background as a shared layer.
- The **Items** list under the layers shows every stroke, text, image and gradient of the selected layer. Select items there (Ctrl/Shift for several) or click strokes with the Select tool, then **Group** them so they select and move together, rename, or delete them. Drag with the Select tool to move a selection. Moving and resizing show **alignment guides** that snap to nearby items (hold Alt to turn snapping off).
- Put artwork on a persistent background, manage foreground and background colors with saved swatches, and undo or redo up to 100 edits.
- Save editable `.inklapse` projects and export MP4/H.264, WebM/VP9 video or a looping **animated GIF** (480 to 1280 px wide, with a palette built for your animation). The Windows MSI includes FFmpeg, so no separate encoder install is needed.
- Open **Edit → Settings** (**Ctrl+,**) for preferences, saved per user in `%AppData%\Inklapse\settings.json`: show the background in timeline frame previews, and **Shortcuts**, where every command (tools, file, edit, animation, view) can be given a different key, cleared, or reset. Escape is the only fixed key.
- Dock or float the toolbox, canvas, history, timeline and brush panels. Use **F11** for full screen and **F12** for a focused, distraction-free drawing view.

## Make your first character

A character is a set of **parts** (head, body, arms, ...) that hang from each other like a skeleton. You draw each part as a shape, link the parts, set each joint, and then animate. The steps below build a small one; the screenshots are from the real app, with the buttons to press highlighted.

**[Watch it as a video](docs/tutorial/make-a-character.mp4)** (about 80 seconds, one step every four seconds), or follow the pictures:

<div align="center">
  <img src="docs/tutorial/character-wave.gif" alt="A small blue character waves its arm, which swings from the shoulder" width="360">
</div>

**1. Pick the Pen and turn on Fill.** Press **P** (or click the Pen in the toolbox), then tick **Fill** in the options bar. The outline uses the foreground color.

![Choose the Pen tool](docs/tutorial/step-02.png)

**2. Draw the parts.** Click and drag at each point to pull out a curve handle, and click the first point again to close the shape. Press **Enter** to finish an open line, **Backspace** to take back a point. Reshape a shape later with the **Direct Selection** tool (**A**).

![Draw the body](docs/tutorial/step-04.png)

**3. Name every part.** With the part selected, type its name in the box under the **Items** list on the right and press Enter ("Body", "Head", "Arm"). Clips find parts by name, so keep names short, and use the same names on characters that should share clips.

![Name the part](docs/tutorial/step-05.png)

**4. Link the parts.** With the Move tool (**V**), pick the part's **Parent** in the options bar: the head hangs from the body, an arm from the body. When a parent moves or turns, its children follow.

![Set the parent](docs/tutorial/step-06.png)

**5. Set the joints.** Select a part, click **⌖ Set pivot**, then click where it bends: the shoulder for an arm, the neck for a head. Do this before animating. A ring and cross show the joint, and a dashed line shows the link to the parent.

![Set the pivot](docs/tutorial/step-07.png)

**6. Shade with Clip to parent.** Draw a shape for shading or a marking, make the part it sits on its **Parent**, tick **Clip to parent** and untick **Outline**. The shape now shows only inside its parent. Open lines (eyebrows, whiskers) can **taper**: set **Taper start %** and **end %**.

![Clip the shading to the head](docs/tutorial/step-11.png)

**7. Make room to animate.** A frame needs to be long enough to hold the motion. Set **Hold (ticks)** under the canvas to 24, or drag the end of the frame's block on the timeline.

![Set the hold](docs/tutorial/step-13.png)

**8. Animate with Auto-key.** Click the **ruler** at the top of the timeline to put the playhead on a tick, select a part and turn on **● Auto-key**. Turn or move the part (drag the round handle to rotate it). The first change keys the starting pose and your new one, and gold diamonds on the ruler mark the keys. Move the playhead to a later tick and turn the part back to make a wave. The curve box beside Auto-key picks the easing.

![Turn the arm](docs/tutorial/step-15.png)

**9. Scrub or play.** Click along the ruler to scrub, or press **Play**. Every part follows its parent and the arm swings from the shoulder.

**10. Save the character.** Select all the parts (the Marquee tool, **M**, dragged around them), choose **View → Characters…**, type a name and click **Save selection as character**. Parent links, pivots and the animation (as a clip) come with it, and it is kept for every animation you make.

![Save the character](docs/tutorial/step-19.png)

**11. Reuse it.** In any project, open **View → Characters…**, pick the character and click **Place in scene**. Put the playhead where a motion should start, select the placed character, pick a clip and click **Apply clip to selection**, with a **Speed**, a **Repeat** count and **Play backwards** if you want. To make another clip, animate the parts with Auto-key, select them and click **Save selection's animation as clip**; to keep a pose (surprised, angry), put the parts in it and click **Save selection's pose at the playhead**. **Import characters…** adds the cats in [`samples/cat-characters.json`](samples/cat-characters.json), which are built the same way as [`samples/cat-family.inklapse`](samples/cat-family.inklapse).

**Swap drawings.** For mouths, blinks and other changes of drawing, draw each version as its own shape, give them the same swap-set name in the options bar (**Add to set**), and at any tick select one and click **Show this one here**. The others hide with a hard cut.

**Another view or outfit.** Select the character's parts and choose **Duplicate rig** to copy them beside the original (names and links are kept, so every saved clip also fits the copy). **Duplicate as swap view** copies them exactly on top of the original, hidden. Redraw the copy with the Direct Selection tool as a 3/4 turn or a side view, then at the tick where the camera should change select the copy's parts and click **Show these here** to cut to that view.

## Install and update

Download the MSI from [GitHub Releases](https://github.com/eis-datwood/Inklapse/releases). Run it and launch Inklapse from the Start menu. Windows may ask you to choose Inklapse as the default app for `.inklapse` files. The installer is currently unsigned, so Windows may show a publisher warning.

Inklapse checks GitHub for a newer release a few seconds after it starts, and **Help → Check for updates** checks on demand. When a newer release exists you can view it or choose **Download and install**: the app asks about unsaved changes, downloads the MSI, verifies its SHA-256 checksum against the one GitHub publishes, then closes and runs the installer, which replaces the old version.

## Quick start

1. Choose a tool from the left toolbox, or press its key: **V** Move, **M** Marquee, **B** Brush, **E** Eraser, **G** Gradient, **T** Text, **U** Shapes, **I** Eyedropper, **H** Hand, **Z** Zoom. Right-click a tool, or click the active one, to open its hidden tools. The bar under the menu shows the active tool's settings. Click the overlapping color squares to manage foreground and background colors; **X** swaps them and **D** resets them. **F5** opens the full Brush panel.
2. Draw on the canvas. Add or duplicate frames in the timeline, then drag exposure blocks or their edges to set when artwork appears. Click the background row to edit artwork visible on every frame.
3. Play the animation, save it as an `.inklapse` project, or choose **File → Export animation** (MP4, WebM or GIF). New projects start at 3 FPS; you can change FPS in the editor.

Use **Ctrl+Z** to undo and **Ctrl+Y** or **Ctrl+Shift+Z** to redo (use **Cmd** on macOS). **F7** inserts a new frame, **F11** toggles full screen, **F12** toggles focused editing, and **Escape** leaves focused editing. **Ctrl+mouse wheel** zooms the canvas or timeline under the pointer. **Alt+Enter** or a right-click on a selected object opens its properties.

If a floating panel goes missing or the layout becomes awkward, choose **View → Reset panel layout** to restore the default arrangement.

## Build from source

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), then run:

```powershell
dotnet restore Inklapse.sln
dotnet run --project src/Inklapse.Desktop/Inklapse.Desktop.csproj
dotnet test Inklapse.sln
```

On some Windows machines, the SDK is installed at `$env:USERPROFILE\.dotnet\dotnet.exe`; use that executable if `dotnet` cannot find the SDK. Development builds can use FFmpeg on `PATH` for video export. Packaged builds use their bundled `tools/ffmpeg.exe`. If the app closes unexpectedly, unhandled errors are written to `%AppData%\Inklapse\crash.log`.

## Project layout

| Project | What it holds |
| --- | --- |
| `src/Inklapse.Core` | UI-free logic: project model and validation, timeline math, undo history, brush engine, shape geometry, flood fill, tool catalog, settings, update checks. |
| `src/Inklapse.Desktop` | The Avalonia app: `Shell` (window, dock, menus, styles), `Panels`, `Views` (canvas and timeline), `Dialogs`, `Rendering`, `Export`, `Settings`, `Updates`. |
| `src/Inklapse.Core.Tests` | xUnit tests for `Inklapse.Core`. |
| `installer` and `scripts` | The WiX MSI project and the PowerShell packaging scripts. |

## Contributing

Create a `feature/feature-name` branch and open a pull request against `main`. Keep new logic that does not need the UI in `Inklapse.Core` with tests.

## Creating a release

Releases are made by hand from a tagged commit on `main`, and only when requested. The app version comes from `VersionPrefix` and `VersionSuffix` in [`Inklapse.Desktop.csproj`](src/Inklapse.Desktop/Inklapse.Desktop.csproj); the MSI version is derived from it (`preview.N` becomes the MSI build number, so each preview must increase `N`).

1. On a branch, bump `VersionSuffix` (for example `preview.11`), run `dotnet test Inklapse.sln`, and merge to `main`.
2. Tag the merge commit and push the tag: `git tag v0.1.0-preview.11` then `git push origin v0.1.0-preview.11`.
3. Run the **Windows build** workflow from the Actions tab (it is manual to conserve Actions minutes). It builds, tests, fetches the pinned FFmpeg, packages the self-contained app and produces `Inklapse-<version>-win-x64.msi` as a one-day artifact. Download it.
4. Compute its checksum: `Get-FileHash Inklapse-0.1.0-preview.11-win-x64.msi -Algorithm SHA256`.
5. Create the release, attaching the MSI (and, if FFmpeg changed, the source-materials files):

   ```powershell
   gh release create v0.1.0-preview.11 "Inklapse-0.1.0-preview.11-win-x64.msi" --prerelease `
     --title "Inklapse 0.1.0 Preview 11" --notes-file notes.md
   ```

   Mention the MSI SHA-256 in the notes, and keep the FFmpeg license/source paragraph from the previous release. Drop `--prerelease` for a final release.

The in-app updater only offers releases that have an asset named `Inklapse-<version>-win-x64.msi` and are not drafts, so keep that file name exactly. FFmpeg license, source, and provenance information are included with the installer. The project design notes are local and are intentionally outside source control.
