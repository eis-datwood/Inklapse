[← Back to the Inklapse README](../README.md)

# Make your first character

A character is a set of **parts** (head, body, arms, ...) that hang from each other like a skeleton. You draw each part as a shape, link the parts, set each joint, and then animate. The steps below build a small one; the screenshots are from the real app, with the buttons to press highlighted.

**[Watch it as a video](tutorial/make-a-character.mp4)** (about 80 seconds, one step every four seconds), or follow the pictures:

<div align="center">
  <img src="tutorial/character-wave.gif" alt="A small blue character waves its arm, which swings from the shoulder" width="360">
</div>

**1. Pick the Pen and turn on Fill.** Press **P** (or click the Pen in the toolbox), then tick **Fill** in the options bar. The outline uses the foreground color.

![Choose the Pen tool](tutorial/step-02.png)

**2. Draw the parts.** Click and drag at each point to pull out a curve handle, and click the first point again to close the shape. Press **Enter** to finish an open line, **Backspace** to take back a point. Reshape a shape later with the **Direct Selection** tool (**A**).

![Draw the body](tutorial/step-04.png)

**3. Name every part.** With the part selected, type its name in the box under the **Items** list on the right and press Enter ("Body", "Head", "Arm"). Clips find parts by name, so keep names short, and use the same names on characters that should share clips.

![Name the part](tutorial/step-05.png)

**4. Link the parts.** With the Move tool (**V**), pick the part's **Parent** in the options bar: the head hangs from the body, an arm from the body. When a parent moves or turns, its children follow.

![Set the parent](tutorial/step-06.png)

**5. Set the joints.** Select a part, click **⌖ Set pivot**, then click where it bends: the shoulder for an arm, the neck for a head. Do this before animating. A ring and cross show the joint, and a dashed line shows the link to the parent.

![Set the pivot](tutorial/step-07.png)

**6. Shade with Clip to parent.** Draw a shape for shading or a marking, make the part it sits on its **Parent**, tick **Clip to parent** and untick **Outline**. The shape now shows only inside its parent. Open lines (eyebrows, whiskers) can **taper**: set **Taper start %** and **end %**.

![Clip the shading to the head](tutorial/step-11.png)

**7. Make room to animate.** A frame needs to be long enough to hold the motion. Set **Hold (ticks)** under the canvas to 24, or drag the end of the frame's block on the timeline.

![Set the hold](tutorial/step-13.png)

**8. Animate with Auto-key.** Click the **ruler** at the top of the timeline to put the playhead on a tick, select a part and turn on **● Auto-key**. Turn or move the part (drag the round handle to rotate it). The first change keys the starting pose and your new one, and gold diamonds on the ruler mark the keys. Move the playhead to a later tick and turn the part back to make a wave. The curve box beside Auto-key picks the easing.

![Turn the arm](tutorial/step-15.png)

**9. Scrub or play.** Click along the ruler to scrub, or press **Play**. Every part follows its parent and the arm swings from the shoulder.

**10. Save the character.** Select all the parts (the Marquee tool, **M**, dragged around them), choose **View → Characters…**, type a name and click **Save selection as character**. Parent links, pivots and the animation (as a clip) come with it, and it is kept for every animation you make.

![Save the character](tutorial/step-19.png)

**11. Reuse it.** In any project, open **View → Characters…**, pick the character and click **Place in scene**. Put the playhead where a motion should start, select the placed character, pick a clip and click **Apply clip to selection**, with a **Speed**, a **Repeat** count and **Play backwards** if you want. To make another clip, animate the parts with Auto-key, select them and click **Save selection's animation as clip**; to keep a pose (surprised, angry), put the parts in it and click **Save selection's pose at the playhead**. **Import characters…** adds the cats in [`samples/cat-characters.json`](../samples/cat-characters.json), which are built the same way as [`samples/cat-family.inklapse`](../samples/cat-family.inklapse).

**Swap drawings.** For mouths, blinks and other changes of drawing, draw each version as its own shape, give them the same swap-set name in the options bar (**Add to set**), and at any tick select one and click **Show this one here**. The others hide with a hard cut.

**Another view or outfit.** Select the character's parts and choose **Duplicate rig** to copy them beside the original (names and links are kept, so every saved clip also fits the copy). **Duplicate as swap view** copies them exactly on top of the original, hidden. Redraw the copy with the Direct Selection tool as a 3/4 turn or a side view, then at the tick where the camera should change select the copy's parts and click **Show these here** to cut to that view.
