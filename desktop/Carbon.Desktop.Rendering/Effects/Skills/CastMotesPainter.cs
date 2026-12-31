// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The motes that close on the hand as a cast begins.</summary>
internal static class CastMotesPainter
{
    /// <summary>How long the motes close before the cast shows.</summary>
    public const float Seconds = Steps / CastFrame.StepsPerSecond;

    private const int Steps = 2;

    private const int Motes = 6;

    /// <summary>Paints the motes while the cast is gathering.</summary>
    public static void Paint(ref PixelSurface surface, in CastFrame frame, ColorRgba colour)
    {
        if (frame.Seconds >= Seconds)
        {
            return;
        }

        Vector2 hand = CastFlash.Hand(frame.Origin, frame.Aim);
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        PixelShapes shapes = new(grid, surface.Cell, hand, new Vector2(12f, 12f));
        float radius = float.Lerp(6f, 3f, frame.Step / (Steps - 1f));
        int count = surface.IsLow ? Motes / 2 : Motes;
        for (int i = 0; i < count; i++)
        {
            float angle = (i * MathF.Tau / count) + (frame.Step * 0.5f);
            Vector2 way = new(MathF.Cos(angle), MathF.Sin(angle));
            shapes.Square(hand + (way * radius), shapes.Block * 2f, 1);
            shapes.Square(hand + (way * (radius + 2f)), shapes.Block, 1);
        }

        Span<ColorRgba> inks = [colour];
        shapes.Flush(ref surface, inks);
    }
}
