// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.VectorArt.Dtos.Rigs;

namespace Carbon.Desktop.VectorArt.Dtos.Blueprints;

internal sealed class CvgItemBlueprintDto
{
    public int SchemaVersion { get; set; } = 1;
    public uint ItemId { get; set; }
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public byte Tier { get; set; } = 1;
    public string CategoryLabel { get; set; } = "Item";

    /// <summary>How the item is carried when not in use: <c>sword</c>, <c>shoulder</c>, <c>staff</c>, <c>bow</c> or <c>rod</c>; absent for in the hand.</summary>
    public string? HeldRest { get; set; }
    public string AccentColor { get; set; } = "#94A3B8";
    public bool HeldVisible { get; set; } = true;
    public CvgEquipmentVisualDto? ArmorVisual { get; set; }
    public float GripX { get; set; }
    public float GripY { get; set; }
    public float RestAngleDeg { get; set; }
    public float WorldScale { get; set; } = 1f;
    public Dictionary<string, string> Palette { get; set; } = [];
    public List<CvgShapeDto> Shapes { get; set; } = [];

    /// <summary>Shapes only the icon shows, over <see cref="Shapes"/>: a rod's coiled line and float, which the hand does not hold.</summary>
    public List<CvgShapeDto> IconShapes { get; set; } = [];
}
