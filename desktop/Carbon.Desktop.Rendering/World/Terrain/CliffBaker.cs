// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Terrain.Cliffs;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Data;
using Carbon.Maps.Biomes;
using Carbon.Maps.Topography;
using static Carbon.Desktop.Rendering.World.Terrain.ChunkTerrainRenderer;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// Composes the drop faces, ledge sides, foot shade and waterfalls of elevated tiles from the cliff painters, for the
/// chunk mesh.
/// </summary>
internal sealed class CliffBaker
{
    /// <summary>What a <see cref="CliffBaker"/> reads around the tile it bakes, in chunk-local tile coordinates.</summary>
    internal interface ISurroundings
    {
        /// <summary>The tile at (<paramref name="lx"/>, <paramref name="ly"/>), which may lie in a neighbour chunk.</summary>
        ref readonly MapTile TileAt(int lx, int ly);

        /// <summary>The ground colour of a tile corner as <paramref name="tile"/> sees it.</summary>
        ColorRgba CornerColorAt(int cx, int cy, in MapTile tile, IVectorArtLibrary? art);
    }

    private const float FaceHeight = TopographyRules.CliffFaceHeight;

    private static readonly ColorRgba s_dropShade = SunShadow.Shade(80);

    private readonly ISurroundings _around;
    private readonly List<WaterfallEdge> _waterfalls;

    /// <summary>Initializes a new instance of the <see cref="CliffBaker"/> class.</summary>
    /// <param name="around">The tiles being baked.</param>
    /// <param name="waterfalls">Receives the waterfall edges found.</param>
    public CliffBaker(ISurroundings around, List<WaterfallEdge> waterfalls)
    {
        _around = around;
        _waterfalls = waterfalls;
    }

    /// <summary>Bakes the shade and stones at the foot of the ledge north of a tile.</summary>
    public void BakeFoot(ChunkMeshBuilder builder, int lx, int ly, int wtx, int wty, float x, float y, in MapTile tile, float tileSize, IVectorArtLibrary? art) =>
        CliffFootPainter.Bake(_around, builder, lx, ly, wtx, wty, x, y, in tile, tileSize, art);

    /// <summary>Bakes the splash below a waterfall.</summary>
    public void BakeSplash(ChunkMeshBuilder builder, int lx, int ly, int wtx, int wty, float x, float y, in MapTile tile, float tileSize) =>
        WaterfallPainter.Splash(_around, builder, lx, ly, wtx, wty, x, y, in tile, tileSize);

