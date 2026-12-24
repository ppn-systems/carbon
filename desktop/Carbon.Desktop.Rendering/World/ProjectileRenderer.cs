// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Draws projectiles in pixels, with their tails and lights: an outlined arrow, or an orb whose white core pulses. What a
/// shot is comes from its archetype; nothing tells the client where it lands, so there is no landing effect.
/// </summary>
internal static class ProjectileRenderer
{
    /// <summary>Seconds the core of a bolt holds each size.</summary>
    public const float PulseSeconds = 0.08f;

    private const int TailBlocks = 6;
    private const int LowTailBlocks = 3;

    public static void Draw(GeometryBatch batch, in RemoteEntityView proj, List<PointLight> lights, float animTime)
    {
        Vector2 pos = proj.Position + new Vector2(0f, -8f);
        PixelSurface surface = new(batch);
        Paint(ref surface, pos, proj.Velocity, proj.ArchetypeId, animTime);
        AppendLight(lights, pos, proj.ArchetypeId);
    }

    /// <summary>Paints one projectile at <paramref name="pos"/> flying along <paramref name="velocity"/>.</summary>
    internal static void Paint(ref PixelSurface surface, Vector2 pos, Vector2 velocity, ushort archetypeId, float animTime)
    {
        Vector2 way = velocity.LengthSquared() > 1e-4f ? Vector2.Normalize(velocity) : Vector2.UnitX;
        switch (archetypeId)
        {
            case 2: // Arcane bolt
                Bolt(ref surface, pos, way, animTime, new ColorRgba(12, 74, 110), new ColorRgba(56, 189, 248), new ColorRgba(255, 255, 255));
                break;
            case 4: // Dark bolt
                Bolt(ref surface, pos, way, animTime, new ColorRgba(59, 7, 100), new ColorRgba(147, 51, 234), new ColorRgba(255, 255, 255));
                break;
            case 6: // Shaman hex bolt
                Bolt(ref surface, pos, way, animTime, new ColorRgba(112, 26, 117), new ColorRgba(217, 70, 239), new ColorRgba(255, 255, 255));
                break;
            case 3: // Crystal arrow
                Arrow(ref surface, pos, way, new ColorRgba(34, 211, 238), new ColorRgba(224, 242, 254));
                break;
            case 5: // Bone arrow
                Arrow(ref surface, pos, way, new ColorRgba(226, 232, 240), new ColorRgba(244, 63, 94));
                break;
            default: // 1: hunting arrow
                Arrow(ref surface, pos, way, new ColorRgba(180, 83, 9), new ColorRgba(241, 245, 249));
                break;
        }
    }

    private static void AppendLight(List<PointLight> lights, Vector2 pos, ushort archetypeId)
    {
        switch (archetypeId)
        {
            case 2:
                lights.Add(new PointLight(pos, 48f, new ColorRgba(56, 189, 248), 0.55f));
                break;
            case 4:
                lights.Add(new PointLight(pos, 42f, new ColorRgba(192, 132, 252), 0.45f));
                break;
            case 6:
                lights.Add(new PointLight(pos, 52f, new ColorRgba(217, 70, 239), 0.55f));
                break;
            case 3:
                lights.Add(new PointLight(pos, 36f, new ColorRgba(34, 211, 238), 0.35f));
                break;
            default: // Plain arrows do not glow.
                break;
        }
    }

    // Six cells long: a four-cell shaft, a pointed head, and a dark outline all round.
    private static void Arrow(ref PixelSurface surface, Vector2 pos, Vector2 way, ColorRgba shaft, ColorRgba head)
    {
        float cell = surface.Cell;
        Tail(ref surface, pos - (way * (cell * 3f)), way, shaft);
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        PixelShapes shapes = new(grid, cell, pos, new Vector2(cell * 6f, cell * 6f));
        Vector2 side = new(-way.Y, way.X);
        shapes.Line(pos - (way * (cell * 2.5f)), pos + (way * cell), cell, cell, 2);
        shapes.Triangle(
            pos + (way * (cell * 3.4f)),
            pos + (way * (cell * 0.6f)) + (side * (cell * 1.7f)),
            pos + (way * (cell * 0.6f)) - (side * (cell * 1.7f)),
            3);
        shapes.Outline(1);
        ReadOnlySpan<ColorRgba> inks = [new ColorRgba(31, 19, 8), shaft, head];
        shapes.Flush(ref surface, inks);
    }

    // A five-by-five orb: rim, middle and a white core that grows and shrinks by one cell.
    private static void Bolt(
        ref PixelSurface surface,
        Vector2 pos,
        Vector2 way,
        float animTime,
        ColorRgba rim,
        ColorRgba middle,
        ColorRgba core)
    {
        float cell = surface.Cell;
        Tail(ref surface, pos - (way * (cell * 2f)), way, middle);
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        PixelShapes shapes = new(grid, cell, pos, new Vector2(cell * 5f, cell * 5f));
        Vector2 centre = new((MathF.Floor(pos.X / cell) + 0.5f) * cell, (MathF.Floor(pos.Y / cell) + 0.5f) * cell);
        shapes.Box(centre, cell * 5f, cell * 3f, 1);
        shapes.Box(centre, cell * 3f, cell * 5f, 1);
        shapes.Box(centre, cell * 3f, cell * 3f, 2);
        shapes.Square(centre, cell, 3);
        if ((int)(animTime / PulseSeconds) % 2 == 0)
        {
            shapes.Box(centre, cell * 3f, cell, 3);
            shapes.Box(centre, cell, cell * 3f, 3);
        }

        ReadOnlySpan<ColorRgba> inks = [rim, middle, surface.IsLow ? middle : core];
        shapes.Flush(ref surface, inks);
    }

    // Blocks from three cells down to one, fading, behind the shot.
    private static void Tail(ref PixelSurface surface, Vector2 from, Vector2 way, ColorRgba colour)
    {
        float cell = surface.Cell;
        int count = surface.IsLow ? LowTailBlocks : TailBlocks;
        for (int i = count - 1; i >= 0; i--)
        {
            float t = i / (float)(count - 1);
            int size = (int)MathF.Round(float.Lerp(3f, 1f, t));
            Vector2 at = from - (way * (cell * (2f + (i * 2.5f))));
            int x = (int)MathF.Round((at.X / cell) - (size * 0.5f));
            int y = (int)MathF.Round((at.Y / cell) - (size * 0.5f));
            surface.Fill(x, y, size, size, colour.WithAlpha((byte)float.Lerp(200f, 30f, t)));
        }
    }
}
