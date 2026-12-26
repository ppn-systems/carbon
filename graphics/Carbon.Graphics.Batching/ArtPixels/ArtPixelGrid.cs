// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Graphics.Batching.ArtPixels;

/// <summary>
/// The squares of screen pixels a low-resolution picture is made of: where they lie on a window of a size, and how a
/// transform that draws onto the window is turned into one that draws onto the picture, one texel a square. The grid starts
/// at the top left corner of the window. The picture's first row is the window's top, so it is blown up as it lies.
/// </summary>
/// <param name="Width">Window width in screen pixels.</param>
/// <param name="Height">Window height in screen pixels.</param>
/// <param name="Cell">The side of one square in screen pixels, at least 1.</param>
public readonly record struct ArtPixelGrid(int Width, int Height, int Cell)
{
    /// <summary>Gets the columns that cover the window; the last may reach past it.</summary>
    public int Columns => Math.Max(1, (this.Width + this.Cell - 1) / Math.Max(1, this.Cell));

    /// <summary>Gets the rows that cover the window; the last may reach past it.</summary>
    public int Rows => Math.Max(1, (this.Height + this.Cell - 1) / Math.Max(1, this.Cell));

    /// <summary>Returns <paramref name="toWindow"/>, which maps to the window's clip space, as a map to the picture's.</summary>
    public Matrix4x4 Projection(in Matrix4x4 toWindow)
    {
        float x = this.Width / (float)(this.Columns * this.Cell);
        float y = this.Height / (float)(this.Rows * this.Cell);
        Matrix4x4 onto = new(
            x, 0f, 0f, 0f,
            0f, -y, 0f, 0f,
            0f, 0f, 1f, 0f,
            x - 1f, y - 1f, 0f, 1f);
        return toWindow * onto;
    }

    /// <summary>Returns the screen pixel <paramref name="point"/> of a space <paramref name="toWindow"/> maps lands on.</summary>
    public Vector2 ToScreen(Vector2 point, in Matrix4x4 toWindow) => new(
        ((toWindow.M11 * point.X) + toWindow.M41 + 1f) * this.Width * 0.5f,
        (1f - ((toWindow.M22 * point.Y) + toWindow.M42)) * this.Height * 0.5f);

    /// <summary>Returns <paramref name="point"/> moved to the nearest corner of a square.</summary>
    public Vector2 Snap(Vector2 point, in Matrix4x4 toWindow)
    {
        if (toWindow.M11 == 0f || toWindow.M22 == 0f)
        {
            return point;
        }

        Vector2 screen = this.ToScreen(point, in toWindow);
        float x = MathF.Round(screen.X / this.Cell) * this.Cell;
        float y = MathF.Round(screen.Y / this.Cell) * this.Cell;
        return new Vector2(
            ((x * 2f / this.Width) - 1f - toWindow.M41) / toWindow.M11,
            (1f - (y * 2f / this.Height) - toWindow.M42) / toWindow.M22);
    }

    /// <summary>Gets the length, in the space <paramref name="toWindow"/> maps, of one square.</summary>
    public float CellLength(in Matrix4x4 toWindow)
    {
        float perUnit = MathF.Abs(toWindow.M11) * this.Width * 0.5f;
        return perUnit > 0f ? this.Cell / perUnit : 0f;
    }
}
