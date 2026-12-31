// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Desktop.Rendering.World.Structures.Lighting;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Rift;
using Carbon.Maps.Tower;
using Carbon.Primitives.Math;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>
/// The torches of an arena, of a rift room and of a tower floor alike: they hang on the place, not on a run. Decoration of
/// the client only, with no collision. Allocation-free.
/// </summary>
internal static class ArenaTorches
{
    /// <summary>Torches of one arena.</summary>
    public const int Count = 6;

    private const int Near = 4;
    private const int Far = TowerArenaLayout.ArenaSize - 1 - Near;
    private const int Middle = TowerArenaLayout.ArenaSize / 2;
    private const int PostColumns = 2;
    private const int PostRows = 9;

    private static readonly ColorRgba s_post = new(0x2B, 0x24, 0x20);
    private static readonly StationLight s_light = new(Vector2.Zero, 200f, 0.75f, new ColorRgba(0xFF, 0xB7, 0x66), 0.08f);

    /// <summary>Writes the torch tiles of the arena the player stands in.</summary>
    /// <returns><see cref="Count"/>, or 0 where no arena is.</returns>
    public static int CopyTorches(UndergroundPlace place, Vector2 player, float tileSize, Span<(int Tx, int Ty)> torches)
    {
        if (place is not (UndergroundPlace.RiftRoom or UndergroundPlace.TowerArena))
        {
            return 0;
        }

        int tileX = (int)MathF.Floor(player.X / tileSize);
        int tileY = (int)MathF.Floor(player.Y / tileSize);
        bool inside = place == UndergroundPlace.RiftRoom
            ? RiftArenaLayout.TryGetRoom(tileX, tileY, out _, out _)
            : TowerArenaLayout.TryGetArena(tileX, tileY, out _);
        if (!inside)
        {
            return 0;
        }

        int x = DeterministicMath.FloorDiv(tileX, TowerArenaLayout.Spacing) * TowerArenaLayout.Spacing;
        int y = DeterministicMath.FloorDiv(tileY, TowerArenaLayout.Spacing) * TowerArenaLayout.Spacing;
        torches[0] = (x + Near, y + Near);
        torches[1] = (x + Far, y + Near);
        torches[2] = (x + Near, y + Middle);
        torches[3] = (x + Far, y + Middle);
        torches[4] = (x + Near, y + Far);
        torches[5] = (x + Far, y + Far);
        return Count;
    }

    /// <summary>Draws the torches and adds their lights, as far as they have caught.</summary>
    public static void Draw(
        GeometryBatch batch, UndergroundArrival arrival, Vector2 player, List<PointLight> lights, float tileSize,
        in RectangleF view, in FireScene scene, bool reduceMotion)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(arrival);
        Span<(int Tx, int Ty)> torches = stackalloc (int, int)[Count];
        int count = CopyTorches(arrival.Spot.Place, player, tileSize, torches);
        float cell = scene.Cell;
        for (int i = 0; i < count; i++)
        {
            (int tx, int ty) = torches[i];
            Vector2 foot = new((tx + 0.5f) * tileSize, (ty + 1f) * tileSize);
            Vector2 post = WildPixels.Snap(foot - new Vector2(cell * PostColumns * 0.5f, cell * PostRows), cell);
            WildPixels.Block(batch, post, 0, 0, PostColumns, PostRows, s_post, cell);

            float share = ArrivalCurve.TorchShare(i, count, arrival.Age, reduceMotion, scene.SteadyLight);
            if (share <= 0f)
            {
                continue;
            }

            float seed = AmbientAnimator.Hash01(907u, i);
            Vector2 flame = new(foot.X, post.Y + cell);
            PixelFlame.Draw(batch, FlameShape.RiftTorch, flame, cell, PixelFlame.PictureAt(scene.Time, seed, scene.Still), lean: false, low: false);
            if (scene.CollectLights)
            {
                StationLights.Shine(lights, in s_light, flame - new Vector2(0f, cell * 6f), scene.Time, seed, scene.SteadyLight, in view, share);
            }
        }
    }
}
