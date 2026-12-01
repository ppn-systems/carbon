// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.VectorArt.Items;

/// <summary>
/// A per-draw recolour of an item's own vector shapes (prompt #19). <see cref="Sheen"/> re-tints the item like a forged
/// metal (grey, metallic shapes take most of it, coloured parts such as a wooden grip keep more of their own colour),
/// <see cref="Edge"/> lights up the shape outlines, <see cref="Brighten"/> lifts everything toward white (a passing
/// light sweep), and a non-transparent <see cref="Solid"/> paints the whole silhouette one colour (the enchant aura).
/// A value type passed by <see langword="in"/>: drawing with it allocates nothing.
/// </summary>
/// <param name="Sheen">Metal tint colour.</param>
/// <param name="SheenAmount">How far fills move toward the tinted metal (<c>0..1</c>).</param>
/// <param name="Edge">Outline highlight colour.</param>
/// <param name="EdgeAmount">How far outlines move toward <see cref="Edge"/> (<c>0..1</c>).</param>
/// <param name="Brighten">Extra lift toward white (<c>0..1</c>).</param>
/// <param name="Solid">When its alpha is above 0, every fill and outline is this colour instead.</param>
internal readonly record struct ItemArtTint(
    ColorRgba Sheen,
    float SheenAmount,
    ColorRgba Edge,
    float EdgeAmount,
    float Brighten,
    ColorRgba Solid)
{
    /// <summary>Gets the identity tint (the item as authored).</summary>
    public static ItemArtTint None => default;

    /// <summary>Gets whether this tint leaves every colour as it is.</summary>
    public bool IsNone => this.SheenAmount <= 0f && this.EdgeAmount <= 0f && this.Brighten <= 0f && this.Solid.A == 0;

    /// <summary>Returns a tint that paints the whole silhouette <paramref name="color"/>.</summary>
    /// <param name="color">Silhouette colour (its alpha scales each shape's own alpha).</param>
    /// <returns>The tint.</returns>
    public static ItemArtTint Silhouette(ColorRgba color) => new(default, 0f, default, 0f, 0f, color);

    /// <summary>Returns this tint with <see cref="Brighten"/> set to <paramref name="brighten"/>.</summary>
    /// <param name="brighten">Lift toward white.</param>
    /// <returns>The tint.</returns>
    public ItemArtTint WithBrighten(float brighten) => this with { Brighten = brighten };

    /// <summary>Applies the tint to a shape fill.</summary>
    /// <param name="color">Authored fill.</param>
    /// <returns>The drawn fill.</returns>
    public ColorRgba ApplyFill(ColorRgba color)
    {
        if (this.Solid.A > 0)
        {
            return new ColorRgba(this.Solid.R, this.Solid.G, this.Solid.B, (byte)(this.Solid.A * color.A / 255));
        }

        float r = color.R;
        float g = color.G;
        float b = color.B;
        if (this.SheenAmount > 0f)
        {
            float max = MathF.Max(r, MathF.Max(g, b));
            float min = MathF.Min(r, MathF.Min(g, b));
            float saturation = max <= 0f ? 0f : (max - min) / max;
            float luminance = ((0.299f * r) + (0.587f * g) + (0.114f * b)) / 255f;
            float shade = 0.3f + (0.8f * luminance);
            float k = Math.Clamp(this.SheenAmount * (1f - (0.55f * saturation)), 0f, 1f);
            r += (MathF.Min(255f, this.Sheen.R * shade) - r) * k;
            g += (MathF.Min(255f, this.Sheen.G * shade) - g) * k;
            b += (MathF.Min(255f, this.Sheen.B * shade) - b) * k;
        }

        return Lift(r, g, b, color.A, this.Brighten);
    }

    /// <summary>Applies the tint to a shape outline.</summary>
    /// <param name="color">Authored outline.</param>
    /// <returns>The drawn outline.</returns>
    public ColorRgba ApplyOutline(ColorRgba color)
    {
        if (this.Solid.A > 0)
        {
            return new ColorRgba(this.Solid.R, this.Solid.G, this.Solid.B, (byte)(this.Solid.A * color.A / 255));
        }

        float k = Math.Clamp(this.EdgeAmount, 0f, 1f);
        float r = color.R + ((this.Edge.R - color.R) * k);
        float g = color.G + ((this.Edge.G - color.G) * k);
        float b = color.B + ((this.Edge.B - color.B) * k);
        return Lift(r, g, b, color.A, this.Brighten * 0.6f);
    }

    private static ColorRgba Lift(float r, float g, float b, byte a, float brighten)
    {
        float k = Math.Clamp(brighten, 0f, 1f);
        return new ColorRgba(
            (byte)Math.Clamp(r + ((255f - r) * k), 0f, 255f),
            (byte)Math.Clamp(g + ((255f - g) * k), 0f, 255f),
            (byte)Math.Clamp(b + ((255f - b) * k), 0f, 255f),
            a);
    }
}
