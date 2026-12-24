// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Data;
using static Carbon.Desktop.Rendering.World.Terrain.ChunkTerrainRenderer;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// The line where land meets water at the same height: its 45 degree cuts, the ragged push of the water into the land,
/// the wet band, the lip, the pale edge and the shelf, and the segments the foam runs along. A land tile draws the part
/// of an edge inside its cell and the water tile the rest, both from the same hash of world coordinates.
/// </summary>
internal sealed class ShorelineBaker(ChunkGroundSampler ground)
{
    private const int Segments = 8;
    private const float SegmentUnits = 4f;
    private const float WetUnits = 6f;
    private const float LipUnits = 2f;
    private const float PaleUnits = 2f;
    private const float ShelfUnits = 8f;
    private const float WetShade = 0.72f;

    private static readonly ColorRgba s_lip = new(0x1F, 0x4E, 0x5E, 150);
    private static readonly ColorRgba s_pale = new(0xBF, 0xE6, 0xE2, 180);
    private static readonly ColorRgba s_shelf = new(0x6C, 0xC0, 0xC4, 115);

    // Which side of the edge the caller's cell is on.
    private enum Keep
    {
        All,
        Land,
        Water,
    }

    /// <summary>
    /// Gets how far (0, 2 or 4 units) the water reaches into the land in one 4 unit segment of a shore line.
    /// Neighbouring segments differ by at most 2.
    /// </summary>
    /// <param name="line">The shore line: its constant coordinate in tile units.</param>
    /// <param name="index">The segment along it.</param>
    /// <param name="orientation">0 east-west, 1 north-south, 2 and 3 the diagonals.</param>
    public static int Step(int line, int index, int orientation)
    {
        uint salt = 0x5403u + (uint)orientation;
        if ((index & 1) == 0)
        {
            return 2 * (int)(TerrainSurface.Hash(line, index >> 1, salt) % 3u);
        }

        int before = Step(line, index - 1, orientation);
        int after = Step(line, index + 1, orientation);
        if (Math.Abs(before - after) > 2)
        {
            return 2;
        }

        return (TerrainSurface.Hash(line, index, salt) & 1u) == 0 ? before : after;
    }

    /// <summary>Gets the <see cref="Step"/> at a point of the shore segment from <paramref name="a"/> to <paramref name="b"/>.</summary>
    /// <param name="a">One end of the segment in world units.</param>
    /// <param name="b">The other end.</param>
    /// <param name="point">A point on it.</param>
    /// <param name="unit">World units per tile unit (tile size / 32).</param>
    public static int StepAt(Vector2 a, Vector2 b, Vector2 point, float unit)
    {
        Vector2 run = b - a;
        int orientation = MathF.Abs(run.Y) < 0.01f ? 0 : MathF.Abs(run.X) < 0.01f ? 1 : run.X * run.Y < 0f ? 2 : 3;
        float line = orientation switch { 0 => a.Y, 1 => a.X, 2 => a.X + a.Y, _ => a.X - a.Y };
        float position = orientation == 1 ? point.Y : point.X;
        return Step((int)MathF.Round(line / unit), (int)MathF.Floor(position / (unit * SegmentUnits)), orientation);
    }

    /// <summary>
    /// Gets how far along <paramref name="inland"/>, in units from the straight edge, the middle of the pale band lies
    /// at a point of a shore segment.
    /// </summary>
    public static float PaleCentre(Vector2 a, Vector2 b, Vector2 point, Vector2 inland, float unit) =>
        StepAt(a, b, point, unit) - LipWidth(inland) - (PaleUnits * 0.5f);

    // North banks show a dark lip between the land and the pale band.
    private static float LipWidth(Vector2 inland) => inland.Y < -0.1f ? LipUnits : 0f;

