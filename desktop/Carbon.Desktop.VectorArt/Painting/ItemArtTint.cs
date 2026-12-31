// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Painting;

/// <summary>
/// A per-draw recolour of an item's own vector shapes (prompt #19). A forged item changes only its metal fills (low
/// saturation), by a three-stop ramp on the authored luminance: <see cref="Shade"/>, <see cref="Sheen"/> (the middle)
/// and <see cref="Light"/>; wood, leather and gems keep their colour (prompt 145). <see cref="Edge"/> lights up the
/// shape outlines, <see cref="Brighten"/> lifts toward white (a passing light sweep, on a forged item only the light
/// stop), and a non-transparent <see cref="Solid"/> paints the whole silhouette one colour (the rim and the aura).
/// A value type passed by <see langword="in"/>: drawing with it allocates nothing.
/// </summary>
/// <param name="Sheen">Middle stop of the metal ramp (transparent keeps the authored colour).</param>
/// <param name="SheenAmount">How far metal fills move toward the ramp (<c>0</c> = no ramp).</param>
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
    /// <summary>Saturation below which a fill counts as metal.</summary>
    public const float MetalSaturation = 0.35f;

    /// <summary>Authored luminance below which metal takes the shade stop.</summary>
    public const float ShadeBelow = 0.6f;

    /// <summary>Authored luminance from which metal takes the light stop.</summary>
    public const float LightFrom = 0.87f;

    /// <summary>Gets the shade stop of the metal ramp (transparent keeps the authored colour).</summary>
    public ColorRgba Shade { get; init; }

    /// <summary>Gets the light stop of the metal ramp (transparent keeps the authored colour).</summary>
    public ColorRgba Light { get; init; }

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
        float brighten = this.Brighten;
        if (this.SheenAmount > 0f)
        {
            float max = MathF.Max(r, MathF.Max(g, b));
            float min = MathF.Min(r, MathF.Min(g, b));
            float saturation = max <= 0f ? 0f : (max - min) / max;
            float luminance = ((0.299f * r) + (0.587f * g) + (0.114f * b)) / 255f;
            bool metal = saturation < MetalSaturation;
            if (metal)
            {
                ColorRgba stop = luminance < ShadeBelow ? this.Shade : luminance < LightFrom ? this.Sheen : this.Light;
                if (stop.A > 0)
                {
                    float k = Math.Clamp(this.SheenAmount, 0f, 1f);
                    r += (stop.R - r) * k;
                    g += (stop.G - g) * k;
                    b += (stop.B - b) * k;
                }
            }

            // A light sweep over a forged item catches only the light stop.
            brighten = metal && luminance >= LightFrom ? brighten : 0f;
        }

        return Lift(r, g, b, color.A, brighten);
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
        return Lift(r, g, b, color.A, this.SheenAmount > 0f ? 0f : this.Brighten * 0.6f);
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
