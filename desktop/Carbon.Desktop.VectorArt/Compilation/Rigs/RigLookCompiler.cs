// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.IO;
using Carbon.Desktop.VectorArt.Characters.Face;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Dtos.Rigs;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compilation.Rigs;

/// <summary>Turns the <c>look</c> block of a rig file into a <see cref="RigLook"/>, refusing what cannot be drawn.</summary>
internal static class RigLookCompiler
{
    // The races' eye option offers this many choices (races.json).
    private const int EyeStyles = 4;

    /// <summary>Returns the compiled look, or <see langword="null"/> when the file declares none.</summary>
    public static RigLook? Compile(CvgEntityRigDto dto, string filePath)
    {
        if (dto.Look is not { } look)
        {
            return null;
        }

        if (look.HairPart is < 0 or >= HairModels.Styles || look.EyeStyle is < 0 or >= EyeStyles)
        {
            throw new InvalidDataException(
                $"Rig '{dto.Id}' look needs hairPart in [0, {HairModels.Styles}) and eyeStyle in [0, {EyeStyles}) in {filePath}");
        }

        CharacterPalette palette = new(
            Colour(look.Skin, "skin", dto.Id, filePath),
            Colour(look.SkinShadow, "skinShadow", dto.Id, filePath),
            Colour(look.Hair, "hair", dto.Id, filePath),
            Colour(look.HairHighlight, "hairHighlight", dto.Id, filePath),
            Colour(look.Iris, "iris", dto.Id, filePath),
            (byte)look.HairPart,
            (byte)look.EyeStyle);
        return new RigLook(palette, look.HairLine ?? float.NegativeInfinity);
    }

    private static ColorRgba Colour(string value, string name, string id, string filePath) =>
        value is ['#', .. { Length: 6 } hex] && uint.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb)
            ? new ColorRgba((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255)
            : throw new InvalidDataException($"Rig '{id}' look {name} '{value}' is not #RRGGBB in {filePath}");
}
