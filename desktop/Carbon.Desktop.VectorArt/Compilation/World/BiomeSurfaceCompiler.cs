// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Desktop.VectorArt.Dtos.Biomes;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compilation.World;

/// <summary>Compiles the <c>surface</c> block of a biome file: how its bare ground varies in colour.</summary>
internal static class BiomeSurfaceCompiler
{
    /// <summary>Returns the style, or <see langword="null"/> when the file declares none.</summary>
    public static BiomeSurfaceStyle? Compile(CvgBiomeBlueprintDto dto, string filePath)
    {
        if (dto.Surface is not { } surface)
        {
            return null;
        }

        if (!Enum.TryParse(surface.Pattern, ignoreCase: true, out BiomeSurfacePattern pattern) || !Enum.IsDefined(pattern))
        {
            throw new InvalidDataException($"Biome '{dto.Id}' has unknown surface pattern '{surface.Pattern}' in {filePath}");
        }

        if (surface.Colors.Count == 0)
        {
            throw new InvalidDataException($"Biome '{dto.Id}' surface must define at least one colour in {filePath}");
        }

        Vector3[] colors = new Vector3[surface.Colors.Count];
        for (int i = 0; i < colors.Length; i++)
        {
            colors[i] = ToVector(CvgGeometryParser.ParseColor(surface.Colors[i], dto.Palette));
        }

        Vector3 accent = surface.Accent is { Length: > 0 } a
            ? ToVector(CvgGeometryParser.ParseColor(a, dto.Palette))
            : colors[0] * 0.8f;
        return new BiomeSurfaceStyle(
            pattern,
            colors,
            accent,
            surface.Scale > 0f ? surface.Scale : 1f,
            Math.Clamp(surface.Variation, 0f, 0.5f),
            Math.Clamp(surface.Grain, 0f, 0.5f));
    }

    private static Vector3 ToVector(ColorRgba c) => new(c.R, c.G, c.B);
}
