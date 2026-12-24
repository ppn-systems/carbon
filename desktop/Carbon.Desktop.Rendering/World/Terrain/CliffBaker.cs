// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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

    private const float FootShadeNear = 6f;
    private const float FootShadeFar = 6f;

    // Soil-coloured blueprint cliffs read as fence rails: pull the face a third of the way towards stone.
    private const float StoneInTheRock = 0.3f;

    private static readonly ColorRgba s_lip = new(255, 255, 240, 70);
    private static readonly ColorRgba s_footNear = new(18, 22, 40, 90);
    private static readonly ColorRgba s_footFar = new(18, 22, 40, 40);
    private static readonly ColorRgba s_foam = new(255, 255, 255, 235);
    private static readonly ColorRgba s_foamSoft = new(224, 242, 254, 170);
    private static readonly ColorRgba s_curtainTop = new(110, 205, 245, 235);
    private static readonly ColorRgba s_curtainBottom = new(40, 150, 210, 235);
    private static readonly ColorRgba s_streak = new(200, 236, 252, 220);
    private static readonly ColorRgba s_dropShade = new(18, 22, 40, 80);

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

    // Where the column or segment k of a tile's 4 starts, in units of the 32-unit tile: each is 6 to 10 wide.
    private static float Cut(uint hash, int k) => k is 0 or 4 ? k * 8f : (k * 8f) + (int)((hash >> (k * 4)) % 3u) - 1f;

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
        bool westLower = _around.TileAt(lx - 1, ly - 1).HeightLevel < north.HeightLevel;
        bool eastLower = _around.TileAt(lx + 1, ly - 1).HeightLevel < north.HeightLevel;
        if (westLower ^ eastLower)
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
            float sy = y + 1f + (int)((sh >> 8) % 4u);
            builder.AddRectangle(new RectangleF(sx - 1f, sy + 1f, 6f, 3f), s_dropShade);
            builder.AddRectangle(new RectangleF(sx, sy, 4f, 3f), rock.Base);
            builder.AddRectangle(new RectangleF(sx, sy, 3f, 1f), rock.Lit);
        }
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
        this.BakeCornerFromWest(builder, lx, ly, x, y, in tile, tileSize, art);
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
            BakeCorner(builder, x - SideWidth, y + s - FaceHeight, rock);
        }

        // Outer corners on a diagonal edge are chamfered: one slanted face replaces the south face and the
        // side face, and the lower ground fills the cut-away triangle. Only apply when the northern neighbour shares
        // this tile's height, so 1-tile-thin rims below a higher cliff never draw sawtooth triangles above their roof.
        if (south && (east ^ west) && _around.TileAt(lx, ly - 1).HeightLevel == height)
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
                builder.AddTriangle(new Vector2(x + s, y), new Vector2(x + s, y + s), new Vector2(x, y + s), ne, se, sw);
            }
            else
            {
                builder.AddTriangle(new Vector2(x, y), new Vector2(x + s, y + s), new Vector2(x, y + s), nw, se, sw);
            }

            if (!isWater)
            {
                Slab(builder, a, b, 0f, 1f, FaceHeight, FootShadeNear, s_footNear);
                Slab(builder, a, b, 0f, 1f, FaceHeight + FootShadeNear, FootShadeFar, s_footFar);
            }

            this.AddFace(builder, a, b, isWater, wtx, wty, in rock, ground);

            // The side of the tile above runs into the top of this slope: a block of rock carries it round.
            int across = east ? 1 : -1;
            if (!isWater && _around.TileAt(lx + across, ly - 1).HeightLevel < height)
            {
                BakeCorner(builder, east ? x + s - SideWidth : x, y - FaceHeight, rock);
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
                BakeSide(builder, wtx, wty, x + s, y, sideHeight, isEast: true, rock);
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
                BakeSide(builder, wtx, wty, x, y, sideHeight, isEast: false, rock);
            }
        }
    }

    // Whether (lx, ly) stands at least `height` tall and shows a ledge side towards `across` (-1 west, +1 east). A
    // chamfered tile has a slope instead, which starts where the face above ends and needs no corner.
    private bool HasStraightSide(int lx, int ly, byte height, int across)
    {
        byte own = _around.TileAt(lx, ly).HeightLevel;
        if (own < height || _around.TileAt(lx + across, ly).HeightLevel >= own)
        {
            return false;
        }

        bool chamfered = _around.TileAt(lx, ly + 1).HeightLevel < own &&
                         _around.TileAt(lx - across, ly).HeightLevel >= own &&
                         _around.TileAt(lx, ly - 1).HeightLevel == own;
        return !chamfered;
    }

    private void BakeCornerFromWest(ChunkMeshBuilder builder, int lx, int ly, float x, float y, in MapTile tile, float s, IVectorArtLibrary? art)
    {
        ref readonly MapTile westTile = ref _around.TileAt(lx - 1, ly);
        byte height = westTile.HeightLevel;
        if (height == 0 || westTile.Biome == BiomeKind.ShallowWater || tile.HeightLevel < height ||
            _around.TileAt(lx - 1, ly + 1).HeightLevel >= height || !this.HasStraightSide(lx, ly + 1, height, across: -1))
        {
            return;
        }

        BakeCorner(builder, x, y + s - FaceHeight, RockFor(westTile.Biome, art));
    }

    // A ledge side seen from above: segments of rock 6 to 10 units tall, their inner edge jagged by 2. `edge` is the
    // drop itself. The west side faces the light, the east side is in shade.
    private static void BakeSide(ChunkMeshBuilder builder, int wtx, int wty, float edge, float y, float height, bool isEast, in CliffRock rock)
    {
        uint h = Hash(wtx, wty, isEast ? 5u : 7u);
        float shade = isEast ? 0.9f : 1.06f;
        for (int k = 0; k < 4; k++)
        {
            float top = y + Cut(h, k);
            float bottom = MathF.Min(y + Cut(h, k + 1), y + height);
            if (bottom <= top)
            {
                break;
            }

            float width = SideWidth - ((h >> (16 + (k * 3))) % 3u);
            float left = isEast ? edge - width : edge;
            builder.AddRectangle(new RectangleF(left, top, width, bottom - top), Scale((k & 1) == 0 ? rock.Base : rock.Alt, shade));
            // Chipped rock: a lit chip on its upper left, a ragged seam under it and a crack.
            uint chip = Hash(wtx, wty, 40u + (uint)k);
            float chipWidth = 3f + (chip % 3u);
            builder.AddRectangle(new RectangleF(left + 1f + ((chip >> 4) % 2u), top + 0.5f, chipWidth, 2f), Scale(rock.Lit, shade));
            if (bottom - top > 5f)
            {
                float split = 2f + ((chip >> 8) % 4u);
                builder.AddRectangle(new RectangleF(left, bottom - 1.5f, split + 2f, 1.5f), rock.Seam);
                builder.AddRectangle(new RectangleF(left + split + 2f, bottom - 2.5f, width - split - 2f, 1.5f), rock.Seam);
                builder.AddRectangle(new RectangleF(left + split, top + 3f + ((chip >> 12) % 2u), 1.5f, 3f), Mix(rock.Base, rock.Seam, 0.6f));
            }

            // The lip of the upper ground along the inner edge, then the drop line.
            builder.AddRectangle(new RectangleF(isEast ? left : left + width - 1.5f, top, 1.5f, bottom - top), s_lip);
        }

        builder.AddRectangle(new RectangleF(isEast ? edge - 2f : edge, y, 2f, height), isEast ? rock.Seam : rock.Lit);
    }

    private static void BakeCorner(ChunkMeshBuilder builder, float x, float y, in CliffRock rock)
    {
        builder.AddRectangle(new RectangleF(x, y, SideWidth, FaceHeight), rock.Base);
        builder.AddRectangle(new RectangleF(x, y, SideWidth, 1.5f), rock.TuftLit);
        builder.AddRectangle(new RectangleF(x + 1f, y + 1.5f, 2f, 7f), rock.Lit);
        builder.AddRectangle(new RectangleF(x + 3f, y + 1.5f, 4f, 2f), rock.Lit);
        builder.AddRectangle(new RectangleF(x + SideWidth - 2f, y + 4f, 2f, FaceHeight - 4f), rock.Seam);
        builder.AddRectangle(new RectangleF(x + 5f, y + 6f, 1.5f, 4f), rock.Seam);
        builder.AddRectangle(new RectangleF(x, y + FaceHeight - 3f, 6f, 3f), Mix(rock.Base, rock.Seam, 0.5f));
        builder.AddRectangle(new RectangleF(x + 6f, y + FaceHeight - 4f, SideWidth - 8f, 4f), Mix(rock.Base, rock.Seam, 0.5f));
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
        uint h = Hash(wtx, wty, 1);
        Slab(builder, a, b, 0f, 1f, 0f, H, rock.Seam); // shows where a column stops short of the foot
        for (int k = 0; k < 4; k++)
        {
            float t0 = Cut(h, k) / 32f;
            float t1 = Cut(h, k + 1) / 32f;
            float lit = 2f / span;
            float depth = H - ((h >> (18 + (k * 3))) % 3u);
            float crown = (h >> (19 + (k * 2))) % 4u;
            ColorRgba body = (k & 1) == 0 ? rock.Base : rock.Alt;
            Slab(builder, a, b, t0, t1, 0f, depth, body);
            Slab(builder, a, b, t0, t0 + lit, crown, depth - crown - 4f, rock.Lit);
            Slab(builder, a, b, t1 - lit, t1, 3f - crown, depth - 3f + crown, rock.Seam);
            Slab(builder, a, b, t0, t1 - lit, depth - 3f, 3f, Mix(body, rock.Seam, 0.5f));
            // A short ledge on two of the four columns, a crack on the other two.
            if (((h >> 16) & 1u) != (uint)(k >> 1))
            {
                float x = t0 + (lit * (1.5f + ((h >> (24 + k)) & 1u)));
                Slab(builder, a, b, x, x + (lit * 0.6f), 3f + crown, 4f, rock.Seam);
            }
            else
            {
                float at = 4f + (int)((Hash(wtx, wty, 30u + (uint)k) >> 3) % 5u);
                Slab(builder, a, b, t0 + (0.5f * lit), t1 - lit, at, 1f, rock.Lit);
                Slab(builder, a, b, t0 + (0.5f * lit), t1 - lit, at + 1f, 1f, rock.Seam);
            }
        }

        Slab(builder, a, b, 0f, 1f, H - 1f, 1f, rock.Seam);

        // The lip: the upper ground runs to the edge and hangs over it in clumps.
        Slab(builder, a, b, 0f, 1f, -1.5f, 1.5f, s_lip);
        Slab(builder, a, b, 0f, 1f, 0f, 1.5f, rock.TuftLit);
        uint lip = Hash(wtx, wty, 2);
        int clump = (int)(lip % 5u) * 4;
        for (int i = 0; i < 3; i++)
        {
            int gap = i == 2 ? 6 + ((int)((lip >> 8) % 3u) * 2) : 0;
            float at = (clump + (i * 4) + gap) % 28;
            float length = 2f + ((lip >> (12 + (i * 4))) % 5u);
            float t0 = at / 32f;
            Slab(builder, a, b, t0, t0 + (4f / span), 0f, length, Scale(ground, 0.86f));
            Slab(builder, a, b, t0, t0 + (2f / span), -1f, length - 1f, Scale(ground, 1.08f));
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

    // The rock of one biome: two column values, the lit edge, the seam and the grass-coloured lip.
    private readonly record struct CliffRock(ColorRgba Base, ColorRgba Alt, ColorRgba Lit, ColorRgba Seam, ColorRgba TuftLit)
    {
        public static CliffRock From(ColorRgba face, ColorRgba shadow, ColorRgba highlight) => new(
            face,
            Scale(face, 0.85f),
            Mix(face, new ColorRgba(255, 232, 188, 255), 0.2f),
            Mix(shadow, new ColorRgba(32, 30, 62, 255), 0.18f),
            new ColorRgba(highlight.R, highlight.G, highlight.B, 255));
    }
}
