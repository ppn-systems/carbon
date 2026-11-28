// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.VectorArt.Dtos;

internal sealed class CvgArchetypeCatalogDto
{
    public ushort ArchetypeId { get; set; }
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public byte Level { get; set; } = 1;
    public string AccentColor { get; set; } = "#F87171";
    public string File { get; set; } = string.Empty;
    public bool Elite { get; set; }
}
