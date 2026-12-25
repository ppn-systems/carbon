// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Targeting;

/// <summary>The interact-key prompt to draw this frame: what the key does and where its target and the hero are on screen.</summary>
/// <param name="Kind">What the key does to the target.</param>
/// <param name="Thing">The box of the target on screen.</param>
/// <param name="Hero">The box of the hero on screen.</param>
/// <param name="Plot">The farm plot the player aims at or stands nearest, shown above the action.</param>
public readonly record struct InteractionPrompt(InteractionKind Kind, RectangleF Thing, RectangleF Hero, FarmPlotView? Plot = null)
{
    /// <summary>The box of the hero's own name plate on screen; empty when there is none.</summary>
    public RectangleF HeroPlate { get; init; }

    /// <summary>Screen pixels between a prompt and the thing it names.</summary>
    public const float Gap = 8f;

    /// <summary>
    /// Gets where a prompt of <paramref name="width"/> by <paramref name="height"/> stands: centred under the thing, or over
    /// it where it would cover the hero or their name, and then over those too.
    /// </summary>
    public RectangleF Place(float width, float height)
    {
        float x = System.MathF.Floor(this.Thing.X + (this.Thing.Width * 0.5f) - (width * 0.5f));
        RectangleF placed = new(x, System.MathF.Floor(this.Thing.Y + this.Thing.Height + Gap), width, height);
        if (!Covers(this.Hero, placed) && !Covers(this.HeroPlate, placed))
        {
            return placed;
        }

        placed = placed with { Y = System.MathF.Floor(this.Thing.Y - Gap - height) };
        placed = Over(this.Hero, placed);
        return Over(this.HeroPlate, placed);
    }

    private static bool Covers(RectangleF box, RectangleF placed) => box.Width > 0f && placed.Overlaps(in box);

    private static RectangleF Over(RectangleF box, RectangleF placed) =>
        Covers(box, placed) ? placed with { Y = System.MathF.Floor(box.Y - Gap - placed.Height) } : placed;
}
