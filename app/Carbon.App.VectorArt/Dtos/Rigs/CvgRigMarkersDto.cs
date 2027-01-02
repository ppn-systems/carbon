// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.App.VectorArt.Dtos.Rigs;

internal sealed class CvgRigMarkersDto
{
    public List<CvgPointDto> Eyes { get; set; } = [];
    public List<CvgPointDto> EyesSide { get; set; } = [];
    public CvgPointDto? Crown { get; set; }
    public bool ShineInDark { get; set; }
    public bool SlitEyes { get; set; }
    public bool StillWhenIdle { get; set; }
    public string EyeGlowColor { get; set; } = string.Empty;
}
