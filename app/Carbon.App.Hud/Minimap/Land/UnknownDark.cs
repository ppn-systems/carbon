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

    private const int Words = ((Cells * Cells) + 63) / 64;

    // Per slot one bit a cell: explored land.
    private readonly ulong[] _explored;

    public UnknownDark(int slots) => _explored = new ulong[slots * Words];

    /// <summary>Reads the picture of a chunk as it is uploaded: the clear tiles are the unexplored.</summary>
    public void Read(int slot, ReadOnlySpan<byte> rgba)
    {
        Span<ulong> bits = _explored.AsSpan(slot * Words, Words);
        bits.Clear();
        for (int y = 0; y < Cells; y++)
        {
            for (int x = 0; x < Cells; x++)
            {
                if (!IsClear(rgba, x, y))
                {
                    int cell = (y * Cells) + x;
                    bits[cell / 64] |= 1UL << (cell % 64);
                }
            }
        }
    }

    /// <summary>
    /// Gets on which sides an explored cell touches the unexplored: bit 0 west, 1 east, 2 north, 3 south.
    /// </summary>
    /// <param name="chunk">The chunk and the chunks about it.</param>
    /// <param name="x">The cell's column.</param>
    /// <param name="y">The cell's row.</param>
    public int Sides(in Chunk chunk, int x, int y)
    {
        if (!this.IsExplored(chunk.Slot, x, y))
        {
            return 0;
        }

        // A chunk the atlas does not hold was never explored: its whole edge is unknown.
        int sides = (x > 0 ? this.IsExplored(chunk.Slot, x - 1, y) : this.IsExplored(chunk.West, Cells - 1, y)) ? 0 : 1;
        sides |= (x < Cells - 1 ? this.IsExplored(chunk.Slot, x + 1, y) : this.IsExplored(chunk.East, 0, y)) ? 0 : 2;
        sides |= (y > 0 ? this.IsExplored(chunk.Slot, x, y - 1) : this.IsExplored(chunk.North, x, Cells - 1)) ? 0 : 4;
        sides |= (y < Cells - 1 ? this.IsExplored(chunk.Slot, x, y + 1) : this.IsExplored(chunk.South, x, 0)) ? 0 : 8;
        return sides;
    }

    /// <summary>Draws the dark at the border of a chunk: the cells that stir, and what gnaws into the land from them.</summary>
    public void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in Chunk chunk, in WorldMapView view, in RectangleF clip)
    {
        UnderworldMood mood = skin.Mood;
        float side = CellTiles * view.PixelsPerTile;
        for (int y = 0; y < Cells; y++)
        {
            for (int x = 0; x < Cells; x++)
            {
                int sides = this.Sides(in chunk, x, y);
                if (sides == 0)
                {
                    continue;
                }

                int cellX = (chunk.X * Cells) + x;
                int cellY = (chunk.Y * Cells) + y;
                Vector2 at = view.Project((chunk.X * Chunk2D.Size) + (x * CellTiles), (chunk.Y * Chunk2D.Size) + (y * CellTiles));
                float alpha = Stir(in mood, cellX, cellY);
                if (alpha > 0f)
                {
                    Fill(spriteBatch, skin, new RectangleF(at.X, at.Y, side, side), in clip, Dark.WithAlphaFactor(alpha));
                }

                for (int way = 0; way < 4; way++)
                {
                    if ((sides & (1 << way)) != 0)
                    {
                        Gnaw(spriteBatch, skin, in clip, at, side, way, TileHash.At(cellX, cellY, 149 + way));
                    }
                }
            }
        }
    }

    /// <summary>Gets the pieces of the root that grows from a side of a border cell; 0 for most.</summary>
    public static int Root(in UnderworldMood mood, uint hash)
    {
        // With more dread, more cells send one and each reaches further.
        if ((hash & 0xFF) / 255f >= 0.22f + (0.3f * mood.Dread))
        {
            return 0;
        }

        float creep = !mood.StillMotion && mood.Dread >= CreepingDread ? MathF.Sin(mood.Seconds * MathF.Tau / CreepSeconds) : 0f;
        return 2 + (int)((hash >> 8) % 3u) + (int)MathF.Round((5f * mood.Dread) + creep);
    }

    // Into the land from one side of a cell: a short root with a kink here and there, and past some a crumb of its own.
    private static void Gnaw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF clip, Vector2 cell, float side, int way, uint hash)
    {
        UnderworldMood mood = skin.Mood;
        float piece = MathF.Max(3f, MathF.Floor(side * 0.8f));
        Vector2 inward = way switch { 0 => Vector2.UnitX, 1 => -Vector2.UnitX, 2 => Vector2.UnitY, _ => -Vector2.UnitY };
        Vector2 across = new(MathF.Abs(inward.Y), MathF.Abs(inward.X));
        Vector2 start = way switch
        {
            0 => cell,
            1 => cell + new Vector2(side - piece, 0f),
            2 => cell,
            _ => cell + new Vector2(0f, side - piece),
        };
        start += across * (((hash >> 12) & 1u) * piece);
        int length = Root(in mood, hash);
        float lean = 0f;
        for (int i = 0; i < length; i++)
        {
            if (((hash >> (14 + (i % 14))) & 1u) != 0u)
            {
                lean += ((hash >> (i % 7)) & 1u) != 0u ? piece : -piece;
            }

            Vector2 at = start + (inward * (i * piece)) + (across * lean);

            // Thick where it leaves the dark, and thinner towards its end.
            float size = i < length / 2 ? piece : MathF.Max(2f, MathF.Floor(piece * 0.6f));
            Fill(spriteBatch, skin, new RectangleF(at.X, at.Y, size, size), in clip, Dark.WithAlphaFactor(mood.Depth));
        }

        if (((hash >> 28) & 3u) == 0u)
        {
            Vector2 at = start + (inward * ((length + 2) * piece)) + (across * (lean - piece));
            Fill(spriteBatch, skin, new RectangleF(at.X, at.Y, piece, piece), in clip, Dark.WithAlphaFactor(0.9f * mood.Depth));
        }
    }

    private static void Fill(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, in RectangleF clip, ColorRgba color)
    {
        if (rect.X >= clip.X && rect.Y >= clip.Y && rect.Right <= clip.Right && rect.Bottom <= clip.Bottom)
        {
            skin.DrawFill(spriteBatch, in rect, color);
        }
    }

    private bool IsExplored(int slot, int x, int y)
    {
        if (slot < 0)
        {
            return false;
        }

        int cell = (y * Cells) + x;
        return (_explored[(slot * Words) + (cell / 64)] & (1UL << (cell % 64))) != 0UL;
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

    /// <summary>A chunk of the atlas and the slots of the four about it, -1 where the atlas holds none.</summary>
    /// <param name="X">The chunk's column.</param>
    /// <param name="Y">The chunk's row.</param>
    /// <param name="Slot">Its slot.</param>
    /// <param name="West">The slot of the chunk to the west.</param>
    /// <param name="East">The slot of the chunk to the east.</param>
    /// <param name="North">The slot of the chunk to the north.</param>
    /// <param name="South">The slot of the chunk to the south.</param>
    public readonly record struct Chunk(int X, int Y, int Slot, int West, int East, int North, int South);
}
