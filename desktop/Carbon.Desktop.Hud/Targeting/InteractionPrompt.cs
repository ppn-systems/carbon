// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Desktop.Ui.Skin;
using System.Numerics;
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

    /// <summary>Whether the balloon offered flies back down to where the player came up (ADR-187 D8).</summary>
    public bool FliesBack { get; init; }

    /// <summary>The box of the plate or loot name of the thing, which may stand below it; empty without one.</summary>
    public RectangleF ThingText { get; init; }

    /// <summary>Screen pixels between a prompt and the thing it names.</summary>
    public const float Gap = 8f;

    /// <summary>
    /// Gets where a prompt of <paramref name="width"/> by <paramref name="height"/> stands: centred under the thing, or
    /// under the thing's name where that went below it; over the thing where both would cover the hero or a name, and then
    /// over those too.
    /// </summary>
    public RectangleF Place(float width, float height)
    {
        float x = System.MathF.Floor(this.Thing.X + (this.Thing.Width * 0.5f) - (width * 0.5f));
        RectangleF placed = new(x, System.MathF.Floor(this.Thing.Y + this.Thing.Height + Gap), width, height);
        if (this.IsClear(placed))
        {
            return placed;
        }

        if (Covers(this.ThingText, placed))
        {
            RectangleF under = placed with { Y = System.MathF.Ceiling(this.ThingText.Y + this.ThingText.Height) };
            if (this.IsClear(under))
            {
                return under;
            }
        }

        placed = placed with { Y = System.MathF.Floor(this.Thing.Y - Gap - height) };
        placed = Over(this.ThingText, placed);
        placed = Over(this.Hero, placed);
        return Over(this.HeroPlate, placed);
    }

    /// <summary>Gets this prompt with every box taken from window pixels to the canvas of <paramref name="scale"/>.</summary>
    internal InteractionPrompt OnCanvas(UiScaleState scale) => this with
    {
        Thing = ToCanvas(scale, this.Thing),
        Hero = ToCanvas(scale, this.Hero),
        HeroPlate = ToCanvas(scale, this.HeroPlate),
        ThingText = ToCanvas(scale, this.ThingText),
    };

    private bool IsClear(RectangleF placed) =>
        !Covers(this.Hero, placed) && !Covers(this.HeroPlate, placed) && !Covers(this.ThingText, placed);

    private static RectangleF ToCanvas(UiScaleState scale, RectangleF window)
    {
        Vector2 min = scale.ToCanvas(new Vector2(window.X, window.Y));
        Vector2 max = scale.ToCanvas(new Vector2(window.X + window.Width, window.Y + window.Height));
        return new RectangleF(min.X, min.Y, max.X - min.X, max.Y - min.Y);
    }

    private static bool Covers(RectangleF box, RectangleF placed) => box.Width > 0f && placed.Overlaps(in box);

    private static RectangleF Over(RectangleF box, RectangleF placed) =>
        Covers(box, placed) ? placed with { Y = System.MathF.Floor(box.Y - Gap - placed.Height) } : placed;
}
