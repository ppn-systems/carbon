// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.VectorArt.Painting;

/// <summary>
/// The colour of a shape: brightness, palette, far side, flash, tint, rank and fade, in that order. What is the same for a
/// whole list of shapes is held here; the far side is each shape's own.
/// </summary>
internal readonly struct ShapeColouring
{
    private const float FarSideMix = 0.25f;

    /// <summary>A shape less opaque than this is a glow or a shade, not a body.</summary>
    public const byte SolidFrom = 200;

    private readonly float _hitFlash;
    private readonly byte _alpha;

    /// <summary>Colours shapes as authored, but for the flash of a blow and a fade.</summary>
    public ShapeColouring(float hitFlash, byte alpha)
    {
        _hitFlash = hitFlash;
        _alpha = alpha;
    }

    /// <summary>Gets the look of the person drawn; only a modular human takes its colours from it.</summary>
    public CharacterPalette Palette { get; init; }

    /// <summary>Gets whether the palette's skin and hair replace the authored colours.</summary>
    public bool SupportsModularHuman { get; init; }

    /// <summary>Gets the recolour of an item.</summary>
    public ItemArtTint Tint { get; init; }

    /// <summary>Gets the rank whose ink the outlines take.</summary>
    public RigOverlay Rank { get; init; }

    /// <summary>Gets the brightness of the authored colours, such as a tree crown's; zero stands for unchanged.</summary>
    public float Brightness { get; init; }

    /// <summary>Gets the one colour every shape and outline takes instead of its own; none where it has no alpha.</summary>
    public ColorRgba Flat { get; init; }

    /// <summary>A colour on the far side of a profile: a quarter of the way to the ink.</summary>
    public static ColorRgba FarSide(ColorRgba c) => ColorRgba.MixKeepingAlpha(c, RigInk.Outline, FarSideMix);

    /// <summary>
    /// The light and dark bands of <paramref name="fill"/> on <paramref name="s"/>. Only a brightened, tinted, flashing or
    /// recoloured fill needs them derived again.
    /// </summary>
    public static (ColorRgba Top, ColorRgba Bottom) BandsOf(in CompiledVectorShape s, ColorRgba fill)
    {
        if (fill == s.Color)
        {
            return (s.LightBand, s.DarkBand);
        }

        bool skin = s.Role is VectorPaletteRole.Skin or VectorPaletteRole.SkinShadow;
        return skin ? ShadeRamp.ForSkin(fill, s.Shade) : ShadeRamp.For(fill, s.Shade);
    }

    /// <summary>Gets the colours <paramref name="s"/> is painted in.</summary>
    /// <param name="s">The shape.</param>
    /// <param name="farSide">Whether it is on the far side of a profile.</param>
    public ShapeInk Of(in CompiledVectorShape s, bool farSide = false)
    {
        if (this.Flat.A > 0)
        {
            // A glow is no part of a shape's body and takes nothing.
            ColorRgba flat = s.Color.A < SolidFrom ? default : this.Flat;
            return new ShapeInk(flat, flat, true);
        }

        ColorRgba baseCol = this.Brighten(this.Palette.ColorOf(in s, this.SupportsModularHuman));
        if (farSide)
        {
            baseCol = FarSide(baseCol);
        }

        ItemArtTint tint = this.Tint;
        ColorRgba fill = HitFlash.Apply(baseCol, _hitFlash);
        if (!tint.IsNone)
        {
            fill = tint.ApplyFill(fill);
        }

        fill = this.Fade(fill);

        ColorRgba outline = default;
        if (s.HasOutline)
        {
            outline = HitFlash.Apply(RigRankLook.InkOutline(this.Brighten(s.OutlineColor), this.Rank), _hitFlash * 0.45f);
            if (!tint.IsNone)
            {
                outline = tint.ApplyOutline(outline);
            }

            outline = this.Fade(outline);
        }

        return new ShapeInk(fill, outline, tint.Solid.A > 0);
    }

    private ColorRgba Fade(ColorRgba c) =>
        _alpha < 255 ? new ColorRgba(c.R, c.G, c.B, (byte)(c.A * _alpha / 255)) : c;

    private ColorRgba Brighten(ColorRgba c)
    {
        float k = this.Brightness;
        return k == 0f
            ? c
            : new ColorRgba((byte)Math.Clamp(c.R * k, 0f, 255f), (byte)Math.Clamp(c.G * k, 0f, 255f), (byte)Math.Clamp(c.B * k, 0f, 255f), c.A);
    }
}
