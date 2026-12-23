// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Rift;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// The poison pools of a rift room under the toxic floor rule (ADR-106 D5): on the ground, where the server's layout puts
/// them. Allocation-free.
/// </summary>
internal static class RiftPoolRenderer
{
    private static readonly ColorRgba s_fill = new(132, 204, 22, 96);
    private static readonly ColorRgba s_rim = new(190, 242, 100, 200);

    /// <summary>Draws the pools of the room the player stands in, while the rule holds.</summary>
    public static void Draw(GeometryBatch batch, in RiftView rift, Vector2 player, float tileSize, float time)
    {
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
            Vector2 at = new((originX + x) * tileSize, (originY + y) * tileSize);
            batch.FillCircle(at, radius, s_fill, 32);
            batch.DrawCircle(at, radius * (0.55f + (0.08f * MathF.Sin((time * 2f) + i))), s_rim with { A = 90 }, 32, 2f);
            batch.DrawCircle(at, radius, s_rim, 32, 2.5f);
        }
    }
}
