// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Topography;
using static Carbon.Desktop.Rendering.World.Terrain.ChunkTerrainRenderer;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>What a <see cref="CliffBaker"/> reads around the tile it bakes, in chunk-local tile coordinates.</summary>
internal interface ICliffSurroundings
{
    /// <summary>The tile at (<paramref name="lx"/>, <paramref name="ly"/>), which may lie in a neighbour chunk.</summary>
    ref readonly MapTile TileAt(int lx, int ly);

    /// <summary>The ground colour of a tile corner as <paramref name="tile"/> sees it.</summary>
    ColorRgba CornerColorAt(int cx, int cy, in MapTile tile, IVectorArtLibrary? art);
}

/// <summary>Bakes the drop faces, ledge sides, foot shade and waterfalls of elevated tiles into the chunk mesh.</summary>
internal sealed class CliffBaker
{
    private readonly ICliffSurroundings _around;
    private readonly List<WaterfallEdge> _waterfalls;

    /// <summary>Initializes a new instance of the <see cref="CliffBaker"/> class.</summary>
    /// <param name="around">The tiles being baked.</param>
    /// <param name="waterfalls">Receives the waterfall edges found.</param>
    public CliffBaker(ICliffSurroundings around, List<WaterfallEdge> waterfalls)
    {
        _around = around;
        _waterfalls = waterfalls;
    }

    private (ColorRgba rockBase, ColorRgba rockStrata, ColorRgba rockHighlight, ColorRgba rockShadow) GetCliffPalette(
        BiomeKind biome,
        IVectorArtLibrary? art)
    {
        if (art is not null && art.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt))
        {
            return (biomeArt.CliffBase, biomeArt.CliffStrata, biomeArt.CliffHighlight, biomeArt.CliffShadow);
        }

