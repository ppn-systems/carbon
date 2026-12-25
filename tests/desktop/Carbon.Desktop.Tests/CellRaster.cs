// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu.Backdrop;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Tests;

/// <summary>The title scene painted into memory, one value per visible cell, blended as the GPU blends it.</summary>
internal sealed class CellRaster(SceneLayout layout) : ICellCanvas
{
    private readonly float[] _color = new float[layout.Columns * layout.Rows * 3];
    private readonly bool[] _painted = new bool[layout.Columns * layout.Rows];

    public int Offset { get; set; }

    public bool Additive { get; set; }

    public float Alpha { get; set; } = 1f;

    public void Fill(int x, int y, int width, int height, ColorRgba color)
    {
        float a = color.A / 255f * this.Alpha;
        for (int row = Math.Max(0, y); row < Math.Min(layout.Rows, y + height); row++)
        {
            for (int column = Math.Max(0, x + this.Offset); column < Math.Min(layout.Columns, x + this.Offset + width); column++)
            {
                int i = ((row * layout.Columns) + column) * 3;
                float keep = this.Additive ? 1f : 1f - a;
                _color[i] = (_color[i] * keep) + (color.R * a);
                _color[i + 1] = (_color[i + 1] * keep) + (color.G * a);
                _color[i + 2] = (_color[i + 2] * keep) + (color.B * a);
                _painted[(row * layout.Columns) + column] = true;
            }
        }
    }

    public bool IsPainted(int x, int y) => _painted[(y * layout.Columns) + x];

    public float Brightness(int x, int y)
    {
        int i = ((y * layout.Columns) + x) * 3;
        return Luminance(_color[i], _color[i + 1], _color[i + 2]);
    }

    public static float Luminance(float r, float g, float b) => (0.2126f * r) + (0.7152f * g) + (0.0722f * b);

    /// <summary>Paints every layer that needs no art, in the order the menu draws them.</summary>
    public void Paint(SceneMoment moment, float pointer = 0f, Func<SceneLayer, bool>? skip = null)
    {
        foreach (SceneLayer layer in TitleScene.Layers)
        {
            if (skip?.Invoke(layer) == true)
            {
                continue;
            }

            this.Offset = -(int)MathF.Round(pointer * layer.Depth);
            this.Additive = layer.Kind == SceneLayerKind.Light;
            this.Alpha = layer.Kind == SceneLayerKind.DuskStill ? moment.Dusk : 1f;
            layer.Painting?.Paint(this, layout);
            layer.Part?.Draw(this, layout, in moment);
        }
    }
}
