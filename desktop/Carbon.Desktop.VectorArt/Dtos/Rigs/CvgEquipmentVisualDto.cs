// Copyright (c) 2026 PPN Systems. All rights reserved.



namespace Carbon.Desktop.VectorArt.Dtos.Rigs;

internal sealed class CvgEquipmentVisualDto
{
    public string PrimaryColor { get; set; } = "#92400E";
    public string SecondaryColor { get; set; } = "#B45309";
    public string TrimColor { get; set; } = "#F59E0B";

    /// <summary>The cut of the worn piece, a lower_snake <c>ArmourStyle</c> name.</summary>
    public string Style { get; set; } = string.Empty;

    /// <summary>Colour of the cape a chest piece wears; absent for the plain red one.</summary>
    public string? CapeColor { get; set; }
}
