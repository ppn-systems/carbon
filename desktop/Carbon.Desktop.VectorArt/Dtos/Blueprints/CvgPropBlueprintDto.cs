// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.VectorArt.Dtos.Blueprints;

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

    /// <summary>Other bodies a prop may have besides <see cref="GroundShapes"/>, one shape list each.</summary>
    public List<List<CvgShapeDto>> GroundVariants { get; set; } = [];

    /// <summary>Where the crown meets its trunk, in design units: a larger or smaller crown grows about this point.</summary>
    public CvgPointDto CrownAnchor { get; set; } = new() { X = 0f, Y = -10f };

    /// <summary>Other crowns a tree may wear besides <see cref="CanopyShapes"/>, one shape list each.</summary>
    public List<List<CvgShapeDto>> CanopyVariants { get; set; } = [];
    public List<CvgShapeDto> RemnantShapes { get; set; } = [];
}
