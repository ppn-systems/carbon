// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>A prop as runs of cells, made once.</summary>
internal sealed class PixelSprite
{
    private readonly Run[] _runs;

    public PixelSprite(Run[] runs) => _runs = runs;

    public void Paint(in StageCanvas canvas, int column, int row)
    {
        for (int i = 0; i < _runs.Length; i++)
        {
            ref readonly Run run = ref _runs[i];
            canvas.Fill(column + run.Column, row + run.Row, run.Length, 1, run.Color);
        }
    }

    internal readonly record struct Run(int Column, int Row, int Length, ColorRgba Color);
}
