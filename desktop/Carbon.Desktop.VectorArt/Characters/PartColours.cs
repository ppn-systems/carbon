// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>The colours one piece draws with, by <see cref="PartTone"/>.</summary>
/// <param name="Main">Base colour.</param>
/// <param name="Trim">Accent.</param>
/// <param name="Second">Second material.</param>
/// <param name="Light">Highlight of the base.</param>
/// <param name="Shade">Shade cast by the piece on what is under it.</param>
internal readonly record struct PartColours(ColorRgba Main, ColorRgba Trim, ColorRgba Second, ColorRgba Light, ColorRgba Shade)
{
    private static readonly ColorRgba s_glow = new(125, 211, 252, 255);

    /// <summary>Gets the same colours for the limb on the far side of a profile, which sits back in shadow.</summary>
    public PartColours FarSide() => new(
        ShapeColouring.FarSide(this.Main),
        ShapeColouring.FarSide(this.Trim),
        ShapeColouring.FarSide(this.Second),
        ShapeColouring.FarSide(this.Light),
        ShapeColouring.FarSide(this.Shade));

    public ColorRgba Of(PartTone tone) => tone switch
    {
        PartTone.Main => this.Main,
        PartTone.Light => this.Light,
        PartTone.Trim => this.Trim,
        PartTone.Second => this.Second,
        PartTone.Dark => RigInk.Outline,
        PartTone.Glow => s_glow,
        PartTone.Shade or _ => this.Shade,
    };
}
