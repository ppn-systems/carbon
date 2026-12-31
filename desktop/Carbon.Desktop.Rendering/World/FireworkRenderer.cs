// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Paints a firework (<see cref="FireworkShape"/>) in cells of the world grid: a trail that rises, then a burst of sparks
/// with their tails. Drawn after the lighting. Allocation-free.
/// </summary>
internal static class FireworkRenderer
{
    private static readonly (ColorRgba Outer, ColorRgba Inner)[] s_colors =
    [
        (new(248, 81, 73, 255), new(255, 214, 102, 255)),
        (new(255, 196, 61, 255), new(255, 244, 200, 255)),
        (new(147, 112, 255, 255), new(120, 220, 255, 255)),
        (new(255, 138, 30, 255), new(130, 255, 120, 255)),
        (new(80, 220, 130, 255), new(255, 96, 96, 255)),
    ];

    /// <summary>Gets the colour the burst of a firework of <paramref name="kind"/> lights the ground in.</summary>
    public static ColorRgba LightColour(byte kind) => Colours(kind).Outer;

    /// <summary>Draws one firework.</summary>
    public static void Draw(GeometryBatch batch, in FireworkView shot, bool reduceFlashes)
    {
        (ColorRgba outer, ColorRgba inner) = Colours(shot.Kind);
        PixelSurface surface = new(batch);
        if (shot.AgeSeconds < FireworkView.RiseSeconds)
        {
            for (int i = 0; i < FireworkShape.TrailCells; i++)
            {
                ColorRgba colour = i == 0 ? inner : outer.WithAlpha((byte)(210 - (i * 40)));
                Cell(ref surface, FireworkShape.Trail(shot.Position, shot.AgeSeconds, i), i == 0 ? 2 : 1, colour);
            }

            return;
        }

        float t = FireworkShape.Burst(shot.AgeSeconds);
        float strength = reduceFlashes ? 0.5f : 1f;
        for (int i = 0; i < FireworkShape.Sparks; i++)
        {
            float opacity = FireworkShape.Opacity(i, t) * strength;
            if (opacity <= 0f)
            {
                continue;
            }

            ColorRgba colour = (i & 1) == 0 ? outer : inner;
            for (int tail = FireworkShape.TailCells; tail > 0; tail--)
            {
                Cell(ref surface, FireworkShape.Spark(shot.Position, shot.Kind, i, MathF.Max(0f, t - (tail * 0.06f))), tail == 1 ? 2 : 1,
                    colour.WithAlpha((byte)(255f * opacity * (1f - (tail * 0.25f)))));
            }

            Cell(ref surface, FireworkShape.Spark(shot.Position, shot.Kind, i, t), t < 0.45f ? 3 : 2, colour.WithAlpha((byte)(255f * opacity)));
        }
    }

    private static (ColorRgba Outer, ColorRgba Inner) Colours(byte kind) => s_colors[Math.Clamp(kind - 1, 0, s_colors.Length - 1)];

    private static void Cell(ref PixelSurface surface, Vector2 at, int size, ColorRgba colour) =>
        surface.Fill((int)MathF.Round((at.X / surface.Cell) - (size * 0.5f)), (int)MathF.Round((at.Y / surface.Cell) - (size * 0.5f)), size, size, colour);
}
