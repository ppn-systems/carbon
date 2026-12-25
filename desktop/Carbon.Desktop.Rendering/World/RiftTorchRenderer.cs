// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Rift;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// The torches that light a rift room, so its monsters and floor stay readable under the dungeon dark. Decoration of the
/// client only, with no collision: a tall flame on a post and a broad pale pool of light. Allocation-free.
/// </summary>
internal static class RiftTorchRenderer
{
    /// <summary>Torches of one room.</summary>
    public const int Count = 6;

    // A torch's own light barely lifts the dungeon dark across a room this wide; each one adds a broad, soft pool, so
    // floor, heroes and monsters read everywhere and only the corners stay dark.
    private const float PoolRadius = 360f;
    private const float PoolIntensity = 0.85f;

    // The flame keeps a small warm glow of its own; at a full torch's strength it washes the floor yellow.
    private const float FlameShare = 0.3f;
    private const int Near = 4;
    private const int Far = RiftArenaLayout.RoomSize - 1 - Near;
    private const int Middle = RiftArenaLayout.RoomSize / 2;
    private const int PostColumns = 2;
    private const int PostRows = 9;

    private static readonly ColorRgba s_pool = new(0xDC, 0xE8, 0xDC, 255);
    private static readonly ColorRgba s_post = new(0x2B, 0x24, 0x20);

    /// <summary>Writes the torch tiles of the room the player stands in during a run.</summary>
    /// <returns><see cref="Count"/>, or 0 outside a running rift.</returns>
    public static int CopyTorches(in RiftView rift, Vector2 player, float tileSize, Span<(int Tx, int Ty)> torches)
    {
        if (!rift.IsRunning ||
            !RiftArenaLayout.TryGetRoom((int)MathF.Floor(player.X / tileSize), (int)MathF.Floor(player.Y / tileSize), out int zone, out int room))
        {
            return 0;
        }

        (int x, int y) = RiftArenaLayout.GetOrigin(zone, room);
        torches[0] = (x + Near, y + Near);
        torches[1] = (x + Far, y + Near);
        torches[2] = (x + Near, y + Middle);
        torches[3] = (x + Far, y + Middle);
        torches[4] = (x + Near, y + Far);
        torches[5] = (x + Far, y + Far);
        return Count;
    }

    /// <summary>Draws the torches of that room and adds their lights.</summary>
    public static void Draw(
        GeometryBatch batch, in RiftView rift, Vector2 player, List<PointLight> lights, float tileSize,
        in RectangleF view, in FireScene scene)
    {
        ArgumentNullException.ThrowIfNull(batch);
        Span<(int Tx, int Ty)> torches = stackalloc (int, int)[Count];
        int count = CopyTorches(in rift, player, tileSize, torches);
        if (count == 0 || !StationLights.TryGet(StructureKind.StandingTorch, out StationLight flameLight))
        {
            return;
        }

        float cell = scene.Cell;
        for (int i = 0; i < count; i++)
        {
            (int tx, int ty) = torches[i];
            Vector2 foot = new((tx + 0.5f) * tileSize, (ty + 1f) * tileSize);
            Vector2 post = WildPixels.Snap(foot - new Vector2(cell * PostColumns * 0.5f, cell * PostRows), cell);
            WildPixels.Block(batch, post, 0, 0, PostColumns, PostRows, s_post, cell);

            float seed = AmbientAnimator.Hash01(907u, i);
            Vector2 flame = new(foot.X, post.Y + cell);
            PixelFlame.Draw(batch, FlameShape.RiftTorch, flame, cell, PixelFlame.PictureAt(scene.Time, seed, scene.Still), lean: false, low: false);
            if (scene.CollectLights)
            {
                lights.Add(new PointLight(new Vector2((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize), PoolRadius, s_pool, PoolIntensity));
                StationLights.Shine(lights, in flameLight, flame - new Vector2(0f, cell * 6f), scene.Time, seed, scene.SteadyLight, in view, FlameShare);
            }
        }
    }
}
