// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Blueprints;

namespace Carbon.Desktop.VectorArt.Compilation.World;

/// <summary>Compiles the art of a structure and refuses one that cannot be drawn.</summary>
internal static class StructureArtCompiler
{
    private const int LargestSide = 7;
    private const int MostTraces = 12;
    private const int MostTones = 3;
    private const float Tile = 32f; // the units a tile is authored in

    public static CompiledStructureArt Compile(string filePath)
    {
        CvgStructureBlueprintDto dto = ArtDocument.Read(filePath, ArtKind.Structure, CvgJsonContext.Default.CvgStructureBlueprintDto);
        if (dto.Shapes.Count == 0)
        {
            throw new InvalidDataException($"Structure '{dto.Id}' must define non-empty shapes in {filePath}");
        }

        CompiledVectorShape[] shapes = CvgGeometryParser.CompileShapes(dto.Shapes, dto.Palette, filePath);
        CompiledVectorShape[] openShapes = dto.OpenShapes.Count > 0
            ? CvgGeometryParser.CompileShapes(dto.OpenShapes, dto.Palette, filePath)
            : [];
        (int width, int height) = Footprint(dto, filePath);
        int facings = Math.Sign(dto.NorthShapes.Count) + Math.Sign(dto.EastShapes.Count) + Math.Sign(dto.WestShapes.Count);
        if (facings is not (0 or 3))
        {
            throw new InvalidDataException($"Structure '{dto.Id}' must draw north, east and west, or none of them, in {filePath}");
        }

        return new CompiledStructureArt(dto.StructureType, dto.Id, dto.DisplayName, shapes, openShapes, width, height)
        {
            NorthShapes = Facing(dto.NorthShapes, dto, filePath),
            EastShapes = Facing(dto.EastShapes, dto, filePath),
            WestShapes = Facing(dto.WestShapes, dto, filePath),
            Traces = Traces(dto, width, height, filePath),
            CoverShapes = Facing(dto.CoverShapes, dto, filePath),
        };
    }

    // Two tones of the floor and one of the work, in flat rectangles no further out than one tile.
    private static CompiledVectorShape[] Traces(CvgStructureBlueprintDto dto, int width, int height, string filePath)
    {
        CompiledVectorShape[] traces = Facing(dto.Traces, dto, filePath);
        HashSet<uint> tones = [];
        foreach (CompiledVectorShape trace in traces)
        {
            _ = tones.Add(trace.Color.PackedValue);
            if (trace.Kind != VectorShapeKind.Rect || trace.Shade != 0f || trace.HasOutline
                || trace.P0.X < -Tile || trace.P0.Y < -Tile
                || trace.P0.X + trace.P1.X > Tile * (width + 1) || trace.P0.Y + trace.P1.Y > Tile * (height + 1))
            {
                throw new InvalidDataException(
                    $"Structure '{dto.Id}' traces may only be flat rectangles with shade 0, within one tile of it, in {filePath}");
            }
        }

        return traces.Length <= MostTraces && tones.Count <= MostTones
            ? traces
            : throw new InvalidDataException(
                $"Structure '{dto.Id}' may leave at most {MostTraces} traces in {MostTones} tones, in {filePath}");
    }

    private static CompiledVectorShape[] Facing(List<CvgShapeDto> shapes, CvgStructureBlueprintDto dto, string filePath) =>
        shapes.Count > 0 ? CvgGeometryParser.CompileShapes(shapes, dto.Palette, filePath) : [];

    // A file that states no size of two sides stands on one tile.
    private static (int Width, int Height) Footprint(CvgStructureBlueprintDto dto, string filePath)
    {
        List<int> size = dto.Size;
        (int width, int height) = size.Count == 2 ? (size[0], size[1]) : (1, 1);
        return width is >= 1 and <= LargestSide && height is >= 1 and <= LargestSide
            ? (width, height)
            : throw new InvalidDataException($"Structure '{dto.Id}' size must be [1..{LargestSide}, 1..{LargestSide}] in {filePath}");
    }
}
