// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.VectorArt.Dtos;

internal sealed class CvgBiomeBlueprintDto
{
    public int SchemaVersion { get; set; } = 2;
    public byte BiomeId { get; set; }
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string GroundColor { get; set; } = "#4A824B";
    public string MinimapColor { get; set; } = "#56964A";
    public string CliffBase { get; set; } = "#464C52";
    public string CliffStrata { get; set; } = "#363B41";
    public string CliffHighlight { get; set; } = "#A5ACB4E6";
    public string CliffShadow { get; set; } = "#24282D";
    public int DetailChancePercent { get; set; } = 16;
    public Dictionary<string, string> Palette { get; set; } = [];
    public List<CvgBiomeDetailVariantDto> DetailVariants { get; set; } = [];
    public CvgBiomeSurfaceDto? Surface { get; set; }
    public List<CvgBiomeDecalLayerDto> Decals { get; set; } = [];
}
