// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.VectorArt.Dtos.Blueprints;

internal sealed class CvgHouseBlueprintDto
{
    public int SchemaVersion { get; set; } = 2;
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string On { get; set; } = string.Empty;
    public List<string> Homes { get; set; } = [];
    public List<string> Walls { get; set; } = [];
    public Dictionary<string, string> Palette { get; set; } = [];
    public List<CvgShapeDto> Shapes { get; set; } = [];
}
