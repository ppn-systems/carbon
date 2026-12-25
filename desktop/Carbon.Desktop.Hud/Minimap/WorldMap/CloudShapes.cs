// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Hud.Minimap.Land;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// The shapes a cloud can take: flat ellipses side by side, lit on top and left. They are cut into runs once, so a frame
/// only places them.
/// </summary>
internal static class CloudShapes
{
    public const int Columns = 16;
    public const int Rows = 11;

    private const int Count = 32;
    private const int Puffs = 3;
    private const float PuffStep = 3.2f;
    private const int Salt = 47;

    private static readonly CloudRun[][] s_shapes = Build();

    /// <summary>Gets the runs of the shape that <paramref name="hash"/> picks.</summary>
    public static ReadOnlySpan<CloudRun> Pick(uint hash) => s_shapes[hash % Count];

    private static CloudRun[][] Build()
    {
        CloudRun[][] shapes = new CloudRun[Count][];
        Span<bool> cells = stackalloc bool[Columns * Rows];
        for (int i = 0; i < Count; i++)
        {
            Fill(cells, i);
            shapes[i] = Cut(cells);
        }

        return shapes;
    }

    // One to three heaps, so a small tuft and a long bank both occur.
    private static void Fill(Span<bool> cells, int shape)
    {
        cells.Clear();
        int puffs = 1 + (shape % Puffs);
        for (int puff = 0; puff < puffs; puff++)
        {
            uint h = TileHash.At((shape * Puffs) + puff, 0, Salt);
            float rx = 2.5f + (Unit(h) * 2.5f);
            float ry = 1.6f + (Unit(h >> 8) * (puff == 1 ? 2.6f : 1.4f));
            float cx = (Columns * 0.5f) + ((puff - ((puffs - 1) * 0.5f)) * PuffStep);
            float cy = 8f - ry + (Unit(h >> 16) * 0.8f);
            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    float dx = (column + 0.5f - cx) / rx;
                    float dy = (row + 0.5f - cy) / ry;
                    cells[(row * Columns) + column] |= (dx * dx) + (dy * dy) <= 1f;
                }
            }
        }
    }

    // A number from 0 to 0.99 out of a hash.
    private static float Unit(uint hash) => hash % 100 / 100f;

    private static CloudRun[] Cut(ReadOnlySpan<bool> cells)
    {
        List<CloudRun> runs = [];
        for (int row = 0; row < Rows; row++)
        {
            int column = 0;
            while (column < Columns)
            {
                if (!cells[(row * Columns) + column])
                {
                    column++;
                    continue;
                }

                bool lit = IsLit(cells, column, row);
                int start = column;
                while (column < Columns && cells[(row * Columns) + column] && IsLit(cells, column, row) == lit)
                {
                    column++;
                }

                runs.Add(new CloudRun((byte)start, (byte)row, (byte)(column - start), lit));
            }
        }

        return [.. runs];
    }

    private static bool IsLit(ReadOnlySpan<bool> cells, int column, int row) =>
        row == 0 || column == 0 || !cells[((row - 1) * Columns) + column] || !cells[(row * Columns) + column - 1];
}
