// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compiled.Rigs;

/// <summary>
/// The colours and part picks one character look draws with, resolved from <c>races.json</c> by
/// <see cref="CharacterLookResolver"/> (ADR-042). Shapes tagged with a palette role take these colours.
/// </summary>
/// <param name="Skin">Skin base (role <c>skin</c>, first colour).</param>
/// <param name="SkinShadow">Skin shade (role <c>skin</c>, second colour).</param>
/// <param name="Hair">Hair base (role <c>hair</c>, first colour).</param>
/// <param name="HairHighlight">Hair highlight (role <c>hair</c>, second colour).</param>
/// <param name="Iris">Eye iris (role <c>eye</c>).</param>
/// <param name="HairPart">Choice index of the hair part option (role <c>hair</c>).</param>
/// <param name="EyeStyle">Choice index of the eye option (role <c>eye</c>).</param>
public readonly record struct CharacterPalette(
    ColorRgba Skin,
    ColorRgba SkinShadow,
    ColorRgba Hair,
    ColorRgba HairHighlight,
    ColorRgba Iris,
    byte HairPart,
    byte EyeStyle)
{
    /// <summary>Gets the palette drawn before <c>races.json</c> has synced: the first choice of each human option.</summary>
    public static CharacterPalette Default { get; } = new(
        new ColorRgba(245, 198, 165, 255),
        new ColorRgba(212, 155, 120, 255),
        new ColorRgba(43, 47, 69, 255),
        new ColorRgba(90, 100, 136, 255),
        new ColorRgba(30, 58, 138, 255),
        0,
        0);

    /// <summary>Gets the colour a rig shape draws with: the look's colour for a tagged skin or hair role on a modular rig.</summary>
    internal ColorRgba ColorOf(in CompiledVectorShape shape, bool supportsModularHuman)
    {
        if (!supportsModularHuman)
        {
            return shape.Color;
        }

        return shape.Role switch
        {
            VectorPaletteRole.Skin => this.Skin,
            VectorPaletteRole.SkinShadow => this.SkinShadow,
            VectorPaletteRole.Hair => this.Hair,
            VectorPaletteRole.None or VectorPaletteRole.Eye or _ => shape.Color,
        };
    }
}
