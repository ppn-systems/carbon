// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.VectorArt.Dtos;

internal sealed class CvgItemCatalogDto
{
    public uint ItemId { get; set; }
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public byte Tier { get; set; } = 1;
    public string AccentColor { get; set; } = "#94A3B8";
    public string File { get; set; } = string.Empty;
}
