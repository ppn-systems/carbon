// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Economy.Vendor;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Storage;

/// <summary>One chest found in reach.</summary>
internal readonly record struct ReachedChest(int DistanceSquared, int TileX, int TileY);

/// <summary>The chests found for one player, nearest first, in a list the caller owns.</summary>
internal readonly record struct ChestReach(PlayerState Owner, List<ReachedChest> Chests);

/// <summary>
/// The chests a player draws from without opening them, for crafting, building and quick stack (ADR-123). Runs under the
/// world lock.
/// </summary>
internal sealed class NearbyChests
{
    /// <summary>Tiles on either axis at which any chest is in reach.</summary>
    public const int NearbyTiles = 8;

    /// <summary>Tiles on either axis between a station or build site and a Storeroom chest that serves it.</summary>
    public const int StoreroomTiles = 16;

    private static readonly Comparison<ReachedChest> s_nearestFirst = static (a, b) =>
        a.DistanceSquared != b.DistanceSquared ? a.DistanceSquared.CompareTo(b.DistanceSquared)
        : a.TileX != b.TileX ? a.TileX.CompareTo(b.TileX)
        : a.TileY.CompareTo(b.TileY);

    private readonly IChestAccess _access;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly float _tileSize;
    private readonly Func<ItemRules> _itemRules;
    private readonly OutboundTickBuffer _outbound;
    private readonly Action<PlayerState> _markInventoryDirty;
    private readonly Func<ulong, bool> _isBagFrozen;
    private readonly Dictionary<long, bool> _storerooms = new(32);
    private readonly List<ReachedChest> _quickStackReach = new(32);
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _modified = new(8);
    private int _storeroomRevision = -1;

    /// <summary>Initializes a new instance of the <see cref="NearbyChests"/> class.</summary>
    public NearbyChests(
        IChestAccess access,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        float tileSize,
        Func<ItemRules> itemRules,
        OutboundTickBuffer outbound,
        Action<PlayerState> markInventoryDirty,
        Func<ulong, bool> isBagFrozen)
    {
        _access = access;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _tileSize = tileSize;
        _itemRules = itemRules;
        _outbound = outbound;
        _markInventoryDirty = markInventoryDirty;
        _isBagFrozen = isBagFrozen;
    }

    /// <summary>
    /// Gets the tile a Storeroom chest is measured from at a crafting station: the nearest built station in the player's
    /// reach, else the player's tile. Call under the world lock.
    /// </summary>
    public (int X, int Y) StationAnchorLocked(PlayerState state)
    {
        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        int px = (int)MathF.Floor(position.X / _tileSize);
        int py = (int)MathF.Floor(position.Y / _tileSize);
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
                    StationReach.CanReachTile(_chunkWorld.Buildings, position, _tileSize, px + dx, py + dy, StationReach.StructureTiles))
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
        if (_access.StockedCount == 0 || state.IsDead || !_simulation.Entities.HasTransform(state.Entity) || _isBagFrozen(connectionId))
        {
            return reach;
        }

        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        int px = (int)MathF.Floor(position.X / _tileSize);
        int py = (int)MathF.Floor(position.Y / _tileSize);
        ulong actorId = ConstructionService.OwnerIdOf(state.SourceCharacter.Id);
        HashSet<long>.Enumerator stocked = _access.Stocked();
        while (stocked.MoveNext())
        {
            int tileX = (int)(stocked.Current >> 32);
            int tileY = (int)(uint)stocked.Current;
            bool near = Math.Max(Math.Abs(tileX - px), Math.Abs(tileY - py)) <= NearbyTiles;
            if ((!near && Math.Max(Math.Abs(tileX - anchorX), Math.Abs(tileY - anchorY)) > StoreroomTiles) ||
                !_access.MayDrawFrom(connectionId, actorId, tileX, tileY) ||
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

    /// <summary>Gets how many plain units of the item the chests found hold.</summary>
    public int CountLocked(in ChestReach reach, uint itemId)
    {
        ItemRules rules = _itemRules();
        long total = 0;
        for (int c = 0; c < reach.Chests.Count; c++)
        {
            if (this.TryGetContents(reach.Chests[c].TileX, reach.Chests[c].TileY, out ChestState? chest))
            {
                ReadOnlySpan<StoredItemSlot> slots = chest!.Slots;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i].ItemId == itemId && IsPlain(in slots[i], rules))
                    {
                        total += slots[i].Quantity;
                    }
                }
            }
        }

