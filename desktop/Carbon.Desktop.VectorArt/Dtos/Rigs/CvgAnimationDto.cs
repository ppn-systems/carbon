// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Desktop.VectorArt.Dtos.Rigs;

internal sealed class CvgAnimationDto
{
    public float Duration { get; set; } = 1f;
    public bool Loop { get; set; } = true;
    public CvgPhaseMarksDto? PhaseMarks { get; set; }
    public float? BlendIn { get; set; }
    public float StrideLength { get; set; }

    /// <summary>The world height of the rig whose file holds the clip, set when clips are borrowed (not written).</summary>
    [JsonIgnore]
    public float MadeForHeight { get; set; }

    public float[]? Wrist { get; set; }
    public List<CvgKeyframeDto> Tracks { get; set; } = [];
}
