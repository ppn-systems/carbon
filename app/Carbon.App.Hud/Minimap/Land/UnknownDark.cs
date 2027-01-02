// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Hud.Minimap.WorldMap;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Maps.Data;

namespace Carbon.App.Hud.Minimap.Land;

/// <summary>
/// The unexplored under the ground: a dark that stirs at its border, and with high dread creeps in by a cell and back.
/// On the World Map it keeps, for every chunk of the atlas, which cells of land lie at the border; on the radar it is the
/// rim of the disc. Marks are drawn over it, so none is hidden or moved.
/// </summary>
internal sealed class UnknownDark
{
    /// <summary>Tiles along a side of one cell of the map's border.</summary>
    public const int CellTiles = 2;

    /// <summary>The dread from which the border creeps.</summary>
    public const float CreepingDread = 0.6f;

    private const int Cells = Chunk2D.Size / CellTiles;
    private const float CreepSeconds = 7f;
    private const float StirSeconds = 2.6f;
    private const int RimCells = 88;
    private const float RimCell = 6f;

    /// <summary>The unexplored paper of the map under the ground.</summary>
    public static readonly ColorRgba Dark = new(9, 10, 24, 255);

    /// <summary>Its grain.</summary>
    public static readonly ColorRgba Grain = new(21, 24, 46, 255);

    // Per slot one bit a cell: land that touches the unexplored.
    private readonly ulong[] _border;
    private const int Words = ((Cells * Cells) + 63) / 64;

    public UnknownDark(int slots) => _border = new ulong[slots * Words];

    /// <summary>Reads the picture of a chunk as it is uploaded: the clear tiles are the unexplored.</summary>
    public void Read(int slot, ReadOnlySpan<byte> rgba)
    {
        Span<ulong> bits = _border.AsSpan(slot * Words, Words);
        bits.Clear();
        for (int y = 0; y < Cells; y++)
        {
            for (int x = 0; x < Cells; x++)
            {
                if (!IsClear(rgba, x, y) &&
                    ((x > 0 && IsClear(rgba, x - 1, y)) || (x < Cells - 1 && IsClear(rgba, x + 1, y)) ||
                     (y > 0 && IsClear(rgba, x, y - 1)) || (y < Cells - 1 && IsClear(rgba, x, y + 1))))
                {
                    int cell = (y * Cells) + x;
                    bits[cell / 64] |= 1UL << (cell % 64);
                }
            }
        }
    }

    /// <summary>Gets whether a cell of a slot lies at the border.</summary>
    public bool IsBorder(int slot, int x, int y)
    {
        int cell = (y * Cells) + x;
        return (_border[(slot * Words) + (cell / 64)] & (1UL << (cell % 64))) != 0UL;
    }

    /// <summary>Draws the stirring cells of the chunk in <paramref name="slot"/>.</summary>
    public void Draw(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, int slot, int chunkX, int chunkY, in WorldMapView view, in RectangleF clip)
    {
        UnderworldMood mood = skin.Mood;
        float side = CellTiles * view.PixelsPerTile;
        for (int y = 0; y < Cells; y++)
        {
            for (int x = 0; x < Cells; x++)
            {
                if (!this.IsBorder(slot, x, y))
                {
                    continue;
                }

                float alpha = Stir(in mood, (chunkX * Cells) + x, (chunkY * Cells) + y);
                Vector2 at = view.Project((chunkX * Chunk2D.Size) + (x * CellTiles), (chunkY * Chunk2D.Size) + (y * CellTiles));
                if (alpha > 0f && at.X >= clip.X && at.Y >= clip.Y && at.X + side <= clip.Right && at.Y + side <= clip.Bottom)
                {
                    skin.DrawFill(spriteBatch, new RectangleF(at.X, at.Y, side, side), Dark.WithAlphaFactor(alpha));
                }
            }
        }
    }

    /// <summary>Gets how dark a border cell is now: some stir, and with high dread all of them come and go together.</summary>
    public static float Stir(in UnderworldMood mood, int x, int y)
    {
        uint hash = TileHash.At(x, y, 131);
        float own = (hash & 0xFF) / 255f;
        float alpha = 0f;
        if (own < 0.45f)
        {
            // Still: half of them dark for good. Moving: each rises and falls in a turn of its own.
            alpha = mood.StillMotion
                ? own < 0.22f ? 0.7f : 0f
                : MathF.Max(0f, MathF.Sin((mood.Seconds / StirSeconds * MathF.Tau * (0.6f + own)) + ((hash >> 8) & 0xFF))) * 0.8f;
        }

        if (!mood.StillMotion && mood.Dread >= CreepingDread)
        {
            alpha = MathF.Max(alpha, MathF.Max(0f, MathF.Sin(mood.Seconds * MathF.Tau / CreepSeconds)) * 0.85f);
        }

        return alpha * mood.Depth;
    }

    /// <summary>Draws the dark at the rim of the radar, cells that come in from beyond it.</summary>
    public static void DrawRim(GeometryBatch batch, in RectangleF map, in UnderworldMood mood)
    {
        if (mood.IsNeutral)
        {
            return;
        }

        Vector2 center = map.Center;
        float radius = map.Width * 0.5f;
        float creep = !mood.StillMotion && mood.Dread >= CreepingDread
            ? MathF.Max(0f, MathF.Sin(mood.Seconds * MathF.Tau / CreepSeconds))
            : 0f;
        for (int i = 0; i < RimCells; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * MathF.Tau / RimCells);
            Vector2 way = new(cos, sin);
            int deep = 1 + (int)(TileHash.At(i, 0, 137) % 3u) + (int)MathF.Round(creep);
            if (!mood.StillMotion && TileHash.At(i, (int)(mood.Seconds / StirSeconds), 139) % 5u == 0u)
            {
                deep++;
            }

            for (int cell = 0; cell < deep; cell++)
            {
                Vector2 at = center + (way * (radius - ((cell + 0.5f) * RimCell)));
                batch.FillRectangle(
                    new RectangleF(MathF.Floor(at.X - (RimCell * 0.5f)), MathF.Floor(at.Y - (RimCell * 0.5f)), RimCell, RimCell),
                    cell + 1 < deep ? Dark.WithAlphaFactor(0.75f * mood.Depth) : Grain.WithAlphaFactor(0.7f * mood.Depth));
            }
        }
    }

    private static bool IsClear(ReadOnlySpan<byte> rgba, int x, int y) => rgba[(((y * CellTiles * Chunk2D.Size) + (x * CellTiles)) * 4) + 3] == 0;
}