    /// <summary>Bakes the drop faces and sides of an elevated tile.</summary>
    public void BakeFaces(
        ChunkMeshBuilder builder,
        int lx,
        int ly,
        int wtx,
        int wty,
        float x,
        float y,
        in MapTile tile,
        float tileSize,
        IVectorArtLibrary? art)
    {
        this.CornerFromWest(builder, lx, ly, x, y, in tile, tileSize, art);
        if (tile.HeightLevel == 0)
        {
            return;
        }

        byte height = tile.HeightLevel;
        CliffFaceMask mask = CliffAutotiler.ComputeCliffMask(
            height,
            _around.TileAt(lx, ly - 1).HeightLevel,
            _around.TileAt(lx + 1, ly).HeightLevel,
            _around.TileAt(lx, ly + 1).HeightLevel,
            _around.TileAt(lx - 1, ly).HeightLevel);

        if (mask == CliffFaceMask.None)
        {
            return;
        }

        float s = tileSize;
        CliffRock rock = CliffRock.For(tile.Biome, art);
        bool isWater = tile.Biome == BiomeKind.ShallowWater;
        bool south = (mask & CliffFaceMask.South) != 0;
        bool east = (mask & CliffFaceMask.East) != 0;
        bool west = (mask & CliffFaceMask.West) != 0;
        ColorRgba ground = _around.CornerColorAt(lx, ly + 1, in tile, art);

        // A face that turns into a side standing one tile down and across would only touch it at a point: close the corner.
        // (The mirrored corner lies in the eastern tile, which is baked later: that tile draws it, BakeCornerFromWest.)
        if (south && !isWater && !west && CliffShape.HasStraightSide(_around, lx - 1, ly + 1, height, across: 1))
        {
            CliffSidePainter.Corner(_around, builder, lx - 1, ly + 1, x, y + s, isEast: true, art);
        }

        // Outer corners on a diagonal edge are chamfered: one slanted face replaces the south face and the
        // side face, and the lower ground fills the cut-away triangle. Only apply when the northern neighbour shares
        // this tile's height, so 1-tile-thin rims below a higher cliff never draw sawtooth triangles above their roof.
        if (CliffShape.IsChamfered(_around, lx, ly))
        {
            CliffSlopePainter.Paint(
                _around, builder, _waterfalls, lx, ly, wtx, wty, x, y, height, east, s, in rock, ground, isWater, art);
            return;
        }

        // 1. South face: the 2.5D wall (or waterfall curtain) facing the camera.
        if (south)
        {
            CliffFace.Add(builder, _waterfalls, new Vector2(x, y + s - FaceHeight), new Vector2(x + s, y + s - FaceHeight), isWater, wtx, wty, in rock, ground);
        }

        // 2. North face: top edge drop shadow down onto the northern tile.
        if ((mask & CliffFaceMask.North) != 0)
        {
            if (isWater)
            {
                builder.AddRectangle(new RectangleF(x, y, s, 2.5f), WaterfallPainter.Deep);
                builder.AddRectangle(new RectangleF(x, y - 6f, s, 6f), s_dropShade);
            }
            else
            {
                builder.AddRectangle(new RectangleF(x, y - ArtPixels.Size, s, ArtPixels.Size), rock.Seam);
                builder.AddRectangle(new RectangleF(x, y - (4f * ArtPixels.Size), s, 3f * ArtPixels.Size), s_dropShade);
                CliffLipPainter.North(builder, x, y, s, wty, ground);
            }
        }

        // 3. East and west sides, seen from above; under a south face they stop where it starts.
        float sideHeight = south ? s - FaceHeight : s;
        if (east)
        {
            if (isWater)
            {
                WaterfallPainter.Side(builder, x, y, s, east: true);
            }
            else
            {
                CliffSidePainter.Side(builder, wtx, x + s, y, sideHeight, isEast: true, rock, ground);
            }
        }

        if (west)
        {
            if (isWater)
            {
                WaterfallPainter.Side(builder, x, y, s, east: false);
            }
            else
            {
                CliffSidePainter.Side(builder, wtx, x, y, sideHeight, isEast: false, rock, ground);
            }
        }

        // 4. Where a side meets the south face, one corner stone holds them together.
        if (south && !isWater)
        {
            if (east)
            {
                CliffSidePainter.CornerStone(builder, x + s, y + s - FaceHeight, FaceHeight, isEast: true, in rock);
            }

            if (west)
            {
                CliffSidePainter.CornerStone(builder, x, y + s - FaceHeight, FaceHeight, isEast: false, in rock);
            }
        }
    }

    // The corner of a side of the western neighbour that lies in this tile, which is baked later than that one.
    private void CornerFromWest(ChunkMeshBuilder builder, int lx, int ly, float x, float y, in MapTile tile, float s, IVectorArtLibrary? art)
    {
        ref readonly MapTile westTile = ref _around.TileAt(lx - 1, ly);
        byte height = westTile.HeightLevel;
        if (height == 0 || westTile.Biome == BiomeKind.ShallowWater || tile.HeightLevel < height ||
            _around.TileAt(lx - 1, ly + 1).HeightLevel >= height || !CliffShape.HasStraightSide(_around, lx, ly + 1, height, across: -1))
        {
            return;
        }

        CliffSidePainter.Corner(_around, builder, lx, ly + 1, x, y + s, isEast: false, art);
    }
}
