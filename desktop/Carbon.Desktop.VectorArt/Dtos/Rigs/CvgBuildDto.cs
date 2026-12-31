// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.VectorArt.Dtos.Rigs;

/// <summary>A build file (<c>resources/art/builds/&lt;word&gt;.cvg.json</c>, ADR-179).</summary>
internal sealed class CvgBuildDto
{
    public int SchemaVersion { get; set; } = 1;
    public string Id { get; set; } = string.Empty;

    /// <summary>The rig height the offsets of the gestures are written for.</summary>
    public float DesignHeight { get; set; } = 32f;

    public List<string> Legs { get; set; } = [];
    public CvgBuildWeightDto Weight { get; set; } = new();

    /// <summary>The names, in <see cref="Gestures"/>, of the small acts of one that stands about.</summary>
    public List<string> Acts { get; set; } = [];

    public Dictionary<string, CvgAnimationDto> Gestures { get; set; } = [];
}
