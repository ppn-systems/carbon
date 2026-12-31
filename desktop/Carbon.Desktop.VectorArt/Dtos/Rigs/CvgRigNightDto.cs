// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.VectorArt.Dtos.Rigs;

/// <summary>
/// What a rig changes after dark: it leaves out its shapes tagged <c>day</c>, draws these over the rest and, when it
/// names any, carries these lights instead of its own.
/// </summary>
internal sealed class CvgRigNightDto
{
    public List<CvgShapeDto> Shapes { get; set; } = [];

    public List<CvgPointLightDto>? Lights { get; set; }
}
