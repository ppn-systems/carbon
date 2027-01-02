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
8. **A real danger sounds different.** A creature that lies hidden has its own quiet sound (`dread_hidden`), repeated from where it is; a false sign is heard once. The client takes every monster near the hero that the server says is hidden: one lying in wait, and the one that follows until it is struck.

## What each region does

| Region | Its own sign |
| :--- | :--- |
| Glowcap Forest | The glows along a way go out one after another. |
| Sunless Shore | A ring spreads on still water. |
| Crystal Forest | One's own figure, small and faint in a wide crystal, moves a moment late; now and then it turns to the hero last. |
| Sea of Fire | A groan under the crust. |

## How often

Signs in ten minutes, as `Signs_stay_rare` measures them over a hundred seeded hours in each region, with the hero
walking six seconds and standing two. There is never more than one at a time, none in a fight, and never the same one
twice in a row. The test holds all signs to 1.8 to 2.3 at low dread and 9.5 to 11.5 at high, and one kind to at most
0.5 and 2.1; the table gives what it measures today.

| Sign | Low dread (0.1) | High dread (1.0) |
| :--- | ---: | ---: |
| All signs | 2.0 to 2.1 | 10.4 to 10.5 |
| The region's own (glowcaps, ring, reflection, groan) | 0.4 | 1.9 |
| Shape | 0.3 | 1.5 |
| Eyes | 0.3 | 1.4 to 1.5 |
| Lantern sinks | 0.15 | 0.8 |
| Stone, drag, breath, knock, whisper, each | 0.15 | 0.7 to 0.8 |
| Steps | 0.07 | 0.3 to 0.4 |
| Hush | 0.1 | 0.7 |

Where the ground has no room for a sign (no water, no crystal, no rock to stand behind), it does not come and another
may.

## Pictures

Eyes open at the edge of the light:

![Eyes open at the edge of the light](../screenshots/477-the-dark-that-listens/sign-eyes.png)

A shape steps out from behind the rock, stands facing the hero, and goes back. It has long arms and no eyes:

![A shape stands beside the rock and steps behind it](../screenshots/477-the-dark-that-listens/sign-shape.png)

The carried light sinks and comes back:

![The carried light sinks and comes back](../screenshots/477-the-dark-that-listens/sign-lantern-sinks.png)

A glowcap goes dark and comes back:

![A glowcap goes dark and comes back](../screenshots/477-the-dark-that-listens/sign-glowcaps-dark.png)

A ring spreads on still water, and the shore cuts it off:

![A ring spreads on still water](../screenshots/477-the-dark-that-listens/sign-ripple.png)

The figure in a crystal turns late:

![One's own figure in a crystal still walks after the hero has stopped, and turns last](../screenshots/477-the-dark-that-listens/sign-late-reflection.png)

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
