// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The flame burst: tongues of fire, then falling-off embers.</summary>
internal static class FlameBurstPainter
{
    private const float TongueSeconds = 0.22f;
    private const float EmberSeconds = 0.35f;
    private const int Tongues = 9;
    private const int Embers = 14;

    /// <summary>The colour of the motes that gather before this skill.</summary>
    public static readonly ColorRgba Mote = new(249, 115, 22);

    /// <summary>Paints tongues racing out of the focus, then the embers they leave.</summary>
    public static void Paint(ref PixelSurface surface, in CastFrame frame)
    {
        float time = frame.Timeline(TongueSeconds + EmberSeconds);
        Vector2 centre = frame.Origin + new Vector2(0f, -7f) + (frame.Aim * 16f);
        ColorRgba middle = Mote;
        Span<ColorRgba> inks = [new ColorRgba(185, 28, 28), middle, surface.IsLow ? middle : new ColorRgba(255, 243, 176)];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        PixelShapes shapes = new(grid, surface.Cell, centre, new Vector2(62f, 70f));
        float block = shapes.Block;

        if (time < TongueSeconds)
        {
            float k = 0.35f + (0.65f * (time / TongueSeconds));
            for (int i = 0; i < Tongues; i++)
            {
                float angle = frame.Angle + ((i - (Tongues / 2)) * 0.47f);
                Vector2 way = new(MathF.Cos(angle), MathF.Sin(angle));
                float length = 34f + (14f * PixelShapes.Noise(3u, i));
                float head = length * k;
                float tail = MathF.Max(3f, head - 22f);
                shapes.Line(centre + (way * tail), centre + (way * head), block, 7f, 1);
                shapes.Line(centre + (way * (tail + 4f)), centre + (way * (head - 2f)), block, 4f, 2);
                shapes.Square(centre + (way * (head - 3.5f)), 3f, 3);
            }

            // A diamond of heat at the hand.
            shapes.Triangle(centre + new Vector2(-8f, 0f), centre + new Vector2(0f, -8f), centre + new Vector2(8f, 0f), 2);
            shapes.Triangle(centre + new Vector2(-8f, 0f), centre + new Vector2(0f, 8f), centre + new Vector2(8f, 0f), 2);
            shapes.Triangle(centre + new Vector2(-4.5f, 0f), centre + new Vector2(0f, -4.5f), centre + new Vector2(4.5f, 0f), 3);
            shapes.Triangle(centre + new Vector2(-4.5f, 0f), centre + new Vector2(0f, 4.5f), centre + new Vector2(4.5f, 0f), 3);
        }
        else
        {
            float life = Math.Clamp((time - TongueSeconds) / EmberSeconds, 0f, 1f);
            int count = surface.IsLow ? Embers / 2 : Embers;
            for (int i = 0; i < count; i++)
            {
                float angle = frame.Angle + ((PixelShapes.Noise(5u, i) - 0.5f) * 4.4f);
                float distance = 24f + (26f * PixelShapes.Noise(9u, i)) + (10f * life);
                Vector2 at = centre + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance);
                at.Y -= life * (8f + (16f * PixelShapes.Noise(13u, i)));
                float age = life + (0.35f * PixelShapes.Noise(17u, i));
                byte ink = age < 0.45f ? (byte)3 : age < 0.85f ? (byte)2 : (byte)1;
                shapes.Square(at, age < 0.7f ? 4.5f : 3f, ink);
                if (age < 0.5f)
                {
                    shapes.Square(at + new Vector2(0f, 3f), block, 1);
                }
            }
        }

        shapes.Flush(ref surface, inks, frame.Opacity);
    }
}
