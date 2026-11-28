// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.VectorArt.Dtos;

internal sealed class CvgItemBlueprintDto
{
    public int SchemaVersion { get; set; } = 1;
    public uint ItemId { get; set; }
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public byte Tier { get; set; } = 1;
    public string CategoryLabel { get; set; } = "Item";
    public string AccentColor { get; set; } = "#94A3B8";
    public bool HeldVisible { get; set; } = true;
    public CvgEquipmentVisualDto? ArmorVisual { get; set; }
    public float GripX { get; set; }
    public float GripY { get; set; }
    public float RestAngleDeg { get; set; }
    public float WorldScale { get; set; } = 1f;
    public Dictionary<string, string> Palette { get; set; } = [];
    public List<CvgShapeDto> Shapes { get; set; } = [];
}
