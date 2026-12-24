// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Storage;

// ADR-123: the chests a player draws from without opening them, for crafting, building and quick stack.
internal sealed partial class ChestService
{
    /// <summary>Tiles on either axis at which any chest is in reach.</summary>
    public const int NearbyTiles = 8;

    /// <summary>Tiles on either axis between a station or build site and a Storeroom chest that serves it.</summary>
    public const int StoreroomTiles = 16;

    private static readonly Comparison<ReachedChest> s_nearestFirst = static (a, b) =>
        a.DistanceSquared != b.DistanceSquared ? a.DistanceSquared.CompareTo(b.DistanceSquared)
        : a.TileX != b.TileX ? a.TileX.CompareTo(b.TileX)
        : a.TileY.CompareTo(b.TileY);

    // Reused by every search: a build job searches on the tick.
    private readonly List<ReachedChest> _reach = new(32);
    private readonly Dictionary<long, bool> _storerooms = new(32);
    private int _storeroomRevision = -1;
    private PlayerState? _reachFor;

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
                    tile.Type is StructureKind.Workbench or StructureKind.ForgeAnvil or StructureKind.Stove
                        or StructureKind.Campfire or StructureKind.CookingPot or StructureKind.AlchemyBench &&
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
    /// nearest first; <see cref="CountInReachLocked"/> and <see cref="TakeFromReachLocked"/> work on them. None while the
    /// bag is locked. Call under the world lock.
    /// </summary>
    public void FindInReachLocked(PlayerState state, int anchorX, int anchorY)
    {
        _reach.Clear();
        _reachFor = state;
        ulong connectionId = state.Session.ConnectionId;
        if (_stocked.Count == 0 || state.IsDead || !_simulation.Entities.HasTransform(state.Entity) || _isBagFrozen(connectionId))
        {
            return;
        }

        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        int px = (int)MathF.Floor(position.X / _tileSize);
        int py = (int)MathF.Floor(position.Y / _tileSize);
        ulong actorId = ConstructionService.OwnerIdOf(state.SourceCharacter.Id);
        foreach (long key in _stocked)
        {
            Unpack(key, out int tileX, out int tileY);
            bool near = Math.Max(Math.Abs(tileX - px), Math.Abs(tileY - py)) <= NearbyTiles;
            if (!near && Math.Max(Math.Abs(tileX - anchorX), Math.Abs(tileY - anchorY)) > StoreroomTiles)
            {
                continue;
            }

            // Never a CryptChest, a village or faction chest, the guild chest or one another player has open.
            if (!_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) ||
                structure.Type != StructureKind.WoodChest ||
                structure.IsDestroyed ||
                StructureOwners.IsFaction(this.OwnerOf(tileX, tileY)) ||
                !this.MayOpenLocked(actorId, tileX, tileY, structure.Type) ||
                this.IsOpenByAnother(connectionId, tileX, tileY) ||
                (!near && !this.IsInStoreroom(tileX, tileY)))
            {
                continue;
            }

            int dx = tileX - px;
            int dy = tileY - py;
            _reach.Add(new ReachedChest((dx * dx) + (dy * dy), tileX, tileY));
        }

