// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.VectorArt.Dtos.Catalogs;

internal sealed class CvgRideEntryDto
{
    public uint ItemId { get; set; }
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string AccentColor { get; set; } = "#38BDF8";
    public string File { get; set; } = string.Empty;
    public string FrontFile { get; set; } = string.Empty;

    /// <summary>The seat points, keyed <c>south</c>, <c>side</c> and <c>north</c>.</summary>
    public Dictionary<string, CvgPointDto>? Seat { get; set; }

    public float ShadowRadius { get; set; }

    /// <summary>A boat's <c>oars</c> or <c>sail</c>; unset for a mount.</summary>
    public string? Drive { get; set; }

    public float Length { get; set; }
    public float Beam { get; set; }

    /// <summary>Where the blades leave the water, keyed like <see cref="Seat"/>.</summary>
    public Dictionary<string, List<CvgPointDto>>? Blades { get; set; }
}
