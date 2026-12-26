// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>
/// Paints the end of a shot from its form, element, size and age alone, along its last way, in three steps: a hard peak, the
/// parts apart, a few cells left. An arrow or bolt splinters, venom splashes and leaves drops, an orb breaks into a ring, a
/// shard into pieces and a wave falls flat.
/// </summary>
internal static class ShotBurstPainter
{
    /// <summary>How long a burst lasts.</summary>
    public const float Seconds = 0.2f;

    private const int Steps = 3;
    private const int MaxParts = 18;

    /// <summary>Paints the burst of <paramref name="kind"/> at <paramref name="age"/> seconds.</summary>
    public static void Paint(ref PixelSurface surface, ShotKind kind, Vector2 at, Vector2 way, float age, in ShotSettings settings)
    {
        ArgumentNullException.ThrowIfNull(kind);
        if (age < 0f || age >= Seconds)
        {
            return;
        }

        int step = (int)(age / Seconds * Steps);
        float opacity = 1f;
        if (settings.ReduceMotion)
        {
            // One still picture, which fades.
            step = 1;
            opacity = 1f - (age / Seconds);
        }

        Span<Part> parts = stackalloc Part[MaxParts];
        Parts list = new(parts, way, kind.Size switch { ShotSize.Heavy => 1.5f, ShotSize.Small => 0.75f, ShotSize.Normal or _ => 1f }, settings.Low || surface.IsLow);
        ElementInks inks = ElementInks.Of(kind.Element);
        // No white peak under Reduce Flashes: the peak has the element's own colour.
        ColorRgba peak = settings.ReduceFlashes ? inks.Middle : inks.Core;
        switch (kind.Form)
        {
            case ShotForm.Arrow:
            case ShotForm.Bolt:
                Splinters(ref list, step, peak, inks, kind.Element);
                break;
            case ShotForm.Venom:
                Splash(ref list, step, peak, inks);
                break;
            case ShotForm.Orb:
                Ring(ref list, step, peak, inks);
                break;
            case ShotForm.Shard:
                Pieces(ref list, step, peak, inks);
                break;
            case ShotForm.Wave:
            default:
                Fall(ref list, step, peak, inks);
                break;
        }

        list.Flush(ref surface, at, opacity);
    }

    // A star at the head, then shafts flying on and apart, then crumbs.
    private static void Splinters(ref Parts list, int step, ColorRgba peak, ElementInks inks, Element element)
    {
        ColorRgba wood = element == Element.Plain ? new ColorRgba(180, 100, 40) : inks.Middle;
        ColorRgba steel = element == Element.Plain ? new ColorRgba(226, 232, 240) : inks.Core;
        if (step == 0)
        {
            list.Star(peak, 7);
            list.Flare(peak, 4);
            list.Line(-4f, 3f, -1, 1, 4, wood);
            list.Line(-4f, -3f, -1, -1, 4, wood);
        }
        else if (step == 1)
        {
            list.Line(3f, 4f, 1, 1, 6, wood);
            list.Line(4f, -4f, 1, -1, 6, wood);
            list.Line(-1f, 7f, 0, 1, 4, wood);
            list.Line(7f, 1f, 1, 0, 4, steel);
            list.Line(1f, -7f, 0, -1, 4, steel);
            list.Dot(-4f, -3f, 2, steel);
            list.Dot(0f, 0f, 2, wood);
        }
        else
        {
            list.Dot(7f, 8f, 3, wood);
            list.Dot(10f, -6f, 3, steel);
            list.Dot(0f, 10f, 3, wood);
            list.Dot(-3f, -10f, 2, wood);
            list.Dot(12f, 2f, 2, steel);
        }
    }

    // A blot, then drops thrown in a fan, then drops that lie.
    private static void Splash(ref Parts list, int step, ColorRgba peak, ElementInks inks)
    {
        if (step == 0)
        {
            list.Flare(inks.Middle, 6);
            list.Flare(peak, 3);
            list.Star(inks.Middle, 8);
        }
        else if (step == 1)
        {
            list.Dot(8f, 0f, 4, inks.Middle);
            list.Dot(5f, 7f, 3, inks.Middle);
            list.Dot(5f, -7f, 3, inks.Middle);
            list.Dot(-1f, 9f, 2, inks.Rim);
            list.Dot(-1f, -9f, 2, inks.Rim);
            list.Flare(inks.Rim, 3);
            list.Dot(12f, 5f, 2, inks.Core);
        }
        else
        {
            list.Flat(7f, 0f, 7, 3, inks.Middle, 3);
            list.Flat(3f, 9f, 5, 2, inks.Rim, 4);
            list.Flat(3f, -9f, 5, 2, inks.Rim, 2);
            list.Flat(0f, 0f, 4, 2, inks.Rim, 5);
            list.Flat(12f, 4f, 2, 2, inks.Middle, 2);
        }
    }

