// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.VectorArt.Dtos;

internal sealed class CvgAnimDto
{
    public float Duration { get; set; } = 1f;
    public bool Loop { get; set; } = true;
    public CvgPhaseMarksDto? PhaseMarks { get; set; }
    public float? BlendIn { get; set; }
    public float StrideLength { get; set; }
    public float[]? Wrist { get; set; }
    public List<CvgKeyframeDto> Tracks { get; set; } = [];
}
