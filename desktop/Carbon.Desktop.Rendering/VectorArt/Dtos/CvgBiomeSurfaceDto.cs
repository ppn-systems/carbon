// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.VectorArt.Dtos;

internal sealed class CvgBiomeSurfaceDto
{
    public string Pattern { get; set; } = "patches";
    public List<string> Colors { get; set; } = [];
    public string? Accent { get; set; }
    public float Scale { get; set; } = 1f;
    public float Variation { get; set; } = 0.06f;
    public float Grain { get; set; } = 0.05f;
}
