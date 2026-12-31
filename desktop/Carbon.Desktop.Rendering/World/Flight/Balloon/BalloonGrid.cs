// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.World.Flight.Balloon;

/// <summary>
/// A scratch picture the balloon's shapes are drawn into once, then read back as runs. Columns run from -26 to 25, rows
/// from -96 to 1, both measured from the middle of the basket's foot.
/// </summary>
internal sealed class BalloonGrid
{
    private const int Left = -26;
    private const int Top = -96;
    private const int Width = 52;
    private const int Height = 98;

    private readonly (BalloonMaterial Material, byte Value)?[] _cells = new (BalloonMaterial, byte)?[Width * Height];

    public void Set(int x, int y, BalloonMaterial material, int value = 1)
    {
        if (x >= Left && x < Left + Width && y >= Top && y < Top + Height)
        {
            _cells[((y - Top) * Width) + (x - Left)] = (material, (byte)value);
        }
    }

    public bool IsSet(int x, int y) =>
        x >= Left && x < Left + Width && y >= Top && y < Top + Height && _cells[((y - Top) * Width) + (x - Left)] is not null;

    public void Rectangle(int x, int y, int width, int height, BalloonMaterial material, int value = 1)
    {
        for (int row = y; row < y + height; row++)
        {
            for (int column = x; column < x + width; column++)
            {
                this.Set(column, row, material, value);
            }
        }
    }

    /// <summary>Draws a line one cell wide.</summary>
    public void Line(int x0, int y0, int x1, int y1, BalloonMaterial material, int value = 1)
    {
        int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
        for (int i = 0; i <= steps; i++)
        {
            float t = steps == 0 ? 0f : i / (float)steps;
            this.Set((int)MathF.Round(x0 + ((x1 - x0) * t)), (int)MathF.Round(y0 + ((y1 - y0) * t)), material, value);
        }
    }

    /// <summary>Surrounds everything drawn so far with one cell of outline.</summary>
    public void Outline()
    {
        List<(int X, int Y)> edge = [];
        for (int y = Top; y < Top + Height; y++)
        {
            for (int x = Left; x < Left + Width; x++)
            {
                if (!this.IsSet(x, y) && (this.IsSet(x - 1, y) || this.IsSet(x + 1, y) || this.IsSet(x, y - 1) || this.IsSet(x, y + 1)))
                {
                    edge.Add((x, y));
                }
            }
        }

        foreach ((int x, int y) in edge)
        {
            this.Set(x, y, BalloonMaterial.Outline);
        }
    }

    public BalloonRun[] ToRuns()
    {
        List<BalloonRun> runs = [];
        for (int y = 0; y < Height; y++)
        {
            int x = 0;
            while (x < Width)
            {
                (BalloonMaterial Material, byte Value)? cell = _cells[(y * Width) + x];
                int end = x + 1;
                while (end < Width && _cells[(y * Width) + end] == cell)
                {
                    end++;
                }

                if (cell is { } filled)
                {
                    runs.Add(new BalloonRun((sbyte)(x + Left), (sbyte)(y + Top), (byte)(end - x), filled.Material, filled.Value));
                }

                x = end;
            }
        }

        return [.. runs];
    }
}
