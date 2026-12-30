// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>
/// Dims everything outside the house the player is in, or has just left, as <see cref="YardShade"/> says. Steady frames
/// do not allocate.
/// </summary>
internal sealed class ExteriorMaskPainter(float tileSize, HousesInView houses, PlayerPlace place)
{
    // A yard cell is half a tile, so that a step of the shade is one cell.
    private const int CellsPerTile = 2;

    private static readonly ColorRgba s_dusk = new(0x0F, 0x17, 0x2A, 255);

    // The cells around the house, row by row: the step of each, 0 on the house.
    private readonly List<byte> _steps = new(1024);

    /// <summary>Dims the view outside the house.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="grid">The building grid.</param>
    /// <param name="interiorBlend">How far the view is the one from inside, 0..1.</param>
    /// <param name="view">The view in world units.</param>
    /// <param name="stepped">Whether the shade falls off in steps; otherwise one tone (the Low preset).</param>
    public void Draw(GeometryBatch batch, BuildingGrid grid, float interiorBlend, in RectangleF view, bool stepped)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(grid);

        int building = place.ActiveOrFading;
        float t = Math.Clamp(interiorBlend, 0f, 1f);
        float share = t * t * (3f - (2f * t));
        if (building < 0 || interiorBlend <= 0.005f)
        {
            return;
        }

        TileBounds house = houses.BoundsOf(building);
        float cell = tileSize / CellsPerTile;
        int margin = stepped ? YardShade.Steps - 1 : 0;
        int left = (house.MinX * CellsPerTile) - margin;
        int top = (house.MinY * CellsPerTile) - margin;
        int wide = ((house.MaxX - house.MinX + 1) * CellsPerTile) + (margin * 2);
        int high = ((house.MaxY - house.MinY + 1) * CellsPerTile) + (margin * 2);

        ColorRgba far = Shade(YardShade.Steps, share);
        this.DrawAround(batch, in view, left * cell, top * cell, (left + wide) * cell, (top + high) * cell, far);
        this.Measure(grid, building, house, left, top, wide, high, margin);
        ReadOnlySpan<byte> steps = CollectionsMarshal.AsSpan(_steps);
        for (int y = 0; y < high; y++)
        {
            ReadOnlySpan<byte> row = steps.Slice(y * wide, wide);
            int from = 0;
            for (int x = 1; x <= wide; x++)
            {
                if (x < wide && row[x] == row[from])
                {
                    continue;
                }

                if (row[from] != 0)
                {
                    batch.Fill((left + from) * cell, (top + y) * cell, (x - from) * cell, cell, Shade(row[from], share));
                }

                from = x;
            }
        }
    }

    private static ColorRgba Shade(int step, float share) => s_dusk with { A = (byte)MathF.Round(YardShade.AlphaAt(step) * share) };

    // The view outside the measured cells has the full tone.
    private void DrawAround(GeometryBatch batch, in RectangleF view, float x0, float y0, float x1, float y1, ColorRgba far)
    {
        float outerLeft = MathF.Min(view.X - (tileSize * 2f), x0);
        float outerRight = MathF.Max(view.X + view.Width + (tileSize * 2f), x1);
        float outerTop = MathF.Min(view.Y - (tileSize * 2f), y0);
        float outerBottom = MathF.Max(view.Y + view.Height + (tileSize * 2f), y1);
        batch.Fill(outerLeft, outerTop, outerRight - outerLeft, y0 - outerTop, far);
        batch.Fill(outerLeft, y1, outerRight - outerLeft, outerBottom - y1, far);
        batch.Fill(outerLeft, y0, x0 - outerLeft, y1 - y0, far);
        batch.Fill(x1, y0, outerRight - x1, y1 - y0, far);
    }

    // The step of every cell: its distance in cells to the nearest cell of the house, or the full tone at once without steps.
    private void Measure(BuildingGrid grid, int building, TileBounds house, int left, int top, int wide, int high, int margin)
    {
        _steps.Clear();
        for (int i = 0; i < wide * high; i++)
        {
            _steps.Add(YardShade.Steps);
        }

        Span<byte> steps = CollectionsMarshal.AsSpan(_steps);
        int reach = margin;
        for (int ty = house.MinY; ty <= house.MaxY; ty++)
        {
            for (int tx = house.MinX; tx <= house.MaxX; tx++)
            {
                if (!houses.IsTileInBuilding(grid, tx, ty, building))
                {
                    continue;
                }

                int cx = (tx * CellsPerTile) - left;
                int cy = (ty * CellsPerTile) - top;
                for (int y = Math.Max(0, cy - reach); y < Math.Min(high, cy + CellsPerTile + reach); y++)
                {
                    for (int x = Math.Max(0, cx - reach); x < Math.Min(wide, cx + CellsPerTile + reach); x++)
                    {
                        int dx = Math.Max(Math.Max(cx - x, x - (cx + CellsPerTile - 1)), 0);
                        int dy = Math.Max(Math.Max(cy - y, y - (cy + CellsPerTile - 1)), 0);
                        // Round at the corners, so the shade follows the house and draws no frame round it.
                        byte step = (byte)Math.Min(YardShade.Steps, (int)MathF.Round(MathF.Sqrt((dx * dx) + (dy * dy))));
                        steps[(y * wide) + x] = Math.Min(steps[(y * wide) + x], step);
                    }
                }
            }
        }
    }
}
