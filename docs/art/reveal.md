# The reveal of a draw

When a draw is made, a window in the middle pictures it: what is opened shakes, bursts into its own cells, one reel for each thing rolls and stops from the left, and each thing takes the stage with its name and count, the rarest last and with the most light. It only pictures what the server has already done, so closing it changes nothing ([ADR-230](../adr/ADR-230-a-bag-to-open.md) D6, D7). The look follows [look.md](look.md).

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

One common thing, in Vietnamese and English:

![A common opening, Vietnamese](../screenshots/476-a-reveal-for-every-draw/common-vi.png)

![A common opening, English](../screenshots/476-a-reveal-for-every-draw/common-en.png)

Several things up to a legendary one (a made-up draw, filmed by `CARBON_CAPTURE_REVEAL`):

![A rarest opening, Vietnamese](../screenshots/476-a-reveal-for-every-draw/rarest-vi.png)

![A rarest opening, English](../screenshots/476-a-reveal-for-every-draw/rarest-en.png)

A real tower bag, opened through the server:

![A real opening](../screenshots/476-a-reveal-for-every-draw/real-opening-vi.png)

At the smallest window and at a wide one:

![The smallest and a wide window](../screenshots/476-a-reveal-for-every-draw/smallest-and-wide.png)
