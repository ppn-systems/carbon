// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.VectorArt.Dtos.Biomes;

namespace Carbon.Desktop.VectorArt.Dtos.Catalogs;

internal sealed class CvgCatalogDto
{
    public int SchemaVersion { get; set; } = 2;
    public List<CvgBuildCatalogDto> Builds { get; set; } = [];
    public List<CvgCharacterCatalogDto> Characters { get; set; } = [];
    public List<CvgArchetypeCatalogDto> Monsters { get; set; } = [];
    public List<CvgArchetypeCatalogDto> Npcs { get; set; } = [];
    public List<CvgItemCatalogDto> Items { get; set; } = [];
    public List<CvgPropCatalogDto> Props { get; set; } = [];
    public List<CvgBiomeCatalogDto> Biomes { get; set; } = [];
    public List<CvgStructureCatalogDto> Structures { get; set; } = [];
    public List<CvgHouseCatalogDto> Houses { get; set; } = [];
    public List<CvgUiIconCatalogDto> UiIcons { get; set; } = [];
    public CvgUiIconCatalogDto? TreeSapling { get; set; }
}
