// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Common.Mines;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Generators;
using Carbon.Maps.Rift;
using Carbon.Primitives.Math;

namespace Carbon.App.Rendering.World.Underground;

/// <summary>
/// Which place a tile lies in, told by the generator and the layouts alone, so that no painter compares world ids. Rock
/// belongs to the place it surrounds. Allocation-free once the pocket of a cave is planned.
/// </summary>
internal static class UndergroundPlaces
{
    /// <summary>How far from the warden's tile or the chest's the crypt reaches, in tiles.</summary>
    public const int CryptSpan = 9;

    /// <summary>Gets whether a world of this generator lies under the ground.</summary>
    public static bool IsUnderground(IWorldGenerator generator) => generator is ICavernPocketSites or TowerGenerator or UnderworldWorldGenerator;

    /// <summary>Gets the place of a tile; <see cref="UndergroundPlace.None"/> under the sky.</summary>
    public static UndergroundSpot At(IWorldGenerator generator, int tileX, int tileY)
    {
        ArgumentNullException.ThrowIfNull(generator);
        if (generator is TowerGenerator arenas)
        {
            return arenas.IsRift
                ? new UndergroundSpot(UndergroundPlace.RiftRoom, RoomNumber(tileX))
                : new UndergroundSpot(UndergroundPlace.TowerArena, 0);
        }

        if (generator is UnderworldWorldGenerator deep)
        {
            return new UndergroundSpot(UndergroundPlace.Deep, 0, Region: deep.RegionAt(tileX, tileY));
        }

        if (generator is ICavernPocketSites caves)
        {
            MineKind mine = generator.Caves?.MineOfTile(tileX, tileY) ?? MineKind.Stone;
            return new UndergroundSpot(IsCrypt(caves, tileX, tileY) ? UndergroundPlace.Crypt : UndergroundPlace.Cave, 0, mine);
        }

        return default;
    }

    // The rooms of a zone lie side by side; the rock between two belongs to the nearer one.
    private static int RoomNumber(int tileX)
    {
        int between = (RiftArenaLayout.Spacing - RiftArenaLayout.RoomSize) / 2;
        return Math.Clamp(DeterministicMath.FloorDiv(tileX + between, RiftArenaLayout.Spacing), 0, RiftArenaLayout.RoomsPerZone - 1) + 1;
    }

    private static bool IsCrypt(ICavernPocketSites caves, int tileX, int tileY)
    {
        int cellX = DeterministicMath.FloorDiv(tileX, caves.PocketStride);
        int cellY = DeterministicMath.FloorDiv(tileY, caves.PocketStride);
        return caves.TryGetPocketGrandHall(cellX, cellY, out (int TileX, int TileY) boss, out (int TileX, int TileY) chest) &&
            (IsNear(tileX, tileY, boss) || IsNear(tileX, tileY, chest));
    }

    private static bool IsNear(int tileX, int tileY, (int TileX, int TileY) of)
    {
        long dx = tileX - of.TileX;
        long dy = tileY - of.TileY;
        return (dx * dx) + (dy * dy) <= CryptSpan * CryptSpan;
    }
}
