// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Desktop.Rendering.World.Shots.Shapes;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>
/// The parts of one burst, gathered in the frame of the shot's way, then painted: their shadows and the parts over them.
/// </summary>
internal ref struct BurstParts(Span<BurstPart> parts, Vector2 way, float scale, bool low)
{
    private readonly Span<BurstPart> _parts = parts;
    private readonly Vector2 _way = way.LengthSquared() > 1e-4f ? Vector2.Normalize(way) : Vector2.UnitX;
    private int _count;
    private int _offered;

    public void Dot(float forward, float side, int size, ColorRgba colour)
    {
        // Half the parts on Low; the first of each burst, its heart, always shows.
        if (low && (_offered++ & 1) == 1)
        {
            return;
        }

        int cells = Math.Max(1, (int)MathF.Round(size * scale));
        (int x, int y) = this.Turn(forward, side);
        this.Add(new BurstPart(x - (cells / 2), y - (cells / 2), cells, cells, colour));
    }

    // A sliver of `length` cells, two thick, stepping by (stepForward, stepSide) in the frame of the way.
    public void Line(float forward, float side, int stepForward, int stepSide, int length, ColorRgba colour)
    {
        if (low && (_offered++ & 1) == 1)
        {
            return;
        }

        (int x, int y) = this.Turn(forward, side);
        Vector2 along = this.Rotate(stepForward, stepSide);
        int sx = MathF.Abs(along.X) < 0.38f ? 0 : MathF.Sign(along.X);
        int sy = MathF.Abs(along.Y) < 0.38f ? 0 : MathF.Sign(along.Y);
        int cells = Math.Max(2, (int)MathF.Round(length * scale));
        if (sx == 0 || sy == 0)
        {
            int width = sx == 0 ? 2 : cells;
            int height = sy == 0 ? 2 : cells;
            this.Add(new BurstPart(sx < 0 ? x - cells + 1 : x, sy < 0 ? y - cells + 1 : y, width, height, colour));
            return;
        }

        // Two blocks that meet at their corners read as a slant.
        int half = Math.Max(2, cells / 2);
        this.Add(new BurstPart(x, y, half, half, colour));
        this.Add(new BurstPart(x + (sx * half), y + (sy * half), half - 1, half - 1, colour));
    }

    // A four-pointed star: two bars.
    public void Star(ColorRgba colour, int reach)
    {
        int arm = Math.Max(2, (int)MathF.Round(reach * scale));
        this.Add(new BurstPart(-arm, -1, arm * 2, 2, colour));
        this.Add(new BurstPart(-1, -arm, 2, arm * 2, colour));
    }

    // A solid diamond at the heart: two crossed blocks.
    public void Flare(ColorRgba colour, int reach)
    {
        int arm = Math.Max(1, (int)MathF.Round(reach * scale));
        int narrow = Math.Max(1, arm * 3 / 5);
        this.Add(new BurstPart(-arm, -narrow, arm * 2, narrow * 2, colour));
        this.Add(new BurstPart(-narrow, -arm, narrow * 2, arm * 2, colour));
    }

    // A level block, `width` across the screen: what a falling wave lies down as. `drop` moves it down the screen.
    public void Flat(float forward, float side, int width, int height, ColorRgba colour, int drop)
    {
        if (low && (_offered++ & 1) == 1)
        {
            return;
        }

        int across = Math.Max(1, (int)MathF.Round(width * scale));
        int tall = Math.Max(1, (int)MathF.Round(height * scale));
        (int x, int y) = this.Turn(forward, side);
        this.Add(new BurstPart(x - (across / 2), y - (tall / 2) + (int)MathF.Round(drop * scale), across, tall, colour));
    }

    public readonly void Flush(ref PixelSurface surface, Vector2 at, float opacity)
    {
        int cx = (int)MathF.Round(at.X / surface.Cell);
        int cy = (int)MathF.Round(at.Y / surface.Cell);
        // A dark shadow a cell below and right keeps pale parts on snow and sand.
        ColorRgba shadow = ShotPalette.Outline.WithAlpha((byte)(170f * opacity));
        for (int i = 0; i < _count; i++)
        {
            ref readonly BurstPart part = ref _parts[i];
            surface.Fill(cx + part.X + 1, cy + part.Y + 1, part.Width, part.Height, shadow);
        }

        for (int i = 0; i < _count; i++)
        {
            ref readonly BurstPart part = ref _parts[i];
            surface.Fill(cx + part.X, cy + part.Y, part.Width, part.Height, part.Colour.WithAlpha((byte)(part.Colour.A * opacity)));
        }
    }

    private readonly Vector2 Rotate(float forward, float side) =>
        new((forward * _way.X) - (side * _way.Y), (forward * _way.Y) + (side * _way.X));

    private readonly (int X, int Y) Turn(float forward, float side)
    {
        Vector2 turned = this.Rotate(forward * scale, side * scale);
        return ((int)MathF.Round(turned.X), (int)MathF.Round(turned.Y));
    }

    private void Add(in BurstPart part)
    {
        if (_count < _parts.Length)
        {
            _parts[_count++] = part;
        }
    }
}