        _reach.Sort(s_nearestFirst);
    }

    /// <summary>Gets how many plain units of the item the chests found hold.</summary>
    public int CountInReachLocked(uint itemId)
    {
        ItemRules rules = _itemRules();
        long total = 0;
        for (int c = 0; c < _reach.Count; c++)
        {
            if (this.TryGetContents(_reach[c].TileX, _reach[c].TileY, out _, out ChestState? chest))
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

    /// <summary>
    /// Removes up to <paramref name="quantity"/> plain units of the item from the chests found, nearest first, and marks
    /// the character they were found for as having exchanged with a chunk, so both are saved together.
    /// </summary>
    /// <returns>Units removed.</returns>
    public int TakeFromReachLocked(uint itemId, int quantity)
    {
        ItemRules rules = _itemRules();
        int left = quantity;
        for (int c = 0; c < _reach.Count && left > 0; c++)
        {
            int tileX = _reach[c].TileX;
            int tileY = _reach[c].TileY;
            if (!this.TryGetContents(tileX, tileY, out ChunkDelta? delta, out ChestState? chest))
            {
                continue;
            }

            ChestState? working = null;
            for (int i = 0; i < ChestState.SlotCount && left > 0; i++)
            {
                StoredItemSlot slot = chest!.GetSlot(i);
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
                delta!.SetChest(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), working);
                this.UpdateStockedFlag(tileX, tileY, working.IsEmpty);
                _markChunkDirty(tileX, tileY);
                this.RefreshTileViewersLocked(tileX, tileY);
            }
        }

        if (left < quantity)
        {
            _markInventoryDirty(_reachFor!);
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
        this.FindInReachLocked(state, (int)MathF.Floor(position.X / _tileSize), (int)MathF.Floor(position.Y / _tileSize));

        ItemRules rules = _itemRules();
        InventoryContainer bag = state.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[bag.Slots.Length];
        bag.Slots.CopyTo(before);
        int limit = Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity);
        for (int c = 0; c < _reach.Count; c++)
        {
            int tileX = _reach[c].TileX;
            int tileY = _reach[c].TileY;
            if (!this.TryGetContents(tileX, tileY, out ChunkDelta? delta, out ChestState? chest))
            {
                continue;
            }

            // A double chest is one chest: an item in either half takes the stack into both.
            ChestPair pair = ChestPairing.Resolve(_chunkWorld.Buildings, tileX, tileY, _ownerOf);
            ChunkDelta? secondaryDelta = null;
            ChestState? secondaryChest = null;
            if (pair.IsDouble)
            {
                bool isPrimary = pair.PrimaryX == tileX && pair.PrimaryY == tileY;
                int otherX = isPrimary ? pair.SecondaryX : pair.PrimaryX;
                int otherY = isPrimary ? pair.SecondaryY : pair.PrimaryY;
                if (this.TryGetContents(otherX, otherY, out ChunkDelta? otherDelta, out ChestState? otherChest))
                {
                    (secondaryDelta, secondaryChest) = isPrimary ? (otherDelta, otherChest) : (delta, chest);
                    (delta, chest) = isPrimary ? (delta, chest) : (otherDelta, otherChest);
                }
                else
                {
                    pair = new ChestPair(tileX, tileY, tileX, tileY, false, ChestHalfKind.Standalone);
                }
            }
            else
            {
                pair = new ChestPair(tileX, tileY, tileX, tileY, false, ChestHalfKind.Standalone);
            }

            ChestState primary = chest!.Clone();
            ChestState? secondary = secondaryChest?.Clone();
            int movedHere = 0;
            for (int slot = PlayerInventoryLayout.HotbarCount; slot < limit; slot++)
            {
                ItemSlot stack = bag.GetSlot(slot);
                if (stack.IsEmpty || (excludedSlots & (1UL << slot)) != 0 || !(Holds(chest, stack.ItemId) || Holds(secondaryChest, stack.ItemId)))
                {
                    continue;
                }

                if (PutFrom(bag, primary, secondary, pair.Capacity, byte.MaxValue, (ushort)slot, 0, 0, rules) == OpStatus.Ok)
                {
                    movedHere += stack.Quantity - bag.GetSlot(slot).Quantity;
                }
            }

            if (movedHere == 0)
            {
                continue;
            }

            moved += movedHere;
            delta!.SetChest(Chunk2D.ToLocalCoord(pair.PrimaryX), Chunk2D.ToLocalCoord(pair.PrimaryY), primary);
            this.UpdateStockedFlag(pair.PrimaryX, pair.PrimaryY, primary.IsEmpty);
            _markChunkDirty(pair.PrimaryX, pair.PrimaryY);
            if (secondary is not null)
            {
                secondaryDelta!.SetChest(Chunk2D.ToLocalCoord(pair.SecondaryX), Chunk2D.ToLocalCoord(pair.SecondaryY), secondary);
                this.UpdateStockedFlag(pair.SecondaryX, pair.SecondaryY, secondary.IsEmpty);
                _markChunkDirty(pair.SecondaryX, pair.SecondaryY);
            }

            this.BroadcastStatus(in pair, primary, secondary);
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

    private bool TryGetContents(int tileX, int tileY, out ChunkDelta? delta, out ChestState? chest)
    {
        chest = null;
        return _chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out delta) &&
               delta is not null &&
               delta.TryGetChest(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), out chest) &&
               chest is not null;
    }

    private bool IsOpenByAnother(ulong connectionId, int tileX, int tileY)
    {
        if (_viewers.Count == 0)
        {
            return false;
        }

        ChestPair pair = ChestPairing.Resolve(_chunkWorld.Buildings, tileX, tileY, _ownerOf);
        long self = Pack(tileX, tileY);
        long first = pair.IsDouble ? Pack(pair.PrimaryX, pair.PrimaryY) : self;
        long second = pair.IsDouble ? Pack(pair.SecondaryX, pair.SecondaryY) : self;
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            if (viewer.Key != connectionId && (viewer.Value == self || viewer.Value == first || viewer.Value == second))
            {
                return true;
            }
        }

        return false;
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

        long key = Pack(tileX, tileY);
        if (!_storerooms.TryGetValue(key, out bool storeroom))
        {
            storeroom = RoomRoleClassifier.Classify(_chunkWorld.Buildings, tileX, tileY).Role == RoomRole.Storeroom;
            _storerooms[key] = storeroom;
        }

        return storeroom;
    }

    private readonly record struct ReachedChest(int DistanceSquared, int TileX, int TileY);
}
