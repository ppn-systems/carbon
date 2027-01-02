# The reveal of a draw

When a draw is made, a window in the middle pictures it: what is opened shakes and bursts into its own cells. Then the things come one at a time on the stage, the most common first: a reel runs through pictures, slows, hangs between two and stops, the thing takes its light by rarity, name and count, and flies down into its cell while the next reel begins. A cell shows nothing of a thing before it has stood on the stage. The last, the rarest, takes longer on a darkened stage, with its colour showing just before it stops, and stays. The times are in `RevealTimeline`; with reduced motion nothing rolls or flies and the things fade in one after another.

While it runs, the hotbar and the bag page draw a won thing only once it has landed in its cell (`RevealVeil`); a use or a drop still works on what is really held, and closing or showing all shows everything at once.

A press, the jump key or the button ends the show at once: every thing is in its cell and the best stands on the stage; the next press closes. The press that opened the draw does not count. The next draw is offered only at the end. It only pictures what the server has already done, so closing it changes nothing ([ADR-230](../adr/ADR-230-a-bag-to-open.md) D6, D7). The look follows [look.md](look.md).

A draw that comes while another is on screen waits for it. Four wait at most; with a fifth the oldest waiting picture is given up, and its things are the hero's all the same.

## Use it for another draw

The reveal lives in `app/Carbon.App.Hud/Reveal/` and knows no feature. Hand it the values:

```csharp
reveal.Open(
    source,   // the item whose picture stands in the middle before it bursts
    title,    // its name, already in the player's language
    prizes,   // what was won: item and count, in any order
    passing,  // items whose pictures roll past; may be empty, never a chance
    repeat);  // an IRevealRepeat for the button of the next draw, or nothing
```

The rest is its own: the order, the light by rarity, the sounds, the presses and keys, the fading and what waits behind it. A feature whose gains would also be announced elsewhere quiets them first, as `BagOpeningWatch` and `InventoryGainTracker` do for bags.

## Pictures

Real openings through the server, a common bag and one of the best, in Vietnamese and English:

![A common bag, Vietnamese](../screenshots/476-a-reveal-for-every-draw/common-bag-vi.png)

![A common bag, English](../screenshots/476-a-reveal-for-every-draw/common-bag-en.png)

![A better bag, Vietnamese](../screenshots/476-a-reveal-for-every-draw/rarest-bag-vi.png)

![A better bag, English](../screenshots/476-a-reveal-for-every-draw/rarest-bag-en.png)

Five things up to a legendary one (a made-up draw, filmed by `CARBON_CAPTURE_REVEAL`):

![Five things](../screenshots/476-a-reveal-for-every-draw/five-things-vi.png)

At the smallest window and at a wide one:

![The smallest and a wide window](../screenshots/476-a-reveal-for-every-draw/smallest-and-wide.png)
