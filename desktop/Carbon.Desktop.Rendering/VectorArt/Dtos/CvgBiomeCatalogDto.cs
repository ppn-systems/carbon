// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.VectorArt.Dtos;

internal sealed class CvgBiomeCatalogDto
{
    public byte BiomeId { get; set; }
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string File { get; set; } = string.Empty;
}
