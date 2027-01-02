// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Reveal;

/// <summary>Where everything of a reveal stands on a canvas, for a number of things.</summary>
/// <param name="Width">The canvas's width.</param>
/// <param name="Height">The canvas's height.</param>
/// <param name="Count">How many things are shown.</param>
internal readonly record struct RevealLayout(float Width, float Height, int Count)
{
    private const float MostPitch = 152f;
    private const float Margin = 32f;
    private const float Gutter = 18f;
    private const float LoneSide = 140f;
    private const float MostSide = 116f;
    private const float ButtonWidth = 188f;
    private const float ButtonHeight = 40f;

    /// <summary>Gets the middle of the row of things, and of the picture that bursts.</summary>
    public Vector2 Center => new(MathF.Floor(this.Width * 0.5f), MathF.Floor(this.Height * 0.47f));

    /// <summary>Gets how far apart the things stand.</summary>
    public float Pitch => MathF.Floor(MathF.Min(MostPitch, (this.Width - (Margin * 2f)) / this.Count));

    /// <summary>Gets the side of the card of a thing.</summary>
    public float Side => this.Count == 1 ? LoneSide : MathF.Min(MostSide, this.Pitch - Gutter);

    /// <summary>The card of the thing at <paramref name="index"/>.</summary>
    public RectangleF Card(int index)
    {
        float pitch = this.Pitch;
        float side = this.Side;
        float left = this.Center.X - (pitch * this.Count * 0.5f);
        float x = MathF.Floor(left + (pitch * index) + ((pitch - side) * 0.5f));
        return new RectangleF(x, MathF.Floor(this.Center.Y - (side * 0.5f)), side, side);
    }

    /// <summary>Gets the line the title is centred on.</summary>
    public float TitleY => MathF.Floor(this.Center.Y - (this.Side * 0.5f) - 88f);

    /// <summary>Gets where the names begin.</summary>
    public float NameY => MathF.Floor(this.Center.Y + (this.Side * 0.5f) + 14f);

    /// <summary>Gets the button that asks for the next draw.</summary>
    public RectangleF Button =>
        new(MathF.Floor(this.Center.X - (ButtonWidth * 0.5f)), this.NameY + 84f, ButtonWidth, ButtonHeight);

    /// <summary>Gets the line of the hint that says what a press does.</summary>
    public float HintY => this.Button.Bottom + 14f;

    /// <summary>Gets the darkened stage behind everything.</summary>
    public RectangleF Stage
    {
        get
        {
            float top = this.TitleY - 34f;
            return new RectangleF(0f, top, this.Width, this.HintY + 38f - top);
        }
    }
}
