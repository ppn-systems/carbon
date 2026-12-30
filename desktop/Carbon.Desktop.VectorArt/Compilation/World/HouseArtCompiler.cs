// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Blueprints;

namespace Carbon.Desktop.VectorArt.Compilation.World;

/// <summary>Compiles a thing of a house and refuses one that would not draw as one quad a shape, or not fit its place.</summary>
internal static class HouseArtCompiler
{
    /// <summary>The most rectangles one thing is drawn with.</summary>
    internal const int MostShapes = 14;

    public static CompiledHouseArt Compile(string filePath)
    {
        CvgHouseBlueprintDto dto = ArtDocument.Read(filePath, ArtKind.House, CvgJsonContext.Default.CvgHouseBlueprintDto);
        if (dto.Shapes.Count is 0 or > MostShapes)
        {
            throw new InvalidDataException($"House thing '{dto.Id}' must have 1..{MostShapes} shapes in {filePath}");
        }

        HouseThingPlace place = Word<HouseThingPlace>(dto.On, dto, filePath);
        HouseUses homes = HouseUses.None;
        foreach (string home in dto.Homes)
        {
            homes |= Word<HouseUses>(home, dto, filePath);
        }

        HouseWalls walls = HouseWalls.None;
        foreach (string wall in dto.Walls)
        {
            walls |= Word<HouseWalls>(wall, dto, filePath);
        }

        if (homes == HouseUses.None || walls == HouseWalls.None)
        {
            throw new InvalidDataException($"House thing '{dto.Id}' must name its homes and its walls in {filePath}");
        }

        CompiledVectorShape[] shapes = CvgGeometryParser.CompileShapes(dto.Shapes, dto.Palette, filePath);
        return new CompiledHouseArt(dto.Id, place, homes, walls, shapes, WidthOf(shapes, place, dto, filePath));
    }

    private static float WidthOf(CompiledVectorShape[] shapes, HouseThingPlace place, CvgHouseBlueprintDto dto, string filePath)
    {
        // A wall thing fits the front, a deck thing the box of a cluster.
        (float widest, float highest) = place == HouseThingPlace.Wall ? (48f, 30f) : (21f, 15f);
        float width = 0f;
        foreach (CompiledVectorShape shape in shapes)
        {
            if (shape.Kind != VectorShapeKind.Rect || shape.Shade != 0f || shape.HasOutline)
            {
                throw new InvalidDataException($"House thing '{dto.Id}' may only draw flat rectangles with shade 0 and no outline in {filePath}");
            }

            if (shape.P0.X < 0f || shape.P0.Y < 0f || shape.P0.X + shape.P1.X > widest || shape.P0.Y + shape.P1.Y > highest)
            {
                throw new InvalidDataException($"House thing '{dto.Id}' must stay within {widest} by {highest} in {filePath}");
            }

            width = MathF.Max(width, shape.P0.X + shape.P1.X);
        }

        return width;
    }

    private static T Word<T>(string word, CvgHouseBlueprintDto dto, string filePath)
        where T : struct, Enum
    {
        if (!Enum.TryParse(word, ignoreCase: true, out T value) || !Enum.IsDefined(value) || char.IsAsciiDigit(word[0]))
        {
            throw new InvalidDataException($"House thing '{dto.Id}' does not know the word '{word}' in {filePath}");
        }

        return value;
    }
}
