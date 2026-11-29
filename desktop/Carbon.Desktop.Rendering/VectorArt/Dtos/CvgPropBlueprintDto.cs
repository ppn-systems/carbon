// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.VectorArt.Dtos;

internal sealed class CvgPropBlueprintDto
{
    public int SchemaVersion { get; set; } = 2;
    public byte PropType { get; set; }
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public float DesignRadius { get; set; } = 20f;
    public bool HasCanopy { get; set; }
    public bool AllowMirror { get; set; } = true;
    public bool IsWoody { get; set; }
    public bool IsIcy { get; set; }
    public float RareLastVariantChance { get; set; } = 0.12f;
    public CvgPointLightDto? Light { get; set; }
    public List<Dictionary<string, string>> PaletteVariants { get; set; } = [];
    public List<CvgShapeDto> GroundShapes { get; set; } = [];
    public List<CvgShapeDto> CanopyShapes { get; set; } = [];
    public List<CvgShapeDto> RemnantShapes { get; set; } = [];
}
