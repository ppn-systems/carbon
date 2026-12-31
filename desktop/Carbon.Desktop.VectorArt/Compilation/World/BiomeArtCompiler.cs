// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Biomes;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compilation.World;

/// <summary>Compiles the art of a biome: its colours, its details, its surface and its decals.</summary>
internal static class BiomeArtCompiler
{
    public static CompiledBiomeArt Compile(string filePath)
    {
        CvgBiomeBlueprintDto dto = ArtDocument.Read(filePath, ArtKind.Biome, CvgJsonContext.Default.CvgBiomeBlueprintDto);
        if (string.IsNullOrWhiteSpace(dto.DisplayName))
        {
            throw new InvalidDataException($"Biome '{dto.Id}' must define a non-empty displayName in {filePath}");
        }

        CompiledVectorShape[][] variants = Details(dto, filePath);
        return new CompiledBiomeArt(
            dto.BiomeId,
            dto.Id,
            dto.DisplayName,
            Colour(dto.GroundColor, dto),
            Colour(dto.MinimapColor, dto),
            Colour(dto.CliffBase, dto),
            Colour(dto.CliffStrata, dto),
            Colour(dto.CliffShadow, dto),
            dto.DetailChancePercent,
            variants,
            BiomeSurfaceCompiler.Compile(dto, filePath),
            BiomeDecalCompiler.Compile(dto, filePath));
    }

    private static ColorRgba Colour(string value, CvgBiomeBlueprintDto dto) => CvgGeometryParser.ParseColor(value, dto.Palette);

    private static CompiledVectorShape[][] Details(CvgBiomeBlueprintDto dto, string filePath)
    {
        if (dto.DetailVariants.Count == 0)
        {
            throw new InvalidDataException($"Biome '{dto.Id}' must define detailVariants in {filePath}");
        }

        CompiledVectorShape[][] variants = new CompiledVectorShape[dto.DetailVariants.Count][];
        for (int v = 0; v < variants.Length; v++)
        {
            CvgBiomeDetailVariantDto variant = dto.DetailVariants[v];
            if (variant.Shapes.Count == 0)
            {
                throw new InvalidDataException($"Biome '{dto.Id}' detailVariant[{v}] has no shapes in {filePath}");
            }

            variants[v] = CvgGeometryParser.CompileShapes(variant.Shapes, dto.Palette, filePath);
        }

        return variants;
    }
}
