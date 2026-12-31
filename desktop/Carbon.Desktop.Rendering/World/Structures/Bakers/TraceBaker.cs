// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures.Bakers;

/// <summary>
/// Bakes the traces of work on the ground of one tile: what the things within one tile of it left there, cut to the
/// tile's own square, so that neither chunk borders nor the order of baking show. None lies on water, none is left
/// through a wall from under a roof into the open or back, and what does not stand leaves none.
/// </summary>
internal static class TraceBaker
{
    private const float Authored = 32f; // the units a tile is authored in

    /// <summary>
    /// Marks in <paramref name="beside"/>, row by row, the tiles of the square of <paramref name="size"/> tiles from
    /// (<paramref name="left"/>, <paramref name="top"/>) that have a piece leaving traces within one tile, so that only
    /// those are asked for theirs.
    /// </summary>
    public static void Find(ChunkWorld2D world, int left, int top, int size, IVectorArtLibrary? art, Span<bool> beside)
    {
        beside.Clear();
        for (int y = -1; art is not null && y <= size; y++)
        {
            for (int x = -1; x <= size; x++)
            {
                if (!TryGetLeaver(world, left + x, top + y, art, out _, out _))
                {
                    continue;
                }

                for (int ty = Math.Max(0, y - 1); ty <= Math.Min(size - 1, y + 1); ty++)
                {
                    for (int tx = Math.Max(0, x - 1); tx <= Math.Min(size - 1, x + 1); tx++)
                    {
                        beside[(ty * size) + tx] = true;
                    }
                }
            }
        }
    }

    /// <summary>Bakes the traces on one tile.</summary>
    public static void Bake(
        ChunkMeshBuilder builder, int wtx, int wty, float x, float y, ChunkWorld2D world, float tileSize, IVectorArtLibrary? art)
    {
        if (art is null)
        {
            return;
        }

        // A thing over several tiles is met once for each of them that lies beside this one.
        Span<(int X, int Y)> seen = stackalloc (int, int)[9];
        int count = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (!TryGetLeaver(world, wtx + dx, wty + dy, art, out StructureTile stands, out CompiledStructureArt? piece))
                {
                    continue;
                }

                bool hasRecord = world.Records.TryGetRecord(wtx + dx, wty + dy, out StructureRecord record);
                (int X, int Y) anchor = hasRecord ? (wtx + dx - record.AnchorOffsetX, wty + dy - record.AnchorOffsetY) : (wtx + dx, wty + dy);
                if (seen[..count].Contains(anchor)
                    || world.Buildings.Roofs.IsRoofedAt(anchor.X, anchor.Y) != world.Buildings.Roofs.IsRoofedAt(wtx, wty))
                {
                    continue;
                }

                if (count == 0 && IsOpenWater(world, wtx, wty))
                {
                    return;
                }

                seen[count++] = anchor;
                // Marks lie flat, so they turn with the piece whether its drawing does or has one for each facing.
                int turns = hasRecord ? (int)record.Rotation & 3 : 0;
                Leave(builder, piece, turns, anchor.X - wtx, anchor.Y - wty, new RectangleF(x, y, tileSize, tileSize));
            }
        }
    }

    // A piece that stands, whole, and whose art says what it leaves.
    private static bool TryGetLeaver(
        ChunkWorld2D world, int tx, int ty, IVectorArtLibrary art, out StructureTile stands, [NotNullWhen(true)] out CompiledStructureArt? piece)
    {
        piece = null;
        return world.Buildings.TryGetStructure(tx, ty, out stands)
            && !stands.IsDestroyed && StructureNeighbours.Stands(stands)
            && art.TryGetStructure((byte)stands.Type, out piece) && piece.Traces.Length > 0;
    }

    // The marks of one piece whose anchor lies (tx, ty) tiles from the tile, as far as they fall on it.
    private static void Leave(ChunkMeshBuilder builder, CompiledStructureArt piece, int turns, int tx, int ty, RectangleF tile)
    {
        float scale = tile.Width / Authored;
        foreach (CompiledVectorShape mark in piece.Traces)
        {
            float x = mark.P0.X;
            float y = mark.P0.Y;
            float w = mark.P1.X;
            float h = mark.P1.Y;
            float across = piece.FootprintWidth * Authored;
            float down = piece.FootprintHeight * Authored;
            for (int turn = 0; turn < turns; turn++)
            {
                (x, y, w, h) = (down - y - h, x, h, w);
                (across, down) = (down, across);
            }

            float left = MathF.Max(tile.X, tile.X + (tx * tile.Width) + (x * scale));
            float top = MathF.Max(tile.Y, tile.Y + (ty * tile.Height) + (y * scale));
            float right = MathF.Min(tile.X + tile.Width, tile.X + (tx * tile.Width) + ((x + w) * scale));
            float bottom = MathF.Min(tile.Y + tile.Height, tile.Y + (ty * tile.Height) + ((y + h) * scale));
            if (right > left && bottom > top)
            {
                builder.AddRectangle(new RectangleF(left, top, right - left, bottom - top), mark.Color);
            }
        }
    }

    private static bool IsOpenWater(ChunkWorld2D world, int wtx, int wty) =>
        WaterWading.IsWater(world.Ground.PeekTile(wtx, wty).Biome)
        && !(world.Buildings.TryGetStructure(wtx, wty, out StructureTile floor) && floor.Category == StructureCategory.Floor);
}
