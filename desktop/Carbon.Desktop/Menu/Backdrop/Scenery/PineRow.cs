// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Menu.Backdrop.Scenery;

/// <summary>A row of pines on the far shore, in groups with gaps, taller toward the sides so the middle stays open.</summary>
internal sealed class PineRow : IScenePainting
{
    private readonly ColorRgba _body;
    private readonly ColorRgba _lit;
    private readonly Grove[] _groves;
    private readonly int _seed;
    private readonly int _rise;

    private PineRow(ColorRgba body, ColorRgba lit, int seed, int rise, Grove[] groves)
    {
        _body = body;
        _lit = lit;
        _seed = seed;
        _rise = rise;
        _groves = groves;
    }

    /// <summary>Gets the farther, paler row.</summary>
    public static PineRow Far { get; } = new(new(25, 39, 69, 255), new(36, 53, 88, 255), 101, 6,
    [
        new(0.00f, 9, 0.14f), new(0.11f, 6, 0.10f), new(0.215f, 9, 0.13f), new(0.31f, 5, 0.065f), new(0.40f, 4, 0.045f),
        new(0.50f, 3, 0.035f), new(0.60f, 5, 0.052f), new(0.685f, 6, 0.085f), new(0.80f, 8, 0.11f), new(0.90f, 5, 0.085f),
        new(0.99f, 8, 0.15f),
    ]);

    /// <summary>Gets the nearer, darker row: a few groves with open water between.</summary>
    public static PineRow Near { get; } = new(new(9, 17, 33, 255), new(24, 40, 66, 255), 503, 0,
    [
        new(0.015f, 6, 0.22f), new(0.165f, 4, 0.13f), new(0.275f, 3, 0.07f), new(0.705f, 3, 0.075f),
        new(0.87f, 4, 0.14f), new(0.985f, 6, 0.21f),
    ]);

    public ColorRgba Body => _body;

    public void Paint(ICellCanvas canvas, SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layout);
        int foot = layout.Horizon - _rise;
        canvas.Fill(layout.Left, foot, layout.Right - layout.Left, layout.Horizon - foot + 1, _body);
        for (int g = 0; g < _groves.Length; g++)
        {
            Grove grove = _groves[g];
            int x = layout.X(grove.X) - (grove.Trees * 4);
            for (int i = 0; i < grove.Trees; i++)
            {
                int seed = _seed + (g * 100) + i;

                // Tallest in the middle of the grove, with a short tree at its edges.
                float place = 1f - (MathF.Abs(i + 0.5f - (grove.Trees * 0.5f)) / grove.Trees);
                float tall = grove.Tall * (0.35f + (0.75f * place)) * (0.7f + (0.55f * CellHash.Value(seed, 1)));
                int height = Math.Max(7, (int)(layout.Rows * tall));
                PineShape.Draw(canvas, x, foot + CellHash.Range(seed, 2, 0, 2), height, CellHash.Range(seed, 3, 0, PineShape.Shapes - 1), seed, _body, _lit);
                x += CellHash.Range(seed, 4, 5, 10) + (height / 10);
            }
        }

        // Low brush hides the trunks' feet along the water.
        for (int bx = layout.Left; bx < layout.Right; bx++)
        {
            int brush = 1 + (int)(CellHash.Value(bx / 3, _seed + 5) * 3f) + (bx % 2);
            canvas.Fill(bx, layout.Horizon - brush, 1, brush, _body);
        }
    }

    private readonly record struct Grove(float X, int Trees, float Tall);
}
