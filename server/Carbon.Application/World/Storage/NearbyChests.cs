// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Economy.Vendor;
using Carbon.Items.Crafting;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Storage;

/// <summary>
/// Which chests a player draws from without opening them, for crafting, building and quick stack (ADR-123). Never a crypt
/// chest, a village or faction chest, the guild chest or one another player has open. Call under the world lock.
/// </summary>
internal sealed class NearbyChests(
    ChestContents contents,
    ChestWindows windows,
    ChestAccess access,
    WorldSimulation simulation,
    ChunkWorld2D chunkWorld,
    BagLocks bagLocks,
    float tileSize)
{
    /// <summary>Tiles on either axis at which any chest is in reach.</summary>
    public const int NearbyTiles = 8;

    /// <summary>Tiles on either axis between a station or build site and a Storeroom chest that serves it.</summary>
    public const int StoreroomTiles = 16;

    private static readonly Comparison<ReachedChest> s_nearestFirst = static (a, b) =>
        a.DistanceSquared != b.DistanceSquared ? a.DistanceSquared.CompareTo(b.DistanceSquared)
        : a.TileX != b.TileX ? a.TileX.CompareTo(b.TileX)
        : a.TileY.CompareTo(b.TileY);

    private readonly ChestContents _contents = contents ?? throw new ArgumentNullException(nameof(contents));
    private readonly ChestWindows _windows = windows ?? throw new ArgumentNullException(nameof(windows));
    private readonly ChestAccess _access = access ?? throw new ArgumentNullException(nameof(access));
    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
    private readonly ChunkWorld2D _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
    private readonly BagLocks _bagLocks = bagLocks ?? throw new ArgumentNullException(nameof(bagLocks));
    private readonly Dictionary<long, bool> _storerooms = new(32);
    private int _storeroomRevision = -1;

    /// <summary>Gets the tile the player stands on.</summary>
    public (int X, int Y) TileOfLocked(PlayerState state)
    {
        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        return ((int)MathF.Floor(position.X / tileSize), (int)MathF.Floor(position.Y / tileSize));
    }

    /// <summary>
    /// Gets the tile a Storeroom chest is measured from at a crafting station: the nearest built station in the player's
    /// reach, else the player's tile.
    /// </summary>
    public (int X, int Y) StationAnchorLocked(PlayerState state)
    {
        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        (int px, int py) = this.TileOfLocked(state);
        (int X, int Y) best = (px, py);
        int bestDistance = int.MaxValue;
        for (int dy = -StationReach.StructureTiles; dy <= StationReach.StructureTiles; dy++)
        {
            for (int dx = -StationReach.StructureTiles; dx <= StationReach.StructureTiles; dx++)
            {
                int distance = (dx * dx) + (dy * dy);
                if (distance < bestDistance &&
                    _chunkWorld.Buildings.TryGetStructure(px + dx, py + dy, out StructureTile tile) &&
                    !tile.IsDestroyed &&
                    CraftingVenueRule.StationOf(tile.Type) != CraftingStation.None &&
                    StationReach.CanReachTile(_chunkWorld.Buildings, position, tileSize, px + dx, py + dy, StationReach.StructureTiles))
                {
                    best = (px + dx, py + dy);
                    bestDistance = distance;
                }
            }
        }

        return best;
    }

    /// <summary>
    /// Finds the chests the player draws from for work at (<paramref name="anchorX"/>, <paramref name="anchorY"/>),
    /// nearest first. None while the bag is locked.
    /// </summary>
    /// <param name="state">The player.</param>
    /// <param name="anchorX">Tile a Storeroom chest is measured from.</param>
    /// <param name="anchorY">Tile a Storeroom chest is measured from.</param>
    /// <param name="buffer">The caller's list; cleared and filled.</param>
    public ChestReach FindLocked(PlayerState state, int anchorX, int anchorY, List<ReachedChest> buffer)
    {
        buffer.Clear();
        ChestReach reach = new(state, buffer);
        ulong connectionId = state.Session.ConnectionId;
        if (_contents.StockedCount == 0 || state.IsDead || !_simulation.Entities.HasTransform(state.Entity) || _bagLocks.IsBagLocked(connectionId))
        {
            return reach;
        }

        (int px, int py) = this.TileOfLocked(state);
        ulong actorId = StructureOwners.OwnerIdOf(state.SourceCharacter.Id);
        HashSet<long>.Enumerator stocked = _contents.Stocked();
        while (stocked.MoveNext())
        {
            (int tileX, int tileY) = TileKey.Unpack(stocked.Current);
            bool near = Math.Max(Math.Abs(tileX - px), Math.Abs(tileY - py)) <= NearbyTiles;
            if ((!near && Math.Max(Math.Abs(tileX - anchorX), Math.Abs(tileY - anchorY)) > StoreroomTiles) ||
                !_access.MayDrawFrom(actorId, tileX, tileY) ||
                _windows.IsOpenByAnother(connectionId, tileX, tileY) ||
                (!near && !this.IsInStoreroom(tileX, tileY)))
            {
                continue;
            }

            int dx = tileX - px;
            int dy = tileY - py;
            buffer.Add(new ReachedChest((dx * dx) + (dy * dy), tileX, tileY));
        }

        buffer.Sort(s_nearestFirst);
        return reach;
    }

    // Classifying floods the room, so it is kept until something is built or removed.
    private bool IsInStoreroom(int tileX, int tileY)
    {
        int revision = _chunkWorld.Buildings.Revision;
        if (revision != _storeroomRevision)
        {
            _storeroomRevision = revision;
            _storerooms.Clear();
        }

        long key = TileKey.Pack(tileX, tileY);
        if (!_storerooms.TryGetValue(key, out bool storeroom))
        {
            storeroom = RoomRoleClassifier.Classify(_chunkWorld.Buildings, tileX, tileY).Role == RoomRole.Storeroom;
            _storerooms[key] = storeroom;
        }

        return storeroom;
    }
}
