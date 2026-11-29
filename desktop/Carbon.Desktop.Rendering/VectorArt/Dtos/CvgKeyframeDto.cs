// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.VectorArt.Dtos;

internal sealed class CvgKeyframeDto
{
    public float T { get; set; }
    public string? Ease { get; set; }
    public Dictionary<string, CvgBonePoseDto> Bones { get; set; } = [];
}
