// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>
/// Collects the squares of arrivals into a buffer somebody else owns. The buffer's length is the budget: what does not fit
/// is left out.
/// </summary>
public ref struct ArrivalCells(Span<ArrivalCell> buffer)
{
    private readonly Span<ArrivalCell> _buffer = buffer;

    /// <summary>Gets how many squares have been taken.</summary>
    public int Count { get; private set; }

    /// <summary>Adds a square, unless the budget is spent or nothing of it would show.</summary>
    public void Add(Vector2 offset, float width, float height, ColorRgba colour, float alpha, ArrivalLayer layer)
    {
        if (this.Count >= _buffer.Length || alpha <= 0.02f)
        {
            return;
        }

        _buffer[this.Count++] = new ArrivalCell(offset, width, height, colour.WithAlpha((byte)(Math.Min(1f, alpha) * colour.A)), layer);
    }

    /// <summary>Adds a square of <paramref name="size"/> a side.</summary>
    public void Add(Vector2 offset, float size, ColorRgba colour, float alpha, ArrivalLayer layer) =>
        this.Add(offset, size, size, colour, alpha, layer);
}
