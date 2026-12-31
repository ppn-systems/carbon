// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Rift;

namespace Carbon.Desktop.Rendering.World.Underground.Motherlode;

/// <summary>
/// The poison pools of a rift room under the toxic floor rule (ADR-106 D5): on the ground, where the server's layout puts
/// them, in cells of two greens with a broken rim and slow bubbles, faint enough that a figure in one stays the brighter.
/// Allocation-free.
/// </summary>
internal static class RiftPools
{
    private const int Bubbles = 5;
    private const float BubbleSeconds = 2.6f;

    private static readonly ColorRgba s_deep = new(0x2F, 0x6B, 0x2A, 0x70);
    private static readonly ColorRgba s_pale = new(0x78, 0xB0, 0x2C, 0x58);
    private static readonly ColorRgba s_rim = new(0xA6, 0xD6, 0x4A, 0xC0);
    private static readonly ColorRgba s_bubble = new(0xC8, 0xEE, 0x72, 0xB0);

    /// <summary>Draws the pools of the room the player stands in, while the rule holds.</summary>
    public static void Draw(GeometryBatch batch, in RiftView rift, Vector2 player, float tileSize, float time, bool reduceMotion)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!rift.IsRunning ||
            (rift.FirstModifier != RiftModifier.ToxicFloor && rift.SecondModifier != RiftModifier.ToxicFloor) ||
            !RiftArenaLayout.TryGetRoom((int)MathF.Floor(player.X / tileSize), (int)MathF.Floor(player.Y / tileSize), out int zone, out int room))
        {
            return;
        }

        (int originX, int originY) = RiftArenaLayout.GetOrigin(zone, room);
        float radius = RiftArenaLayout.PoolRadiusTiles * tileSize;
        for (int i = 0; i < RiftArenaLayout.PoolCount; i++)
        {
            (float x, float y) = RiftArenaLayout.GetPoolOffset(i);
            Pool(batch, new Vector2((originX + x) * tileSize, (originY + y) * tileSize), radius, i, reduceMotion ? 0f : time);
        }
    }

    private static void Pool(GeometryBatch batch, Vector2 at, float radius, int pool, float time)
    {
        const float Cell = PoolCells.Cell;
        int rows = (int)(radius / Cell);
        for (int row = -rows; row < rows; row++)
        {
            int half = PoolCells.HalfRow(row, radius);
            if (half < 0)
            {
                continue;
            }

            Run(batch, at, -half, half * 2, row, s_deep);

            // A paler heart lies off to one side, its edge stepped.
            int inner = PoolCells.HalfRow(row + 2, radius * 0.62f);
            if (inner > 0)
            {
                Run(batch, at, -inner - 2, inner * 2, row, s_pale);
            }
        }

        int steps = PoolCells.RimSteps(radius);
        for (int step = 0; step < steps; step++)
        {
            if (PoolCells.TryRim(step, radius, out float x, out float y))
            {
                batch.FillRectangle(new RectangleF(at.X + x - (Cell * 0.5f), at.Y + y - (Cell * 0.5f), Cell, Cell), s_rim);
            }
        }

        for (int b = 0; b < Bubbles; b++)
        {
            float age = ((time / BubbleSeconds) + AmbientAnimator.Hash01(1301u, (pool * Bubbles) + b)) % 1f;
            float turn = AmbientAnimator.Hash01(1303u, (pool * Bubbles) + b) * MathF.Tau;
            float out01 = 0.2f + (0.55f * AmbientAnimator.Hash01(1307u, (pool * Bubbles) + b));
            Vector2 foot = at + (new Vector2(MathF.Cos(turn), MathF.Sin(turn)) * (radius * out01));
            float side = age < 0.7f ? Cell : Cell * 2f;
            batch.FillRectangle(new RectangleF(foot.X, foot.Y - (age * Cell * 2f), side, side), s_bubble);
        }
    }

    private static void Run(GeometryBatch batch, Vector2 at, int column, int columns, int row, ColorRgba color) =>
        batch.FillRectangle(
            new RectangleF(at.X + (column * PoolCells.Cell), at.Y + (row * PoolCells.Cell), columns * PoolCells.Cell, PoolCells.Cell), color);
}