    /// <summary>Gets whether the other kind of surface touches the tile.</summary>
    public bool IsNearWater(int lx, int ly, in MapTile self)
    {
        bool selfWater = TerrainSurface.IsWater(self.Biome);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (TerrainSurface.IsWater(ground.Tile(lx + dx, ly + dy).Biome) != selfWater)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Bakes the shore of one tile: the 45 degree cuts and the edges of a land tile, the far side of a water tile.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Bake(ChunkMeshBuilder builder, int lx, int ly, float x, float y, float size, IVectorArtLibrary? art)
    {
        if (TerrainSurface.IsWater(ground.Tile(lx, ly).Biome))
        {
            this.BakeWater(builder, lx, ly, x, y, size);
            return;
        }

        this.BakeLand(builder, lx, ly, x, y, size, art);
    }

    /// <summary>
    /// Adds the foam segments of one tile: up to two straight sides of a water tile, or the 45 degree edge of a cut
    /// land tile. Returns whether the tile has any.
    /// </summary>
    public bool CollectFoam(List<RippleSpot> spots, int lx, int ly, float x, float y, float size, int seed, bool deep)
    {
        ref readonly MapTile tile = ref ground.Tile(lx, ly);
        Vector2 centre = new(x + (size * 0.5f), y + (size * 0.5f));
        if (!TerrainSurface.IsWater(tile.Biome))
        {
            int cuts = 0;
            for (int corner = 0; corner < 4; corner++)
            {
                cuts += this.IsCut(lx, ly, corner) ? 1 : 0;
            }

            int placed = 0;
            for (int corner = 0; corner < 4; corner++)
            {
                if (!this.IsCut(lx, ly, corner))
                {
                    continue;
                }

                int share = (ShoreFoamRenderer.SquaresPerTile / cuts) + (placed < ShoreFoamRenderer.SquaresPerTile % cuts ? 1 : 0);

                CutEdge(corner, x, y, size, out _, out Vector2 a, out Vector2 b, out Vector2 inland);
                spots.Add(new RippleSpot(((a + b) * 0.5f) - (inland * (size * 0.2f)), seed + corner, deep, inland, a, b, share));
                placed++;
            }

            return cuts > 0;
        }

        int count = 0;
        for (int side = 0; side < 4; side++)
        {
            count += this.IsShoreSide(lx, ly, side) ? 1 : 0;
        }

        int squares = count == 1 ? ShoreFoamRenderer.SquaresPerTile : ShoreFoamRenderer.SquaresPerTile / 2;
        int added = 0;
        for (int side = 0; side < 4 && added < 2; side++)
        {
            if (this.IsShoreSide(lx, ly, side))
            {
                SideEdge(side, x, y, size, out Vector2 a, out Vector2 b, out Vector2 outward);
                spots.Add(new RippleSpot(centre, seed + side, deep, outward, a, b, squares));
                added++;
            }
        }

        return added > 0;
    }

    private static (int X, int Y) Offset(int side) => side switch { 0 => (0, -1), 1 => (1, 0), 2 => (0, 1), _ => (-1, 0) };

    // The ends of a tile side, west to east or north to south, and the direction that leaves the tile across it.
    private static void SideEdge(int side, float x, float y, float size, out Vector2 a, out Vector2 b, out Vector2 outward)
    {
        (int dx, int dy) = Offset(side);
        a = new Vector2(side == 1 ? x + size : x, side == 2 ? y + size : y);
        b = a + (side is 0 or 2 ? new Vector2(size, 0f) : new Vector2(0f, size));
        outward = new Vector2(dx, dy);
    }

    // The hypotenuse of a cut corner (0 NW, 1 NE, 2 SE, 3 SW) and the direction from the water into the land.
    private static void CutEdge(int corner, float x, float y, float size, out Vector2 at, out Vector2 a, out Vector2 b, out Vector2 inland)
    {
        float cx = corner is 1 or 2 ? 1f : 0f;
        float cy = corner >= 2 ? 1f : 0f;
        at = new Vector2(x + (cx * size), y + (cy * size));
        a = new Vector2(x + ((1f - cx) * size), at.Y);
        b = new Vector2(at.X, y + ((1f - cy) * size));
        inland = Vector2.Normalize(((a + b) * 0.5f) - at);
    }

    // Marching-squares style cut: when both edge neighbours of a corner and the diagonal one are water at the land
    // tile's height, the water takes the half-tile triangle of the corner.
    private bool IsCut(int lx, int ly, int corner)
    {
        ref readonly MapTile tile = ref ground.Tile(lx, ly);
        if (TerrainSurface.IsWater(tile.Biome))
        {
            return false;
        }

        int dx = corner is 1 or 2 ? 1 : -1;
        int dy = corner >= 2 ? 1 : -1;
        return this.IsWaterAt(lx + dx, ly, tile.HeightLevel) && this.IsWaterAt(lx, ly + dy, tile.HeightLevel) &&
            this.IsWaterAt(lx + dx, ly + dy, tile.HeightLevel);
    }

    private bool IsWaterAt(int lx, int ly, int height)
    {
        ref readonly MapTile tile = ref ground.Tile(lx, ly);
        return tile.HeightLevel == height && TerrainSurface.IsWater(tile.Biome);
    }

    // Whether a side of a land tile is a straight shore: water across it and no cut that replaces it.
    private bool IsOpenSide(int lx, int ly, int side)
    {
        ref readonly MapTile tile = ref ground.Tile(lx, ly);
        (int dx, int dy) = Offset(side);
        return !TerrainSurface.IsWater(tile.Biome) && this.IsWaterAt(lx + dx, ly + dy, tile.HeightLevel) &&
            !this.IsCut(lx, ly, side) && !this.IsCut(lx, ly, (side + 1) & 3);
    }

    // The same edge seen from the water tile.
    private bool IsShoreSide(int lx, int ly, int side)
    {
        (int dx, int dy) = Offset(side);
        ref readonly MapTile land = ref ground.Tile(lx + dx, ly + dy);
        return !TerrainSurface.IsWater(land.Biome) && land.HeightLevel == ground.Tile(lx, ly).HeightLevel &&
            this.IsOpenSide(lx + dx, ly + dy, (side + 2) & 3);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void BakeWater(ChunkMeshBuilder builder, int lx, int ly, float x, float y, float size)
    {
        float unit = size / 32f;
        for (int side = 0; side < 4; side++)
        {
            if (this.IsShoreSide(lx, ly, side))
            {
                SideEdge(side, x, y, size, out Vector2 a, out Vector2 b, out Vector2 outward);
                this.BakeEdge(builder, a, b, outward, unit, Keep.Water, default, default, default, default);
            }
        }

        // Land that touches only at a corner: the bands of its two sides end beside this cell.
        ref readonly MapTile tile = ref ground.Tile(lx, ly);
        for (int corner = 0; corner < 4; corner++)
        {
            int dx = corner is 1 or 2 ? 1 : -1;
            int dy = corner >= 2 ? 1 : -1;
            ref readonly MapTile diagonal = ref ground.Tile(lx + dx, ly + dy);
            if (TerrainSurface.IsWater(diagonal.Biome) || diagonal.HeightLevel != tile.HeightLevel ||
                !this.IsWaterAt(lx + dx, ly, tile.HeightLevel) || !this.IsWaterAt(lx, ly + dy, tile.HeightLevel))
            {
                continue;
            }

            Vector2 at = new(x + (dx > 0 ? size : 0f), y + (dy > 0 ? size : 0f));
            Square(builder, at, -dx, -dy, 2f * unit, 8f * unit, s_shelf);
            Square(builder, at, -dx, -dy, 0f, 2f * unit, s_pale);
        }
    }

    private static void Square(ChunkMeshBuilder builder, Vector2 corner, int towardX, int towardY, float near, float far, ColorRgba color)
    {
        float x0 = corner.X + (towardX > 0 ? near : -far);
        float y0 = corner.Y + (towardY > 0 ? near : -far);
        builder.AddRectangle(new RectangleF(x0, y0, far - near, far - near), color);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void BakeLand(ChunkMeshBuilder builder, int lx, int ly, float x, float y, float size, IVectorArtLibrary? art)
    {
        ref readonly MapTile tile = ref ground.Tile(lx, ly);
        float unit = size / 32f;
        for (int corner = 0; corner < 4; corner++)
        {
            if (!this.IsCut(lx, ly, corner))
            {
                continue;
            }

            int cx = corner is 1 or 2 ? 1 : 0;
            int cy = corner >= 2 ? 1 : 0;
            ref readonly MapTile water = ref ground.Tile(lx + (cx * 2) - 1, ly);
            CutEdge(corner, x, y, size, out Vector2 at, out Vector2 a, out Vector2 b, out Vector2 inland);
            ColorRgba colorAt = ground.CornerColor(lx + cx, ly + cy, in water, art);
            ColorRgba colorA = ground.CornerColor(lx + 1 - cx, ly + cy, in water, art);
            ColorRgba colorB = ground.CornerColor(lx + cx, ly + 1 - cy, in water, art);
            builder.AddTriangle(at, a, b, colorAt, colorA, colorB, TerrainShader.WaterGround);
            this.BakeEdge(
                builder, a, b, inland, unit, Keep.All, colorA, colorB,
                ground.CornerColor(lx + 1 - cx, ly + cy, in tile, art), ground.CornerColor(lx + cx, ly + 1 - cy, in tile, art));
        }

        for (int side = 0; side < 4; side++)
        {
            if (!this.IsOpenSide(lx, ly, side))
            {
                continue;
            }

            (int dx, int dy) = Offset(side);
            SideEdge(side, x, y, size, out Vector2 a, out Vector2 b, out Vector2 outward);
            ref readonly MapTile water = ref ground.Tile(lx + dx, ly + dy);
            int ax = side == 1 ? lx + 1 : lx;
            int ay = side == 2 ? ly + 1 : ly;
            int bx = side is 0 or 2 ? ax + 1 : ax;
            int by = side is 0 or 2 ? ay : ay + 1;
            this.BakeEdge(
                builder, a, b, -outward, unit, Keep.Land,
                ground.CornerColor(ax, ay, in water, art), ground.CornerColor(bx, by, in water, art),
                ground.CornerColor(ax, ay, in tile, art), ground.CornerColor(bx, by, in tile, art));
        }

        // Water that touches only at a corner leaves a notch between the wet bands of the two neighbours.
        for (int corner = 0; corner < 4; corner++)
        {
            int cx = corner is 1 or 2 ? 1 : 0;
            int cy = corner >= 2 ? 1 : 0;
            int dx = (cx * 2) - 1;
            int dy = (cy * 2) - 1;
            if (!this.IsWaterAt(lx + dx, ly + dy, tile.HeightLevel) || this.IsWaterAt(lx + dx, ly, tile.HeightLevel) ||
                this.IsWaterAt(lx, ly + dy, tile.HeightLevel) || ground.Tile(lx + dx, ly).HeightLevel != tile.HeightLevel ||
                ground.Tile(lx, ly + dy).HeightLevel != tile.HeightLevel)
            {
                continue;
            }

            float wet = WetUnits * unit;
            Vector2 at = new(x + (cx * size), y + (cy * size));
            builder.AddRectangle(
                new RectangleF(cx == 0 ? at.X : at.X - wet, cy == 0 ? at.Y : at.Y - wet, wet, wet),
                Wet(ground.CornerColor(lx + cx, ly + cy, in tile, art)),
                TerrainShader.Ground);
        }
    }

    // The bands of one shore segment a-b, in units along `inland` from the straight edge, merged over equal steps.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void BakeEdge(
        ChunkMeshBuilder builder, Vector2 a, Vector2 b, Vector2 inland, float unit, Keep keep,
        ColorRgba waterA, ColorRgba waterB, ColorRgba landA, ColorRgba landB)
    {
        float lip = LipWidth(inland);
        Span<int> steps = stackalloc int[Segments];
        for (int i = 0; i < Segments; i++)
        {
            steps[i] = StepAt(a, b, Vector2.Lerp(a, b, (i + 0.5f) / Segments), unit);
        }

        for (int i = 0; i < Segments;)
        {
            int end = i + 1;
            while (end < Segments && steps[end] == steps[i])
            {
                end++;
            }

            float t0 = i / (float)Segments;
            float t1 = end / (float)Segments;
            Vector2 p0 = Vector2.Lerp(a, b, t0);
            Vector2 p1 = Vector2.Lerp(a, b, t1);
            float d = steps[i];
            Vector2 n = inland * unit;

            if (keep != Keep.Water)
            {
                Band(builder, p0, p1, n, 0f, d, TerrainSurface.Lerp(waterA, waterB, t0), TerrainSurface.Lerp(waterA, waterB, t1), TerrainShader.WaterGround, keep);
                Band(builder, p0, p1, n, d, d + WetUnits, Wet(TerrainSurface.Lerp(landA, landB, t0)), Wet(TerrainSurface.Lerp(landA, landB, t1)), TerrainShader.Ground, keep);
            }

            float edge = d;
            if (lip > 0f)
            {
                Band(builder, p0, p1, n, edge - lip, edge, s_lip, s_lip, 0f, keep);
                edge -= lip;
            }

            Band(builder, p0, p1, n, edge - PaleUnits, edge, s_pale, s_pale, 0f, keep);
            edge -= PaleUnits;
            Band(builder, p0, p1, n, edge - ShelfUnits, edge, s_shelf, s_shelf, 0f, keep);
            i = end;
        }
    }

    private static void Band(
        ChunkMeshBuilder builder, Vector2 p0, Vector2 p1, Vector2 n, float near, float far,
        ColorRgba first, ColorRgba last, float mark, Keep keep)
    {
        near = keep == Keep.Land ? MathF.Max(near, 0f) : near;
        far = keep == Keep.Water ? MathF.Min(far, 0f) : far;
        if (far <= near)
        {
            return;
        }

        builder.AddTriangle(p0 + (n * near), p1 + (n * near), p1 + (n * far), first, last, last, mark);
        builder.AddTriangle(p0 + (n * near), p1 + (n * far), p0 + (n * far), first, last, first, mark);
    }

    private static ColorRgba Wet(ColorRgba c) => new((byte)(c.R * WetShade), (byte)(c.G * WetShade), (byte)(c.B * WetShade), 255);
}
