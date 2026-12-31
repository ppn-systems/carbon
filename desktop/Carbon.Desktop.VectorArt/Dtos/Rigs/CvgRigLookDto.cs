// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Dtos.Rigs;

/// <summary>
/// The <c>look</c> block of a person's art file: the colours and part picks its face and hair are drawn with, and the
/// design height above which headgear hides the hair.
/// </summary>
internal sealed class CvgRigLookDto
{
    public string Skin { get; set; } = string.Empty;
    public string SkinShadow { get; set; } = string.Empty;
    public string Hair { get; set; } = string.Empty;
    public string HairHighlight { get; set; } = string.Empty;
    public string Iris { get; set; } = string.Empty;

    /// <summary>Index of the race's hair part option.</summary>
    public int HairPart { get; set; }

    /// <summary>Index of the race's eye option.</summary>
    public int EyeStyle { get; set; }

    /// <summary>Design height (negative is up) above which no hair is drawn; unset shows all of it.</summary>
    public float? HairLine { get; set; }
}
