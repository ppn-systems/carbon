// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Desktop.VectorArt.Dtos.Biomes;
using Carbon.Desktop.VectorArt.Dtos.Blueprints;
using Carbon.Desktop.VectorArt.Dtos.Catalogs;
using Carbon.Desktop.VectorArt.Dtos.Rigs;

namespace Carbon.Desktop.VectorArt.Dtos;

/// <summary>
/// The shapes of the art documents. A key none of them has is refused, so a misspelt one never costs a shape in silence.
/// </summary>
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(CvgCatalogDto))]
[JsonSerializable(typeof(CvgRideCatalogDto))]
[JsonSerializable(typeof(CvgEntityRigDto))]
[JsonSerializable(typeof(CvgBuildDto))]
[JsonSerializable(typeof(CvgItemBlueprintDto))]
[JsonSerializable(typeof(CvgPropBlueprintDto))]
[JsonSerializable(typeof(CvgBiomeBlueprintDto))]
[JsonSerializable(typeof(CvgStructureBlueprintDto))]
[JsonSerializable(typeof(CvgHouseBlueprintDto))]
internal sealed partial class CvgJsonContext : JsonSerializerContext;
