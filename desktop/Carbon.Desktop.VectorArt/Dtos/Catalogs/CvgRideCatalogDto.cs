// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.VectorArt.Dtos.Catalogs;

/// <summary><c>mounts/catalog.cvg.json</c> lists <c>mounts</c>, <c>boats/catalog.cvg.json</c> lists <c>boats</c>.</summary>
internal sealed class CvgRideCatalogDto
{
    public int SchemaVersion { get; set; } = 1;
    public List<CvgRideEntryDto> Mounts { get; set; } = [];
    public List<CvgRideEntryDto> Boats { get; set; } = [];
}
