// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.VectorArt.Dtos;

internal sealed class CvgBiomeDecalLayerDto
{
    public string Id { get; set; } = string.Empty;
    public float Chance { get; set; }
    public int MaxCount { get; set; } = 1;
    public string Placement { get; set; } = "any";
    public bool Jitter { get; set; } = true;
    public List<CvgBiomeDetailVariantDto> Variants { get; set; } = [];
}
