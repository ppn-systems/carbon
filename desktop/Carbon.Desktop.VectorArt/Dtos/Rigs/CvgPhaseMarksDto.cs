// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation.Motion;

namespace Carbon.Desktop.VectorArt.Dtos.Rigs;

internal sealed class CvgPhaseMarksDto
{
    public float WindupEnd { get; set; } = AttackPhaseMarks.Default.WindupEnd;
    public float TravelEnd { get; set; } = AttackPhaseMarks.Default.TravelEnd;
    public float ActiveEnd { get; set; } = AttackPhaseMarks.Default.ActiveEnd;
}