        return biome switch
        {
            BiomeKind.RedMesa => (
                new ColorRgba(160, 80, 56, 255),
                new ColorRgba(135, 65, 44, 255),
                new ColorRgba(215, 125, 88, 230),
                new ColorRgba(95, 42, 28, 255)
            ),
            BiomeKind.FrozenTundra => (
                new ColorRgba(125, 140, 155, 255),
                new ColorRgba(105, 120, 135, 255),
                new ColorRgba(220, 232, 245, 240),
                new ColorRgba(75, 90, 105, 255)
            ),
            BiomeKind.AlpinePeaks => (
                new ColorRgba(165, 180, 198, 255),
                new ColorRgba(135, 150, 168, 255),
                new ColorRgba(240, 248, 255, 250),
                new ColorRgba(95, 110, 128, 255)
            ),
            BiomeKind.DuneDesert => (
                new ColorRgba(180, 128, 70, 255),
                new ColorRgba(155, 105, 55, 255),
                new ColorRgba(225, 168, 95, 230),
                new ColorRgba(115, 75, 35, 255)
            ),
            BiomeKind.Savanna => (
                new ColorRgba(175, 135, 80, 255),
                new ColorRgba(145, 110, 60, 255),
                new ColorRgba(220, 180, 120, 230),
                new ColorRgba(110, 80, 40, 255)
            ),
            BiomeKind.VolcanicAshland => (
                new ColorRgba(45, 44, 50, 255),
                new ColorRgba(34, 33, 38, 255),
                new ColorRgba(105, 105, 115, 230),
                new ColorRgba(22, 21, 25, 255)
            ),
            BiomeKind.BlossomWoods => (
                new ColorRgba(85, 90, 88, 255),
                new ColorRgba(65, 72, 70, 255),
                new ColorRgba(210, 180, 195, 230),
                new ColorRgba(45, 50, 48, 255)
            ),
            BiomeKind.SkyAbyss => (
                new ColorRgba(203, 213, 225, 255),
                new ColorRgba(148, 163, 184, 255),
                new ColorRgba(248, 250, 252, 240),
                new ColorRgba(100, 116, 139, 255)
            ),
            BiomeKind.AncientForest or BiomeKind.LushPlains or BiomeKind.MistySwamp or BiomeKind.TropicalJungle or
            BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.BeachSand or BiomeKind.Cavern or _ => (
                new ColorRgba(70, 76, 82, 255),
                new ColorRgba(54, 59, 65, 255),
                new ColorRgba(165, 172, 180, 230),
                new ColorRgba(36, 40, 45, 255)
            )
        };
    }

    private const float CliffFaceHeight = TopographyRules.CliffFaceHeight;

    private const float CliffFootShade = 9f;

    private static readonly ColorRgba s_lip = new(255, 255, 240, 70);
    private static readonly ColorRgba s_footShade = new(0, 0, 0, 72);
    private static readonly ColorRgba s_footMid = new(0, 0, 0, 36);
    private static readonly ColorRgba s_noShade = new(0, 0, 0, 0);
    private static readonly ColorRgba s_foam = new(255, 255, 255, 235);
    private static readonly ColorRgba s_foamSoft = new(224, 242, 254, 170);
    private static readonly ColorRgba s_curtainTop = new(110, 205, 245, 235);
    private static readonly ColorRgba s_curtainBottom = new(40, 150, 210, 235);
    private static readonly ColorRgba s_streak = new(200, 236, 252, 220);

    // Quad as two triangles: a, b along the top edge, then the bottom edge offset by `drop`.
    private void AddSlantedBand(ChunkMeshBuilder builder, Vector2 a, Vector2 b, float top, float height, ColorRgba color)
    {
        Vector2 a0 = a + new Vector2(0f, top);
        Vector2 b0 = b + new Vector2(0f, top);
        Vector2 a1 = a0 + new Vector2(0f, height);
        Vector2 b1 = b0 + new Vector2(0f, height);
        builder.AddTriangle(a0, b0, b1, color);
        builder.AddTriangle(a0, b1, a1, color);
    }

    // Quad from the edge a-b offset by `top`, shaded from `upper` to `lower` down its `height`.
    private static void AddSlantedGradient(ChunkMeshBuilder builder, Vector2 a, Vector2 b, float top, float height, ColorRgba upper, ColorRgba lower)
    {
        Vector2 a0 = a + new Vector2(0f, top);
        Vector2 b0 = b + new Vector2(0f, top);
        Vector2 a1 = a0 + new Vector2(0f, height);
        Vector2 b1 = b0 + new Vector2(0f, height);
        builder.AddTriangle(a0, b0, b1, upper, upper, lower);
        builder.AddTriangle(a0, b1, a1, upper, lower, lower);
    }

    private static ColorRgba Mix(ColorRgba from, ColorRgba to, float t) => new(
        (byte)(from.R + ((to.R - from.R) * t)),
        (byte)(from.G + ((to.G - from.G) * t)),
        (byte)(from.B + ((to.B - from.B) * t)),
        from.A);

    /// <summary>
    /// Soft contact shade on a lower tile at the foot of the cliff straight north of it (the cliff's own tile cannot
    /// draw it: this tile's ground is baked after and would cover it).
    /// </summary>
    public void BakeFoot(ChunkMeshBuilder builder, int lx, int ly, float x, float y, in MapTile tile, float tileSize)
    {
        ref readonly MapTile north = ref _around.TileAt(lx, ly - 1);
        if (north.HeightLevel <= tile.HeightLevel || north.Biome == BiomeKind.ShallowWater || TerrainSurface.IsWater(tile.Biome))
        {
            return;
        }

        // A chamfered (diagonal) corner has no straight foot: a band here would draw a staircase along the slope.
        bool westLower = _around.TileAt(lx - 1, ly - 1).HeightLevel < north.HeightLevel;
        bool eastLower = _around.TileAt(lx + 1, ly - 1).HeightLevel < north.HeightLevel;
        if (westLower ^ eastLower)
        {
            return;
        }

        builder.AddGradientRectangle(new RectangleF(x, y, tileSize, CliffFootShade), s_footShade, s_footShade, s_noShade, s_noShade, s_footMid);
    }

    // A cliff face (rock) or a waterfall curtain hanging under the edge a-b (a-b may be slanted).
    private void AddFace(
        ChunkMeshBuilder builder, Vector2 a, Vector2 b, bool isWater, int wtx, int wty,
        ColorRgba rockBase, ColorRgba rockStrata, ColorRgba rockHighlight, ColorRgba rockShadow)
    {
        const float H = CliffFaceHeight;
        if (!isWater)
        {
            // The face darkens toward its foot; the lit lip sits on the upper ground, just above the edge.
            AddSlantedGradient(builder, a, b, 0f, H, rockBase, Mix(rockBase, rockShadow, 0.55f));
            this.AddSlantedBand(builder, a, b, -1.5f, 1.5f, s_lip);
            this.AddSlantedBand(builder, a, b, 0f, 2f, rockHighlight);
            this.AddSlantedBand(builder, a, b, 5f, 2.5f, rockStrata);
            this.AddSlantedBand(builder, a, b, 10f, 1.5f, rockStrata);
            this.AddSlantedBand(builder, a, b, H - 2f, 2f, rockShadow);
            return;
        }

        // Waterfall: lighter top half, deeper bottom half, a foaming lip, and falling streaks.
        _waterfalls.Add(new WaterfallEdge(a, b, (wtx * 73856093) ^ (wty * 19349663)));
        this.AddSlantedBand(builder, a, b, 0f, H * 0.5f, s_curtainTop);
        this.AddSlantedBand(builder, a, b, H * 0.5f, H * 0.5f, s_curtainBottom);
        Vector2 dir = b - a;
        uint h = (uint)((wtx * 73856093) ^ (wty * 19349663));
        for (int i = 0; i < 5; i++)
        {
            h = (h ^ (h >> 13)) * 0x5BD1E995;
            float t = ((i + 0.5f) / 5f) + (((((h >> 8) & 0xFF) / 255f) - 0.5f) * 0.12f);
            float w = 1.5f + ((h & 3) * 0.75f);
            Vector2 p = a + (dir * t);
            float len = H * (0.55f + (((h >> 16) & 0xFF) / 255f * 0.45f));
            builder.AddRectangle(new RectangleF(p.X - (w * 0.5f), p.Y + 2f, w, len), (i & 1) == 0 ? s_streak : s_foamSoft);
        }

        // Foam lip with small bubbles along the edge
        this.AddSlantedBand(builder, a, b, -1f, 3f, s_foam);
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = a + (dir * ((i + 0.5f) / 4f));
            builder.AddRectangle(new RectangleF(p.X - 2.5f, p.Y - 2.5f, 5f, 3f), s_foam);
        }
    }

    // Splash pool drawn on the lower tile right below a waterfall (the falling tile's own cell cannot draw
    // there: the next row of tiles is drawn after it and would cover the splash).
    public void BakeSplash(
        ChunkMeshBuilder builder, int lx, int ly, int wtx, int wty, float x, float y, in MapTile tile, float tileSize)
    {
        if (tile.Biome != BiomeKind.ShallowWater)
        {
            return;
        }

        ref readonly MapTile north = ref _around.TileAt(lx, ly - 1);
        if (north.Biome != BiomeKind.ShallowWater || north.HeightLevel <= tile.HeightLevel)
        {
            return;
        }

        // Scattered foam clumps rather than a full-width bar, so slanted falls do not leave a staircase.
        float s = tileSize;
        uint h = (uint)((wtx * 83492791) ^ (wty * 19349663));
        for (int i = 0; i < 4; i++)
        {
            h = (h ^ (h >> 13)) * 0x5BD1E995;
            float bx = x + 2f + ((h & 0xFF) / 255f * (s - 14f));
            float by = y + 1f + (((h >> 8) & 0xFF) / 255f * 8f);
            float w = 7f + ((h >> 16) & 7);
            builder.AddRectangle(new RectangleF(bx, by, w, 3f), s_foam);
            builder.AddRectangle(new RectangleF(bx + 1f, by + 3f, w - 2f, 2f), s_foamSoft);
        }
    }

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
        if (tile.HeightLevel == 0)
        {
            return;
        }

        CliffFaceMask mask = CliffAutotiler.ComputeCliffMask(
            tile.HeightLevel,
            _around.TileAt(lx, ly - 1).HeightLevel,
            _around.TileAt(lx + 1, ly).HeightLevel,
            _around.TileAt(lx, ly + 1).HeightLevel,
            _around.TileAt(lx - 1, ly).HeightLevel);

        if (mask == CliffFaceMask.None)
        {
            return;
        }

        float s = tileSize;
        (ColorRgba rockBase, ColorRgba rockStrata, ColorRgba rockHighlight, ColorRgba rockShadow) = this.GetCliffPalette(tile.Biome, art);
        ColorRgba dropShadow = new(0, 0, 0, 80);

        const float H = CliffFaceHeight;
        bool isWater = tile.Biome == BiomeKind.ShallowWater;
        bool south = (mask & CliffFaceMask.South) != 0;
        bool east = (mask & CliffFaceMask.East) != 0;
        bool west = (mask & CliffFaceMask.West) != 0;

        // Outer corners on a diagonal edge are chamfered: one slanted face replaces the south face and the
        // side face, and the lower ground fills the cut-away triangle. Only apply when the northern neighbour shares
        // this tile's height, so 1-tile-thin rims below a higher cliff never draw sawtooth triangles above their roof.
        if (south && (east ^ west) && _around.TileAt(lx, ly - 1).HeightLevel == tile.HeightLevel)
        {
            ref readonly MapTile below = ref _around.TileAt(lx, ly + 1);
            ColorRgba nw = _around.CornerColorAt(lx, ly, in below, art);
            ColorRgba ne = _around.CornerColorAt(lx + 1, ly, in below, art);
            ColorRgba se = _around.CornerColorAt(lx + 1, ly + 1, in below, art);
            ColorRgba sw = _around.CornerColorAt(lx, ly + 1, in below, art);
            if (east)
            {
                Vector2 a = new(x, y + s - H);
                Vector2 b = new(x + s, y - H);
                builder.AddTriangle(new Vector2(x + s, y), new Vector2(x + s, y + s), new Vector2(x, y + s), ne, se, sw);
                this.AddFace(builder, a, b, isWater, wtx, wty, rockBase, rockStrata, rockHighlight, rockShadow);
                if (!isWater)
                {
                    builder.AddTriangle(new Vector2(x, y + s), new Vector2(x + s, y), new Vector2(x + s, y + 6f), dropShadow);
                }
            }
            else
            {
                Vector2 a = new(x, y - H);
                Vector2 b = new(x + s, y + s - H);
                builder.AddTriangle(new Vector2(x, y), new Vector2(x + s, y + s), new Vector2(x, y + s), nw, se, sw);
                this.AddFace(builder, a, b, isWater, wtx, wty, rockBase, rockStrata, rockHighlight, rockShadow);
                if (!isWater)
                {
                    builder.AddTriangle(new Vector2(x, y), new Vector2(x + s, y + s), new Vector2(x, y + 6f), dropShadow);
                }
            }

            east = false;
            west = false;
            south = false;
        }

        // 1. South Face: the 2.5D wall (or waterfall curtain) facing the camera
        if (south)
        {
            this.AddFace(builder, new Vector2(x, y + s - H), new Vector2(x + s, y + s - H), isWater, wtx, wty, rockBase, rockStrata, rockHighlight, rockShadow);
        }

        // 2. North Face: Top edge drop shadow down onto northern tile
        if ((mask & CliffFaceMask.North) != 0)
        {
            builder.AddRectangle(new RectangleF(x, y, s, 2.5f), rockShadow);
            builder.AddRectangle(new RectangleF(x, y - 6f, s, 6f), dropShadow);
        }

        // 3. East / West faces: seen from above as narrow strips
        if (east)
        {
            if (isWater)
            {
                builder.AddRectangle(new RectangleF(x + s - 7f, y, 7f, s), s_curtainTop);
                builder.AddRectangle(new RectangleF(x + s - 3f, y, 3f, s), s_curtainBottom);
                builder.AddRectangle(new RectangleF(x + s - 8f, y, 2f, s), s_foam);
            }
            else
            {
                builder.AddRectangle(new RectangleF(x + s - 7f, y, 7f, s), rockBase);
                builder.AddRectangle(new RectangleF(x + s - 7f, y, 1.5f, s), rockHighlight);
                builder.AddRectangle(new RectangleF(x + s - 3f, y, 3f, s), rockShadow);
            }
        }

        if (west)
        {
            if (isWater)
            {
                builder.AddRectangle(new RectangleF(x, y, 7f, s), s_curtainTop);
                builder.AddRectangle(new RectangleF(x, y, 3f, s), s_curtainBottom);
                builder.AddRectangle(new RectangleF(x + 6f, y, 2f, s), s_foam);
            }
            else
            {
                builder.AddRectangle(new RectangleF(x, y, 7f, s), rockBase);
                builder.AddRectangle(new RectangleF(x + 5.5f, y, 1.5f, s), rockHighlight);
                builder.AddRectangle(new RectangleF(x, y, 2f, s), rockShadow);
            }
        }
    }
}
