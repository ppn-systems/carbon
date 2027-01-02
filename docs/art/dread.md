# The dread of the underworld

The underworld is frightening through waiting, silence and the edge of the light, never through a picture that jumps into the face. It is for the eye and ear alone: no sign changes the world, a roll, a creature or a packet, and none reads a world seed.

The rules are code: `Dread` (how strong, 0..1) and `DreadSigns` (which sign, when, where) in `app/Carbon.App.Abstractions/World/Exploration`. Sound is `DreadVoice` ([audio.md](../technical/audio.md#the-underworld)); the drawings are in `app/Carbon.App.Rendering/Atmospherics/Dread`.

## Adding a sign

1. **Calm, sign, silence, mostly nothing.** The gap runs from `DreadSigns.ShortestGap` to `DreadSigns.LongestGap` by the dread, uneven, so that no beat can be learned. Now and then eyes or a shape answer after the silence; that is part of the same scare. No sign twice in a row, none in a fight.
2. **It never looks like a target.** No name, bar or map mark; not where the hero aims; never over a creature, a prop or a warning (`DreadGround`).
3. **Out of reach.** What is seen stays outside the light and goes when one comes nearer or brings light.
4. **The land stays dark.** A sign adds no general light and takes none one needs to walk.
5. **No blood, no body, no sudden loudness.** No sign is as loud as a blow (`ONE_SHOT_TARGETS` in `tools/audio/master_audio.py`).
6. **The settings win.** With `ReduceFlashes` no light sinks or goes out; with `ReduceMotion` nothing passes or stirs. The sign is then only heard, so give it a sound.
7. **Several takes.** A sound has at least two files, so that none is recognised.
8. **A real danger sounds different.** A creature that lies hidden has its own quiet sound (`dread_hidden`), repeated from where it is; a false sign is heard once.

The client does not yet know that a creature lies hidden (`DreadView.Creature` stays empty), so `dread_hidden` is not heard in play.

## What each region does

| Region | Its own sign |
| :--- | :--- |
| Glowcap Forest | The glows along a way go out one after another. |
| Sunless Shore | A ring spreads on still water. |
| Crystal Forest | One's own figure, small and faint in a crystal, moves a moment late; now and then it turns to the hero last. |
| Sea of Fire | A groan under the crust. |

## Pictures

Eyes open at the edge of the light:

![Eyes open at the edge of the light](../screenshots/477-the-dark-that-listens/sign-eyes.png)

A shape passes behind the edge of the light:

![A shape passes behind the edge of the light](../screenshots/477-the-dark-that-listens/sign-shape.png)

The carried light sinks and comes back:

![The carried light sinks and comes back](../screenshots/477-the-dark-that-listens/sign-lantern-sinks.png)

A glowcap goes dark and comes back:

![A glowcap goes dark and comes back](../screenshots/477-the-dark-that-listens/sign-glowcaps-dark.png)

A ring spreads on still water:

![A ring spreads on still water](../screenshots/477-the-dark-that-listens/sign-ripple.png)

The figure in a crystal turns late:

![The figure in a crystal turns late](../screenshots/477-the-dark-that-listens/sign-late-reflection.png)

Marks and bones in the Crystal Forest:

![Marks and bones in the Crystal Forest](../screenshots/477-the-dark-that-listens/floor-marks-crystal-forest.png)

Marks in the Sea of Fire:

![Marks in the Sea of Fire](../screenshots/477-the-dark-that-listens/floor-marks-sea-of-fire.png)

Each region with a sign running, without a torch and with one:

| Without | With a torch |
| :--- | :--- |
| ![Glowcap Forest](../screenshots/477-the-dark-that-listens/still-glowcap-forest.png) | ![Glowcap Forest with a torch](../screenshots/477-the-dark-that-listens/still-glowcap-forest-torch.png) |
| ![Sunless Shore](../screenshots/477-the-dark-that-listens/still-sunless-shore.png) | ![Sunless Shore with a torch](../screenshots/477-the-dark-that-listens/still-sunless-shore-torch.png) |
| ![Crystal Forest](../screenshots/477-the-dark-that-listens/still-crystal-forest.png) | ![Crystal Forest with a torch](../screenshots/477-the-dark-that-listens/still-crystal-forest-torch.png) |
| ![Sea of Fire](../screenshots/477-the-dark-that-listens/still-sea-of-fire.png) | ![Sea of Fire with a torch](../screenshots/477-the-dark-that-listens/still-sea-of-fire-torch.png) |
