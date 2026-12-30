// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.VectorArt.Dtos.Blueprints;

internal sealed class CvgStructureBlueprintDto
{
    public int SchemaVersion { get; set; } = 2;
    public byte StructureType { get; set; }
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public Dictionary<string, string> Palette { get; set; } = [];
    public List<CvgShapeDto> Shapes { get; set; } = [];
    public List<CvgShapeDto> OpenShapes { get; set; } = [];
    public List<CvgShapeDto> CoverShapes { get; set; } = [];
    public List<CvgShapeDto> NorthShapes { get; set; } = [];
    public List<CvgShapeDto> EastShapes { get; set; } = [];
    public List<CvgShapeDto> WestShapes { get; set; } = [];
    public List<CvgShapeDto> Traces { get; set; } = [];
    public List<int> Size { get; set; } = [];
}
