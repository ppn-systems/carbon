// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Desktop.VectorArt.Dtos.Biomes;
using Carbon.Desktop.VectorArt.Dtos.Catalogs;

namespace Carbon.Desktop.VectorArt.Dtos;

[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(CvgCatalogDto))]
[JsonSerializable(typeof(CvgMountCatalogDto))]
[JsonSerializable(typeof(CvgEntityRigDto))]
[JsonSerializable(typeof(CvgItemBlueprintDto))]
[JsonSerializable(typeof(CvgPropBlueprintDto))]
[JsonSerializable(typeof(CvgBiomeBlueprintDto))]
[JsonSerializable(typeof(CvgStructureBlueprintDto))]
internal sealed partial class CvgJsonContext : JsonSerializerContext;
