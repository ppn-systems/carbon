// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.VectorArt.Dtos;

internal sealed class CvgPointLightDto
{
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    public float Radius { get; set; } = 64f;
    public string Color { get; set; } = "#FFFFFF";
    public float Intensity { get; set; } = 0.7f;
    public bool RareOnly { get; set; }
}