    // A full heart, then a ring, then the ring wider and broken thin.
    private static void Ring(ref Parts list, int step, ColorRgba peak, ElementInks inks)
    {
        if (step == 0)
        {
            list.Flare(inks.Middle, 7);
            list.Flare(peak, 4);
            list.Star(peak, 10);
            return;
        }

        float radius = step == 1 ? 8.5f : 12f;
        int count = step == 1 ? 10 : 8;
        for (int i = 0; i < count; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * (MathF.Tau / count));
            list.Dot(cos * radius, sin * radius, 3, step == 1 ? (i & 1) == 0 ? inks.Middle : inks.Core : inks.Middle);
        }
    }

    // Sharp pieces: each a long sliver along its own flight.
    private static void Pieces(ref Parts list, int step, ColorRgba peak, ElementInks inks)
    {
        if (step == 0)
        {
            list.Flare(peak, 5);
            list.Star(peak, 11);
            list.Star(inks.Middle, 6);
        }
        else if (step == 1)
        {
            list.Line(5f, 4f, 1, 1, 7, inks.Middle);
            list.Line(5f, -4f, 1, -1, 7, inks.Core);
            list.Line(8f, 0f, 1, 0, 5, inks.Middle);
            list.Line(-2f, 6f, 0, 1, 5, inks.Rim);
            list.Line(-2f, -6f, 0, -1, 5, inks.Middle);
            list.Flare(inks.Core, 2);
        }
        else
        {
            list.Dot(13f, 10f, 3, inks.Middle);
            list.Dot(13f, -10f, 3, inks.Core);
            list.Dot(0f, 12f, 3, inks.Middle);
            list.Dot(0f, -12f, 3, inks.Rim);
            list.Dot(15f, 0f, 2, inks.Middle);
        }
    }

    // The wave rears, breaks over and lies flat, wider every step. It falls down the screen whichever way it flew.
    private static void Fall(ref Parts list, int step, ColorRgba peak, ElementInks inks)
    {
        if (step == 0)
        {
            list.Flat(2f, 0f, 5, 13, inks.Middle, -2);
            list.Flat(2f, 0f, 9, 5, inks.Middle, -6);
            list.Flat(3f, 0f, 3, 9, peak, -3);
            list.Flat(-3f, -6f, 3, 3, inks.Core, -3);
            list.Flat(-3f, 6f, 3, 3, inks.Core, -3);
        }
        else if (step == 1)
        {
            list.Flat(3f, 0f, 19, 4, inks.Middle, 3);
            list.Flat(3f, 0f, 13, 2, inks.Core, 1);
            list.Flat(0f, 12f, 3, 3, inks.Middle, 0);
            list.Flat(0f, -12f, 3, 3, inks.Middle, 0);
            list.Flat(6f, 4f, 2, 2, peak, -5);
            list.Flat(6f, -4f, 2, 2, peak, -4);
        }
        else
        {
            list.Flat(4f, 0f, 15, 2, inks.Middle, 6);
            list.Flat(4f, 12f, 7, 2, inks.Rim, 5);
            list.Flat(4f, -12f, 7, 2, inks.Rim, 5);
            list.Flat(2f, 6f, 3, 2, inks.Middle, 8);
        }
    }

    private readonly record struct Part(int X, int Y, int Width, int Height, ColorRgba Colour);

    // Gathers the parts in the frame of the shot's way, then paints their shadows and the parts over them.
    private ref struct Parts(Span<ShotBurstPainter.Part> parts, Vector2 way, float scale, bool low)
    {
        private readonly Span<Part> _parts = parts;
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
            this.Add(new Part(x - (cells / 2), y - (cells / 2), cells, cells, colour));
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
                this.Add(new Part(sx < 0 ? x - cells + 1 : x, sy < 0 ? y - cells + 1 : y, width, height, colour));
                return;
            }

            // Two blocks that meet at their corners read as a slant.
            int half = Math.Max(2, cells / 2);
            this.Add(new Part(x, y, half, half, colour));
            this.Add(new Part(x + (sx * half), y + (sy * half), half - 1, half - 1, colour));
        }

        // A four-pointed star: two bars.
        public void Star(ColorRgba colour, int reach)
        {
            int arm = Math.Max(2, (int)MathF.Round(reach * scale));
            this.Add(new Part(-arm, -1, arm * 2, 2, colour));
            this.Add(new Part(-1, -arm, 2, arm * 2, colour));
        }

        // A solid diamond at the heart: two crossed blocks.
        public void Flare(ColorRgba colour, int reach)
        {
            int arm = Math.Max(1, (int)MathF.Round(reach * scale));
            int narrow = Math.Max(1, arm * 3 / 5);
            this.Add(new Part(-arm, -narrow, arm * 2, narrow * 2, colour));
            this.Add(new Part(-narrow, -arm, narrow * 2, arm * 2, colour));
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
            this.Add(new Part(x - (across / 2), y - (tall / 2) + (int)MathF.Round(drop * scale), across, tall, colour));
        }

        public readonly void Flush(ref PixelSurface surface, Vector2 at, float opacity)
        {
            int cx = (int)MathF.Round(at.X / surface.Cell);
            int cy = (int)MathF.Round(at.Y / surface.Cell);
            // A dark shadow a cell below and right keeps pale parts on snow and sand.
            ColorRgba shadow = ShotPalette.Outline.WithAlpha((byte)(170f * opacity));
            for (int i = 0; i < _count; i++)
            {
                ref readonly Part part = ref _parts[i];
                surface.Fill(cx + part.X + 1, cy + part.Y + 1, part.Width, part.Height, shadow);
            }

            for (int i = 0; i < _count; i++)
            {
                ref readonly Part part = ref _parts[i];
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

        private void Add(in Part part)
        {
            if (_count < _parts.Length)
            {
                _parts[_count++] = part;
            }
        }
    }
}
