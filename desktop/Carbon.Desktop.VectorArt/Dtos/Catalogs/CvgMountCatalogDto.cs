// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.VectorArt.Dtos.Catalogs;

internal sealed class CvgMountCatalogDto
{
    public int SchemaVersion { get; set; } = 1;
    public List<CvgMountEntryDto> Mounts { get; set; } = [];
}
