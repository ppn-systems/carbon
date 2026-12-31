// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Desktop.VectorArt.Dtos.Biomes;

namespace Carbon.Desktop.VectorArt.Compilation.World;

/// <summary>Compiles the <c>decals</c> of a biome file, layer by layer.</summary>
internal static class BiomeDecalCompiler
{
    private const int MostPerTile = 8;

    public static BiomeDecalLayer[] Compile(CvgBiomeBlueprintDto dto, string filePath)
    {
        if (dto.Decals.Count == 0)
        {
            return BiomeDecalLayer.None;
        }

        BiomeDecalLayer[] layers = new BiomeDecalLayer[dto.Decals.Count];
        for (int l = 0; l < layers.Length; l++)
        {
            layers[l] = Layer(dto, dto.Decals[l], filePath);
        }

        return layers;
    }

    private static BiomeDecalLayer Layer(CvgBiomeBlueprintDto dto, CvgBiomeDecalLayerDto layer, string filePath)
    {
        if (layer.Variants.Count == 0)
        {
            throw Refused(dto, layer, "has no variants", filePath);
        }

        if (!Enum.TryParse(layer.Placement, ignoreCase: true, out BiomeDecalPlacement placement) || !Enum.IsDefined(placement))
        {
            throw Refused(dto, layer, $"has unknown placement '{layer.Placement}'", filePath);
        }

        if (!Enum.TryParse(layer.Field, ignoreCase: true, out BiomeDecalField field) || !Enum.IsDefined(field))
        {
            throw Refused(dto, layer, $"has unknown field '{layer.Field}'", filePath);
        }

        BiomeDecalVariant[] variants = new BiomeDecalVariant[layer.Variants.Count];
        for (int v = 0; v < variants.Length; v++)
        {
            if (layer.Variants[v].Shapes.Count == 0)
            {
                throw Refused(dto, layer, $"variant {v} has no shapes", filePath);
            }

            variants[v] = BiomeDecalLayer.Measure(CvgGeometryParser.CompileShapes(layer.Variants[v].Shapes, dto.Palette, filePath));
        }

        return new BiomeDecalLayer(
            layer.Id,
            Math.Clamp(layer.Chance, 0f, 1f),
            Math.Clamp(layer.MaxCount, 1, MostPerTile),
            placement,
            layer.Jitter,
            variants,
            field);
    }

    private static Exception Refused(CvgBiomeBlueprintDto dto, CvgBiomeDecalLayerDto layer, string fault, string filePath) =>
        new InvalidDataException($"Biome '{dto.Id}' decal layer '{layer.Id}' {fault} in {filePath}");
}
