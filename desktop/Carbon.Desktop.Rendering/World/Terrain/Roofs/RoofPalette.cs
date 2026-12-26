// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// The colours of one roof style: at most a lit and a shaded value, their row line, ridge, edge and outline, the crest of
/// a parapet, and the lit edge under each row line of a roof laid in hard courses.
/// </summary>
internal readonly record struct RoofPalette(
    ColorRgba Light, ColorRgba Dark, ColorRgba Line, ColorRgba Ridge, ColorRgba Fascia, ColorRgba Outline, ColorRgba Crest, ColorRgba Sheen)
{
    /// <summary>Gets the quads one shingle course costs: a lit edge under its row line is a second one.</summary>
    public int LinesPerRow => this.Sheen.A > 0 ? 2 : 1;

    /// <summary>Gets the palette as it looks at <paramref name="wet"/> (0..1) in rain.</summary>
    public RoofPalette Under(float wet) => new(
        WetTone.Of(this.Light, wet),
        WetTone.Of(this.Dark, wet),
        WetTone.Of(this.Line, wet),
        WetTone.Of(this.Ridge, wet),
        WetTone.Of(this.Fascia, wet),
        WetTone.Of(this.Outline, wet),
        WetTone.Of(this.Crest, wet),
        WetTone.Of(this.Sheen, wet));

    public RoofPalette Faded(float alpha) => new(
        this.Light.WithAlphaFactor(alpha),
        this.Dark.WithAlphaFactor(alpha),
        this.Line.WithAlphaFactor(alpha),
        this.Ridge.WithAlphaFactor(alpha),
        this.Fascia.WithAlphaFactor(alpha),
        this.Outline.WithAlphaFactor(alpha),
        this.Crest.WithAlphaFactor(alpha),
        this.Sheen.WithAlphaFactor(alpha));

    public static RoofPalette For(RoofStyle style) => style switch
    {
        RoofStyle.Thatch => new(new(190, 160, 90), new(146, 116, 66), new(110, 84, 52), new(222, 196, 124), new(92, 68, 44), new(40, 30, 26), default, default),
        RoofStyle.Slate => new(
            new(90, 100, 132), new(60, 66, 96), new(28, 30, 52), new(146, 164, 206), new(36, 38, 60), new(16, 18, 32), default, new(150, 168, 208, 62)),
        RoofStyle.FlatClay => new(new(212, 168, 110), new(182, 138, 92), new(160, 112, 76), new(232, 196, 140), new(132, 90, 62), new(58, 40, 34), new(240, 208, 156), default),
        RoofStyle.Metal => new(new(148, 158, 170), new(106, 114, 132), new(78, 84, 104), new(196, 206, 218), new(68, 72, 90), new(28, 32, 46), default, default),
        RoofStyle.Shingle or _ => new(new(182, 82, 58), new(136, 56, 50), new(86, 28, 40), new(222, 122, 76), new(90, 40, 40), new(46, 20, 28), default, default),
    };
}
