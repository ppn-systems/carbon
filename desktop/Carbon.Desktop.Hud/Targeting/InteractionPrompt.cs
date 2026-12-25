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
    /// <summary>Screen pixels between a prompt and the thing it names.</summary>
    public const float Gap = 8f;

    /// <summary>
    /// Gets where a prompt of <paramref name="width"/> by <paramref name="height"/> stands: centred under the thing, or over
    /// it where it would cover the hero.
    /// </summary>
    public RectangleF Place(float width, float height)
    {
        float x = System.MathF.Floor(this.Thing.X + (this.Thing.Width * 0.5f) - (width * 0.5f));
        float below = System.MathF.Floor(this.Thing.Y + this.Thing.Height + Gap);
        float y = this.Hero.Width > 0f && x < this.Hero.X + this.Hero.Width && this.Hero.X < x + width &&
            below < this.Hero.Y + this.Hero.Height && this.Hero.Y < below + height
                ? System.MathF.Floor(this.Thing.Y - Gap - height)
                : below;
        return new RectangleF(x, y, width, height);
    }
}
