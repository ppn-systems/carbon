// Copyright (c) 2026 PPN Systems. All rights reserved.


using Carbon.Desktop.Rendering.VectorArt.Animation;

namespace Carbon.Desktop.Rendering.VectorArt.Dtos;

internal sealed class CvgPhaseMarksDto
{
    public float WindupEnd { get; set; } = AttackPhaseMarks.Default.WindupEnd;
    public float TravelEnd { get; set; } = AttackPhaseMarks.Default.TravelEnd;
    public float ActiveEnd { get; set; } = AttackPhaseMarks.Default.ActiveEnd;
}
