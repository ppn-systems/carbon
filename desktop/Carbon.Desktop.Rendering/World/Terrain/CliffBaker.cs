// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Topography;
using static Carbon.Desktop.Rendering.World.Terrain.ChunkTerrainRenderer;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>Bakes the drop faces, ledge sides, foot shade and waterfalls of elevated tiles into the chunk mesh.</summary>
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

    /// <summary>UI: width of a ledge side seen from above, before its inner edge is jagged.</summary>
    internal const float SideWidth = 11f;

    private const int ColumnPitch = 13;
    private const float FootShadeNear = 6f;
    private const float FootShadeFar = 6f;

    // Soil-coloured blueprint cliffs read as timber: pull the face most of the way towards stone.
    private const float StoneInTheRock = 0.6f;

    private static readonly ColorRgba s_footNear = SunShadow.Shade(90);
    private static readonly ColorRgba s_footFar = SunShadow.Shade(40);
    private static readonly ColorRgba s_foam = new(255, 255, 255, 235);
    private static readonly ColorRgba s_foamSoft = new(224, 242, 254, 170);
    private static readonly ColorRgba s_curtainTop = new(110, 205, 245, 235);
    private static readonly ColorRgba s_curtainBottom = new(40, 150, 210, 235);
    private static readonly ColorRgba s_streak = new(200, 236, 252, 220);
    private static readonly ColorRgba s_dropShade = SunShadow.Shade(80);

    // Without art every ledge is the same neutral stone; with art the biome blueprint colours it.
    private static readonly CliffRock s_stone = CliffRock.From(
        new ColorRgba(116, 120, 130, 255), new ColorRgba(62, 66, 78, 255), new ColorRgba(172, 178, 188, 255));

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

    private static CliffRock RockFor(BiomeKind biome, IVectorArtLibrary? art) =>
        art is not null && art.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt)
            ? CliffRock.From(Mix(biomeArt.CliffBase, s_stone.Base, StoneInTheRock), biomeArt.CliffShadow, biomeArt.CliffHighlight)
            : s_stone;

    private static ColorRgba Mix(ColorRgba from, ColorRgba to, float t) => new(
        (byte)(from.R + ((to.R - from.R) * t)),
        (byte)(from.G + ((to.G - from.G) * t)),
        (byte)(from.B + ((to.B - from.B) * t)),
        from.A);

    private static ColorRgba Scale(ColorRgba c, float by) => new(
        (byte)Math.Min(255f, c.R * by), (byte)Math.Min(255f, c.G * by), (byte)Math.Min(255f, c.B * by), c.A);

    private static uint Hash(int x, int y, uint salt)
    {
        unchecked
        {
            uint h = ((uint)x * 0x9E3779B1u) ^ ((uint)y * 0x85EBCA77u) ^ (salt * 0x27D4EB2Fu);
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            return h ^ (h >> 13);
        }
    }

    // Rock columns lie on a grid of the world, so they run across tiles: column k starts here, 8 to 18 units wide.
    private static float ColumnStart(int k, int line, uint salt) => (k * ColumnPitch) + (int)(Hash(k, line, salt) % 6u) - 2;

    // Neighbours differ by 6 to 10 % in value.
    private static float ColumnValue(int k, int line, uint salt) =>
        ((k & 1) == 0 ? 1.03f : 0.95f) + (Hash(k, line, salt + 1u) % 3u * 0.005f);

    // A dark seam opens only every second or third column.
    private static bool HasSeam(int k) => (((k % 5) + 5) % 5) is 0 or 2;

    // A quad between the edge a-b (from fraction t0 to t1 of it), offset down by `top`, `height` tall.
    private static void Slab(ChunkMeshBuilder builder, Vector2 a, Vector2 b, float t0, float t1, float top, float height, ColorRgba color)
    {
        Vector2 p0 = Vector2.Lerp(a, b, t0) + new Vector2(0f, top);
        Vector2 p1 = Vector2.Lerp(a, b, t1) + new Vector2(0f, top);
        Vector2 down = new(0f, height);
        builder.AddTriangle(p0, p1, p1 + down, color);
        builder.AddTriangle(p0, p1 + down, p0 + down, color);
    }

    /// <summary>
    /// Stepped shade and fallen stones on a lower tile at the foot of the ledge straight north of it (the ledge's own
    /// tile cannot draw them: this tile's ground is baked after and would cover them).
    /// </summary>
    public void BakeFoot(ChunkMeshBuilder builder, int lx, int ly, int wtx, int wty, float x, float y, in MapTile tile, float tileSize, IVectorArtLibrary? art)
    {
        ref readonly MapTile north = ref _around.TileAt(lx, ly - 1);
        if (north.HeightLevel <= tile.HeightLevel || north.Biome == BiomeKind.ShallowWater || TerrainSurface.IsWater(tile.Biome))
        {
            return;
        }

        // A chamfered (diagonal) corner has no straight foot: its face draws its own.
        if (this.IsChamfered(lx, ly - 1))
        {
            return;
        }

        builder.AddRectangle(new RectangleF(x, y, tileSize, FootShadeNear), s_footNear);
        builder.AddRectangle(new RectangleF(x, y + FootShadeNear, tileSize, FootShadeFar), s_footFar);

        CliffRock rock = RockFor(north.Biome, art);
        uint h = Hash(wtx, wty, 11);
        int stones = 2 + (int)(h % 2u);
        float slot = tileSize / stones;
        for (int i = 0; i < stones; i++)
        {
            uint sh = Hash(wtx, wty, 20u + (uint)i);
            float sx = x + (i * slot) + (int)(sh % (uint)(slot - 5f));
            BakeStone(builder, sx, y + 1f + (int)((sh >> 8) % 4u), in rock);
        }
    }

    private static void BakeStone(ChunkMeshBuilder builder, float x, float y, in CliffRock rock)
    {
        builder.AddRectangle(new RectangleF(x - 1f, y + 1f, 6f, 3f), s_dropShade);
        builder.AddRectangle(new RectangleF(x, y, 4f, 3f), rock.Base);
        builder.AddRectangle(new RectangleF(x, y, 3f, 1f), rock.Lit);
    }

    // Whether the drop of (lx, ly) is one slanted face: an outer corner of a ledge that goes on to the north.
    private bool IsChamfered(int lx, int ly)
    {
        byte own = _around.TileAt(lx, ly).HeightLevel;
        return _around.TileAt(lx, ly + 1).HeightLevel < own &&
               (_around.TileAt(lx + 1, ly).HeightLevel < own) != (_around.TileAt(lx - 1, ly).HeightLevel < own) &&
               _around.TileAt(lx, ly - 1).HeightLevel == own;
    }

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
        this.BakeCornerFromWest(builder, lx, ly, wtx, wty, x, y, in tile, tileSize, art);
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
        CliffRock rock = RockFor(tile.Biome, art);
        bool isWater = tile.Biome == BiomeKind.ShallowWater;
        bool south = (mask & CliffFaceMask.South) != 0;
        bool east = (mask & CliffFaceMask.East) != 0;
        bool west = (mask & CliffFaceMask.West) != 0;
        ColorRgba ground = _around.CornerColorAt(lx, ly + 1, in tile, art);

        // A face that turns into a side standing one tile down and across would only touch it at a point: close the corner.
        // (The mirrored corner lies in the eastern tile, which is baked later: that tile draws it, BakeCornerFromWest.)
        if (south && !isWater && !west && this.HasStraightSide(lx - 1, ly + 1, height, across: 1))
        {
            this.BakeCorner(builder, lx - 1, ly + 1, wtx - 1, wty + 1, x, y + s, isEast: true, art);
        }

        // Outer corners on a diagonal edge are chamfered: one slanted face replaces the south face and the
        // side face, and the lower ground fills the cut-away triangle. Only apply when the northern neighbour shares
        // this tile's height, so 1-tile-thin rims below a higher cliff never draw sawtooth triangles above their roof.
        if (this.IsChamfered(lx, ly))
        {
            ref readonly MapTile below = ref _around.TileAt(lx, ly + 1);
            ColorRgba nw = _around.CornerColorAt(lx, ly, in below, art);
            ColorRgba ne = _around.CornerColorAt(lx + 1, ly, in below, art);
            ColorRgba se = _around.CornerColorAt(lx + 1, ly + 1, in below, art);
            ColorRgba sw = _around.CornerColorAt(lx, ly + 1, in below, art);
            Vector2 a = east ? new(x, y + s - FaceHeight) : new(x, y - FaceHeight);
            Vector2 b = east ? new(x + s, y - FaceHeight) : new(x + s, y + s - FaceHeight);
            if (east)
            {
                builder.AddTriangle(new Vector2(x + s, y), new Vector2(x + s, y + s), new Vector2(x, y + s), ne, se, sw, TerrainShader.Ground);
            }
            else
            {
                builder.AddTriangle(new Vector2(x, y), new Vector2(x + s, y + s), new Vector2(x, y + s), nw, se, sw, TerrainShader.Ground);
            }

            if (!isWater)
            {
                Slab(builder, a, b, 0f, 1f, FaceHeight, FootShadeNear, s_footNear);
                Slab(builder, a, b, 0f, 1f, FaceHeight + FootShadeNear, FootShadeFar, s_footFar);
            }

            this.AddFace(builder, a, b, isWater, wtx, wty, in rock, ground);

            // Fallen stones along the foot of the slope, inside the cut-away triangle.
            if (!isWater)
            {
                for (int i = 0; i < 2; i++)
                {
                    uint sh = Hash(wtx, wty, 20u + (uint)i);
                    float t = 0.3f + (0.35f * i) + (sh % 4u / 32f);
                    Vector2 foot = Vector2.Lerp(a, b, t) + new Vector2(0f, FaceHeight + 1f);
                    BakeStone(builder, foot.X - 2f, MathF.Min(foot.Y, y + s - 4f), in rock);
                }
            }

            // The side of the tile above runs into the top of this slope: a block of rock carries it round.
            int across = east ? 1 : -1;
            if (!isWater && _around.TileAt(lx + across, ly - 1).HeightLevel < height)
            {
                this.BakeCorner(builder, lx, ly - 1, wtx, wty, east ? x + s : x, y, isEast: east, art);
            }

            return;
        }

        // 1. South face: the 2.5D wall (or waterfall curtain) facing the camera.
        if (south)
        {
            this.AddFace(builder, new Vector2(x, y + s - FaceHeight), new Vector2(x + s, y + s - FaceHeight), isWater, wtx, wty, in rock, ground);
        }

        // 2. North face: top edge drop shadow down onto the northern tile.
        if ((mask & CliffFaceMask.North) != 0)
        {
            builder.AddRectangle(new RectangleF(x, y, s, 2.5f), isWater ? s_curtainBottom : rock.Seam);
            builder.AddRectangle(new RectangleF(x, y - 6f, s, 6f), s_dropShade);
        }

        // 3. East and west sides, seen from above; under a south face they stop where it starts.
        float sideHeight = south ? s - FaceHeight : s;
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
                BakeSide(builder, wtx, wty * 32, x + s, y, sideHeight, isEast: true, rock);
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
                BakeSide(builder, wtx, wty * 32, x, y, sideHeight, isEast: false, rock);
            }
        }
    }

    // Whether (lx, ly) stands at least `height` tall and shows a ledge side towards `across` (-1 west, +1 east). A
    // chamfered tile has a slope instead, which starts where the face above ends and needs no corner.
    private bool HasStraightSide(int lx, int ly, byte height, int across)
    {
        byte own = _around.TileAt(lx, ly).HeightLevel;
        return own >= height && _around.TileAt(lx + across, ly).HeightLevel < own && !this.IsChamfered(lx, ly);
    }

    private void BakeCornerFromWest(ChunkMeshBuilder builder, int lx, int ly, int wtx, int wty, float x, float y, in MapTile tile, float s, IVectorArtLibrary? art)
    {
        ref readonly MapTile westTile = ref _around.TileAt(lx - 1, ly);
        byte height = westTile.HeightLevel;
        if (height == 0 || westTile.Biome == BiomeKind.ShallowWater || tile.HeightLevel < height ||
            _around.TileAt(lx - 1, ly + 1).HeightLevel >= height || !this.HasStraightSide(lx, ly + 1, height, across: -1))
        {
            return;
        }

        this.BakeCorner(builder, lx, ly + 1, wtx, wty + 1, x, y + s, isEast: false, art);
    }

    // Where a ledge turns, the side of the tile (lx, ly) runs on across the height of the face it meets: from the foot of
    // that face up, or down to it, `end` being the side of that span nearest the side's own tile.
    private void BakeCorner(ChunkMeshBuilder builder, int lx, int ly, int wtx, int wty, float edge, float end, bool isEast, IVectorArtLibrary? art)
    {
        BiomeKind biome = _around.TileAt(lx, ly).Biome;
        BakeSide(builder, wtx, (wty * 32) - (int)FaceHeight, edge, end - FaceHeight, FaceHeight, isEast, RockFor(biome, art));
    }

    // A ledge side seen from above: blocks of rock 8 to 18 units tall, their inner edge jagged. `edge` is the drop
    // itself and `from` the world row of its top: blocks lie on a world grid, so a strip drawn in pieces stays whole.
    // The west side faces the light, the east side is in shade.
    private static void BakeSide(ChunkMeshBuilder builder, int line, int from, float edge, float y, float height, bool isEast, in CliffRock rock)
    {
        uint salt = isEast ? 5u : 7u;
        float shade = isEast ? 0.9f : 1.06f;
        for (int k = (from / ColumnPitch) - 2; ColumnStart(k, line, salt) < from + height; k++)
        {
            float start = ColumnStart(k, line, salt) - from;
            float end = ColumnStart(k + 1, line, salt) - from;
            float top = y + MathF.Max(start, 0f);
            float bottom = y + MathF.Min(end, height);
            if (bottom <= top)
            {
                continue;
            }

            uint chip = Hash(k, line, salt + 2u);
            float width = SideWidth - (chip % 4u);
            float left = isEast ? edge - width : edge;
            ColorRgba body = Scale(rock.Base, shade * ColumnValue(k, line, salt));

            // Corners are knocked off where a block ends, not where the strip is cut at a tile.
            float head = start >= 0f ? MathF.Min(2f, bottom - top) : 0f;
            float foot = end <= height ? MathF.Min(2f, bottom - top - head) : 0f;
            float inset = isEast ? left + 2f : left;
            builder.AddRectangle(new RectangleF(left, top + head, width, bottom - top - head - foot), body);
            if (head > 0f)
            {
                builder.AddRectangle(new RectangleF(inset, top, width - 2f, head), body);
                builder.AddRectangle(new RectangleF(left + 2f + ((chip >> 4) % 3u), top + 1f, 2f + ((chip >> 6) % 3u), MathF.Min(2f, bottom - top - 1f)), Scale(rock.Lit, shade));
                if (HasSeam(k))
                {
                    builder.AddRectangle(new RectangleF(left, top - 1f, width, 1.5f), rock.Seam);
                }
            }

            if (foot > 0f)
            {
                builder.AddRectangle(new RectangleF(inset, bottom - foot, width - 2f, foot), Mix(body, rock.Seam, 0.45f));
            }

            // A broken ledge part way down the block.
            float at = y + start + 3f + ((chip >> 9) % 6u);
            if (at >= top && at + 2f < bottom)
            {
                builder.AddRectangle(new RectangleF(left + ((chip >> 12) % 5u), at, 3f + ((chip >> 15) % 4u), 1f), rock.Seam);
            }

            // Grass of the upper ground creeps over the inner edge here and there, along the side and never across it.
            float tuft = MathF.Min(4f + ((chip >> 20) % 4u), bottom - top - 2f);
            if (chip % 3u == 0u && start >= 0f && tuft > 0f)
            {
                builder.AddRectangle(new RectangleF(isEast ? left - 1f : left + width - 2f, top + 2f, 2f, tuft), rock.TuftLit);
            }
        }

        builder.AddRectangle(new RectangleF(isEast ? edge - 2f : edge, y, 2f, height), isEast ? rock.Seam : rock.Lit);
    }

    // A cliff face (rock) or a waterfall curtain hanging under the edge a-b (a-b may be slanted).
    private void AddFace(ChunkMeshBuilder builder, Vector2 a, Vector2 b, bool isWater, int wtx, int wty, in CliffRock rock, ColorRgba ground)
    {
        const float H = FaceHeight;
        if (isWater)
        {
            this.AddCurtain(builder, a, b, wtx, wty);
            return;
        }

        float span = b.X - a.X;
        int from = wtx * 32;
        Slab(builder, a, b, 0f, 1f, 0f, H - 6f, rock.Base);
        for (int k = (from / ColumnPitch) - 2; ColumnStart(k, wty, 1) < from + 32f; k++)
        {
            float start = ColumnStart(k, wty, 1) - from;
            float end = ColumnStart(k + 1, wty, 1) - from;
            float t0 = MathF.Max(start, 0f) / 32f;
            float t1 = MathF.Min(end, 32f) / 32f;
            if (t1 <= t0)
            {
                continue;
            }

            // Each column is a boulder: its foot higher or lower than the next, its corners knocked off.
            uint h = Hash(k, wty, 3);
            float depth = H - 5f + (h % 7u);
            float corner = 2f / span;
            ColorRgba body = Scale(rock.Base, ColumnValue(k, wty, 1));
            ColorRgba under = Mix(body, rock.Seam, 0.45f);
            Slab(builder, a, b, t0, t1, 0f, depth - 2f, body);
            Slab(builder, a, b, MathF.Min(t0 + corner, t1), MathF.Max(t1 - corner, t0), depth - 2f, 2f, under);
            Slab(builder, a, b, t0, t1, depth - 5f, 3f, under);
            if (start >= 0f)
            {
                float crown = 2f + ((h >> 4) % 3u);
                Slab(builder, a, b, MathF.Min(t0 + (corner * 0.5f), t1), MathF.Min(t0 + (corner * (2f + ((h >> 6) % 3u))), t1), crown, 2f, rock.Lit);
                Slab(builder, a, b, MathF.Min(t0 + (corner * 0.5f), t1), MathF.Min(t0 + (corner * 1.5f), t1), crown + 2f, 2f + ((h >> 8) % 3u), rock.Lit);
                if (HasSeam(k))
                {
                    Slab(builder, a, b, t0, MathF.Min(t0 + (corner * 0.75f), t1), (h >> 10) % 4u, depth - 3f, rock.Seam);
                }
            }

            // Short shelves at uneven heights lie level, on slopes too: a lip catching the light over its shadow.
            uint ledge = h >> 12;
            if (ledge % 3u != 0u)
            {
                float left = MathF.Max(start + ((ledge >> 2) % 5u), 0f) / 32f;
                float width = MathF.Min(4f + ((ledge >> 5) % 5u), (t1 - left) * 32f);
                if (width >= 3f)
                {
                    Vector2 at = Vector2.Lerp(a, b, left) + new Vector2(0f, 4f + ((ledge >> 8) % 5u));
                    builder.AddRectangle(new RectangleF(at.X, at.Y, width, 1.5f), rock.Lit);
                    builder.AddRectangle(new RectangleF(at.X + 1f, at.Y + 1.5f, width - 1f, 1.5f), rock.Seam);
                }
            }
        }

        // The lip: the upper ground runs to the edge and hangs over it in uneven groups, or not at all.
        Slab(builder, a, b, 0f, 1f, -1f, 2f, Scale(ground, 0.86f));
        uint lip = Hash(wtx, wty, 2);
        for (int i = 0; i < 2; i++)
        {
            float bump = ((i * 16) + ((lip >> (i * 6)) % 9u)) / 32f;
            Slab(builder, a, b, bump, bump + ((3f + ((lip >> (20 + i)) % 5u)) / span), 0f, 2f, rock.TuftLit);
        }

        int tufts = (int)(lip % 4u);
        float x = 1f + ((lip >> 4) % 14u);
        for (int i = 0; i < tufts && x < 27f; i++)
        {
            float width = 3f + ((lip >> (8 + (i * 5))) % 3u);
            float length = 2f + ((lip >> (10 + (i * 5))) % 6u);
            float t0 = x / 32f;
            Slab(builder, a, b, t0, t0 + (width / span), 0f, length, Scale(ground, 0.86f));
            Slab(builder, a, b, t0, t0 + (width * 0.5f / span), -1f, length - 1f, Scale(ground, 1.08f));
            x += width + ((lip >> (13 + (i * 5))) % 3u);
        }
    }

    // Waterfall: lighter top half, deeper bottom half, a foaming lip, and falling streaks.
    private void AddCurtain(ChunkMeshBuilder builder, Vector2 a, Vector2 b, int wtx, int wty)
    {
        const float H = FaceHeight;
        _waterfalls.Add(new WaterfallEdge(a, b, (wtx * 73856093) ^ (wty * 19349663)));
        Slab(builder, a, b, 0f, 1f, 0f, H * 0.5f, s_curtainTop);
        Slab(builder, a, b, 0f, 1f, H * 0.5f, H * 0.5f, s_curtainBottom);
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
        Slab(builder, a, b, 0f, 1f, -1f, 3f, s_foam);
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

    // The rock of one biome: the face, the lit edge, the seam and the grass-coloured lip.
    private readonly record struct CliffRock(ColorRgba Base, ColorRgba Lit, ColorRgba Seam, ColorRgba TuftLit)
    {
        public static CliffRock From(ColorRgba face, ColorRgba shadow, ColorRgba highlight) => new(
            face,
            Mix(face, new ColorRgba(255, 232, 188, 255), 0.2f),
            Mix(shadow, new ColorRgba(32, 30, 62, 255), 0.18f),
            new ColorRgba(highlight.R, highlight.G, highlight.B, 255));
    }
}
