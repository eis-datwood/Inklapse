[← Back to the Inklapse README](../README.md)

# Make your first character

A character is a set of **parts** (head, body, arms, ...) that hang from each other like a skeleton. You draw each part as a shape, link the parts, set each joint, and then animate. The steps below build a small one; the screenshots are from the real app, with the buttons to press highlighted.

**[Watch it as a video](tutorial/make-a-character.mp4)** (about 75 seconds, one step every four seconds), or follow the pictures:

<div align="center">
  <img src="tutorial/character-wave.gif" alt="A small blue character waves its arm, which swings from the shoulder" width="360">
</div>

## How the window is laid out

The **Draw | Rig | Animate** buttons at the top switch the controls to the job you are doing, so you only see what you need:

| Workspace | Use it to | What it shows |
| --- | --- | --- |
| **Draw** | draw shapes and set how they look | size, fill, outline, line width, taper and clip |
| **Rig** | build the skeleton | adds parent, pivot and swap-drawing controls, and brings the **Parts** panel forward |
| **Animate** | move things over time | adds Auto-key, easing, keys and the playhead readout |

The panels on the right are **Layers**, **Parts** (a tree of the character), **Characters** (your saved library) and **History**, with **Properties** below them for whatever is selected. The bar under the menu only holds the options of the current tool.

![The three workspaces](tutorial/step-01.png)

## Draw

**1. Pick the Pen and turn on Fill.** Press **P** (or click the Pen in the toolbox), then tick **Fill** in the options bar. The outline uses the foreground color.

![Choose the Pen tool](tutorial/step-02.png)

**2. Draw the parts.** Click and drag at each point to pull out a curve handle, and click the first point again to close the shape. Press **Enter** to finish an open line, **Backspace** to take back a point. Reshape a shape later with the **Direct Selection** tool (**A**).

![Draw the body](tutorial/step-04.png)

**3. Name every part.** With the part selected, type its name in the box under the **Items** list on the right and press Enter ("Body", "Head", "Arm"), or double-click it in the Parts panel. Clips find parts by name, so keep names short, and use the same names on characters that should share clips. Pick each part's color with the **Fill** swatch in Properties.

![Name the part](tutorial/step-05.png)

![The finished parts](tutorial/step-06.png)

## Rig

**4. Switch to Rig and link the parts.** Click **Rig**. In the **Parts** panel drag a part onto the one it hangs from: the head and arm onto the body, the eyes onto the head. When a parent moves or turns, its children follow. Drag a part below the list to free it, and use the eye to hide a part.

![Link the parts](tutorial/step-08.png)

**5. Set the joints.** Select a part, click **⌖ Set pivot** in Properties, then click where it bends: the shoulder for an arm, the neck for a head. Do this before animating. A ring and cross show the joint, and a dashed line shows the link to the parent.

![Set the pivot](tutorial/step-09.png)

**6. Shade with Clip to parent.** Draw a shape for shading or a marking, drag it onto the part it sits on in the Parts panel, tick **Clip to parent** and untick **Outline**. The shape now shows only inside its parent. Open lines (eyebrows, whiskers) can **taper**: set **Taper start %** and **end %**.

![Clip the shading to the head](tutorial/step-12.png)

## Animate

**7. Make room to animate.** Click **Animate**. A frame needs to be long enough to hold the motion, so set **Hold (ticks)** under the canvas to 24, or drag the end of the frame's block on the timeline.

![Set the hold](tutorial/step-13.png)

**8. Key it with Auto-key.** Select a part, click the **ruler** at the top of the timeline to put the playhead on a tick, and turn on **● Auto-key**. Turn or move the part (drag the round handle to rotate it). The first change keys the starting pose and your new one. Gold diamonds mark the keys on the ruler and on the part's own row under it; click a diamond to jump to that key. Move the playhead to a later tick and turn the part back to make a wave. The curve box beside Auto-key picks the easing.

![Turn the arm](tutorial/step-15.png)

**9. Scrub or play.** Click along the ruler to scrub, or press **Play**. Every part follows its parent and the arm swings from the shoulder.

## Keep it for later

**10. Save the character.** Select all the parts (the Marquee tool, **M**, dragged around them), open the **Characters** panel, type a name and click **Save selection as character**. Parent links, pivots and the animation (as a clip) come with it, and it is kept for every animation you make.

![Save the character](tutorial/step-18.png)

**11. Reuse it.** In any project, open the **Characters** panel, pick the character and click **Place in scene**. Put the playhead where a motion should start, select the placed character, pick a clip and click **Apply clip to selection**, with a **Speed**, a **Repeat** count and **Play backwards** if you want. To make another clip, animate the parts with Auto-key, select them and click **Save selection's animation as clip**; to keep a pose (surprised, angry), put the parts in it and click **Save selection's pose at the playhead**. **Import characters…** adds the cats in [`samples/cat-characters.json`](../samples/cat-characters.json), which are built the same way as [`samples/cat-family.inklapse`](../samples/cat-family.inklapse).

![The character in your library](tutorial/step-19.png)

## More

**Swap drawings.** For mouths, blinks and other changes of drawing, draw each version as its own shape, give them the same swap-set name in Properties (**Add to set**), and at any tick select one and click **Show this one here**. The others hide with a hard cut.

**Another view or outfit.** Select the character's parts and choose **Duplicate rig** (in the Parts panel) to copy them beside the original (names and links are kept, so every saved clip also fits the copy). **Duplicate as swap view** copies them exactly on top of the original, hidden. Redraw the copy with the Direct Selection tool as a 3/4 turn or a side view, then at the tick where the camera should change select the copy's parts and click **Show these here** to cut to that view.