        return (int)Math.Min(total, int.MaxValue);
    }

    /// <summary>Adds the plain units of every item in the chests found to <paramref name="totals"/>.</summary>
    public void AddTotalsLocked(in ChestReach reach, Dictionary<ushort, long> totals)
    {
        ItemRules rules = _itemRules();
        for (int c = 0; c < reach.Chests.Count; c++)
        {
            if (!this.TryGetContents(reach.Chests[c].TileX, reach.Chests[c].TileY, out ChestState? chest))
            {
                continue;
            }

            ReadOnlySpan<StoredItemSlot> slots = chest!.Slots;
            for (int i = 0; i < slots.Length; i++)
            {
                if (IsPlain(in slots[i], rules))
                {
                    totals[slots[i].ItemId] = totals.GetValueOrDefault(slots[i].ItemId) + slots[i].Quantity;
                }
            }
        }
    }

    /// <summary>
    /// Removes up to <paramref name="quantity"/> plain units of the item from the chests found, nearest first, and marks
    /// their player as having exchanged with a chunk, so both are saved together.
    /// </summary>
    /// <returns>Units removed.</returns>
    public int TakeLocked(in ChestReach reach, uint itemId, int quantity)
    {
        ItemRules rules = _itemRules();
        int left = quantity;
        for (int c = 0; c < reach.Chests.Count && left > 0; c++)
        {
            int tileX = reach.Chests[c].TileX;
            int tileY = reach.Chests[c].TileY;
            if (!_access.TryGetHalves(tileX, tileY, out ChestHalves halves))
            {
                continue;
            }

            bool second = halves.Pair.IsDouble && tileX == halves.Pair.SecondaryX && tileY == halves.Pair.SecondaryY;
            ChestState? chest = second ? halves.Secondary : halves.Primary;
            ChestState? working = null;
            for (int i = 0; chest is not null && i < ChestState.SlotCount && left > 0; i++)
            {
                StoredItemSlot slot = chest.GetSlot(i);
                if (slot.ItemId != itemId || !IsPlain(in slot, rules))
                {
                    continue;
                }

                working ??= chest.Clone();
                int taken = Math.Min(left, slot.Quantity);
                left -= taken;
                working.SetSlot(i, slot.Quantity > taken ? slot with { Quantity = slot.Quantity - taken } : StoredItemSlot.Empty);
            }

            if (working is not null)
            {
                _access.Store(in halves, second ? null : working, second ? working : null);
            }
        }

        if (left < quantity)
        {
            _markInventoryDirty(reach.Owner);
        }

        return quantity - left;
    }

    /// <summary>
    /// Moves every bag stack outside the hotbar and <paramref name="excludedSlots"/> into the chests in reach that already
    /// hold its item (synchronous form for the tick and tests). Call under the world lock.
    /// </summary>
    public OpStatus QuickStackLocked(ulong connectionId, ulong excludedSlots, out int moved)
    {
        moved = 0;
        if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead ||
            !_simulation.Entities.HasTransform(state.Entity) || _isBagFrozen(connectionId))
        {
            return OpStatus.Forbidden;
        }

        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        ChestReach reach = this.FindLocked(state, (int)MathF.Floor(position.X / _tileSize), (int)MathF.Floor(position.Y / _tileSize), _quickStackReach);

        ItemRules rules = _itemRules();
        InventoryContainer bag = state.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[bag.Slots.Length];
        bag.Slots.CopyTo(before);
        int limit = Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity);
        for (int c = 0; c < reach.Chests.Count; c++)
        {
            if (!_access.TryGetHalves(reach.Chests[c].TileX, reach.Chests[c].TileY, out ChestHalves halves))
            {
                continue;
            }

            // A double chest is one chest: an item in either half takes the stack into both, an empty half included.
            ChestState primary = halves.Primary?.Clone() ?? new ChestState();
            ChestState? secondary = halves.Pair.IsDouble ? halves.Secondary?.Clone() ?? new ChestState() : null;
            int movedHere = 0;
            for (int slot = PlayerInventoryLayout.HotbarCount; slot < limit; slot++)
            {
                ItemSlot stack = bag.GetSlot(slot);
                if (stack.IsEmpty || (excludedSlots & (1UL << slot)) != 0 || !(Holds(primary, stack.ItemId) || Holds(secondary, stack.ItemId)))
                {
                    continue;
                }

                if (ChestService.PutFrom(bag, primary, secondary, halves.Pair.Capacity, byte.MaxValue, (ushort)slot, 0, 0, rules) == OpStatus.Ok)
                {
                    movedHere += stack.Quantity - bag.GetSlot(slot).Quantity;
                }
            }

            if (movedHere == 0)
            {
                continue;
            }

            moved += movedHere;
            _access.Store(in halves, primary, secondary);
        }

        if (moved > 0)
        {
            _modified.Clear();
            InventorySlotRules.CollectModifiedSlots(before, bag.Slots, _modified);
            for (int i = 0; i < _modified.Count; i++)
            {
                _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, _modified[i].SlotIndex, _modified[i].Slot));
            }

            _markInventoryDirty(state);
        }

        return OpStatus.Ok;
    }

    private static bool Holds(ChestState? chest, uint itemId)
    {
        if (chest is null)
        {
            return false;
        }

        ReadOnlySpan<StoredItemSlot> slots = chest.Slots;
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].IsEmpty && slots[i].ItemId == itemId)
            {
                return true;
            }
        }

        return false;
    }

    // No durability loss, enchant, gem or forge level: nothing a craft would destroy without saying so.
    private static bool IsPlain(in StoredItemSlot slot, ItemRules rules) =>
        !slot.IsEmpty &&
        slot.UpgradeLevel == 0 &&
        slot.EnchantCount == 0 &&
        slot.EnchantLines == 0UL &&
        slot.Sockets == 0 &&
        (!rules.Items.TryGet(slot.ItemId, out ItemArchetype? def) || def.MaxDurability <= 0f || slot.Durability >= def.MaxDurability);

    // Classifying floods the room, so it is kept until something is built or removed.
    private bool IsInStoreroom(int tileX, int tileY)
    {
        int revision = _chunkWorld.Buildings.Revision;
        if (revision != _storeroomRevision)
        {
            _storeroomRevision = revision;
            _storerooms.Clear();
        }

        long key = Pack(tileX, tileY);
        if (!_storerooms.TryGetValue(key, out bool storeroom))
        {
            storeroom = RoomRoleClassifier.Classify(_chunkWorld.Buildings, tileX, tileY).Role == RoomRole.Storeroom;
            _storerooms[key] = storeroom;
        }

        return storeroom;
    }

    private bool TryGetContents(int tileX, int tileY, out ChestState? chest)
    {
        chest = null;
        return _chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) &&
               delta is not null &&
               delta.TryGetChest(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), out chest) &&
               chest is not null;
    }

    private static long Pack(int tileX, int tileY) => ((long)tileX << 32) | (uint)tileY;
}
