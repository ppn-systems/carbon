// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.VectorArt.Dtos;

internal sealed class CvgPointLightDto
{
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    public float Radius { get; set; } = 64f;
    public string Color { get; set; } = "#FFFFFF";
    public float Intensity { get; set; } = 0.7f;
    public bool RareOnly { get; set; }

    /// <summary>Seconds of one slow swell and fade of a creature's light; 0 for a steady one.</summary>
    public float BreathSeconds { get; set; }

    /// <summary>What a creature's light is multiplied by through its attack wind-up.</summary>
    public float WindupScale { get; set; } = 1f;
}
