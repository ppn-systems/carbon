// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Storage;

/// <summary>
/// Server-authoritative storage chests (ADR-072): players open a placed <see cref="StructureKind.WoodChest"/> and move
/// item stacks between their bag and any of the chest's 18 slots through queued commands (ADR-017). Contents live in the
/// chunk delta of the chest tile and persist across restarts; demolished stocked chests spill their contents as ground
/// loot on the periodic sweep. Everything runs under the world lock.
/// </summary>
internal sealed class ChestService : IWorldStorageService
{
    /// <summary>Ticks between sweeps that spill the contents of demolished chests onto the ground.</summary>
    public const int SweepIntervalTicks = 30;

    private readonly WorldCommandQueue _commands = new();
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly IBuildPermissions _permissions;
    private readonly float _tileSize;
    private readonly Func<ItemRules> _itemRules;
    private readonly OutboundTickBuffer _outbound;
    private readonly GroundLootService _groundLoot;
    private readonly Action<int, int> _markChunkDirty;
    private readonly Action<PlayerState> _markInventoryDirty;
    private readonly Func<ulong, bool> _isBagFrozen;
    private readonly HashSet<long> _stocked = new(64);
    private readonly Dictionary<ulong, long> _viewers = new(16);
    private readonly List<long> _sweepScratch = new(16);
    private readonly List<ulong> _viewerScratch = new(8);
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _modified = new(8);

    /// <summary>Initializes a new instance of the <see cref="ChestService"/> class.</summary>
    public ChestService(
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        IBuildPermissions permissions,
        float tileSize,
        Func<ItemRules> itemRules,
        OutboundTickBuffer outbound,
        GroundLootService groundLoot,
        Action<int, int> markChunkDirty,
        Action<PlayerState> markInventoryDirty,
        Func<ulong, bool>? isBagFrozen = null)
    {
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
        _tileSize = tileSize;
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _groundLoot = groundLoot ?? throw new ArgumentNullException(nameof(groundLoot));
        _markChunkDirty = markChunkDirty ?? throw new ArgumentNullException(nameof(markChunkDirty));
        _markInventoryDirty = markInventoryDirty ?? throw new ArgumentNullException(nameof(markInventoryDirty));
        _isBagFrozen = isBagFrozen ?? (static _ => false);
        _execute = this.Execute;
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitChestOpenAsync(ulong connectionId, int tileX, int tileY, bool open) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.ChestOpen, connectionId, Target(tileX, tileY), open ? (ushort)1 : (ushort)0, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitChestTransferAsync(
        ulong connectionId,
        int tileX,
        int tileY,
        byte chestSlot,
        bool take,
        ushort bagSlot,
        ushort quantity,
        ushort expectedItemId) =>
        _commands.SubmitTargetedAsync(
            WorldCommandKind.ChestTransfer,
            connectionId,
            Target(tileX, tileY),
            (ushort)(chestSlot | (take ? 0x100 : 0)),
            bagSlot,
            quantity | (expectedItemId << 16));

    /// <summary>Fails every queued request (world shutting down or player list being reset).</summary>
    public void FailPendingCommands() => _commands.FailAll(OpStatus.Conflict);

    /// <summary>Runs queued chest requests. Call on the tick, under the world lock.</summary>
    public void DrainLocked() => _commands.Drain(_execute);

    /// <summary>Stops sending chest updates to a leaving player. Call under the world lock.</summary>
    public void RemoveViewerLocked(ulong connectionId) => _ = _viewers.Remove(connectionId);

    /// <summary>Rebuilds the stocked chest set from loaded chunk deltas (after boot). Call under the world lock.</summary>
    public void RebuildLocked()
    {
        _stocked.Clear();
        ReadOnlySpan<ChunkDelta> deltas = _chunkWorld.Deltas;
        for (int d = 0; d < deltas.Length; d++)
        {
            ChunkDelta delta = deltas[d];
            foreach (KeyValuePair<int, ChestState> kvp in delta.Chests)
            {
                if (!kvp.Value.IsEmpty)
                {
                    int tileX = (delta.ChunkX * Chunk2D.Size) + (kvp.Key % Chunk2D.Size);
                    int tileY = (delta.ChunkY * Chunk2D.Size) + (kvp.Key / Chunk2D.Size);
                    _ = _stocked.Add(Pack(tileX, tileY));
                }
            }
        }
    }

    /// <summary>Periodically spills contents of demolished chests onto the ground. Call on the tick, under the world lock.</summary>
    public void TickLocked(ulong tick)
    {
        if (tick % SweepIntervalTicks == 0 && _stocked.Count > 0)
        {
            this.SweepDemolishedLocked();
        }
    }

    /// <summary>Opens or closes a chest window (synchronous form for the tick and tests). Call under the world lock.</summary>
    public OpStatus OpenLocked(ulong connectionId, int tileX, int tileY, bool open)
    {
        if (!open)
        {
            _ = _viewers.Remove(connectionId);
            return OpStatus.Ok;
        }

        OpStatus status = this.Resolve(connectionId, tileX, tileY, out _, out _, out ChestState? chest);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        _viewers[connectionId] = Pack(tileX, tileY);
        this.Queue(connectionId, OpStatus.Ok, tileX, tileY, chest);
        return OpStatus.Ok;
    }

    /// <summary>Moves items between the bag and a chest slot (synchronous form for the tick and tests). Call under the world lock.</summary>
    public OpStatus TransferLocked(
        ulong connectionId,
        int tileX,
        int tileY,
        byte chestSlot,
        bool take,
        ushort bagSlot,
        ushort quantity,
        ushort expectedItemId)
    {
        OpStatus status = this.Resolve(connectionId, tileX, tileY, out PlayerState? state, out ChunkDelta? delta, out ChestState? existing);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        ChestState working = existing?.Clone() ?? new ChestState();
        ItemRules rules = _itemRules();
        InventoryContainer bag = state!.Inventory;
        ReadOnlySpan<ItemSlot> live = bag.Slots;
        Span<ItemSlot> before = stackalloc ItemSlot[live.Length];
        live.CopyTo(before);

        status = take
            ? TakeInto(bag, working, chestSlot, bagSlot, quantity, expectedItemId, rules)
            : PutFrom(bag, working, chestSlot, bagSlot, quantity, expectedItemId, rules);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        delta!.SetChest(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), working);
        long key = Pack(tileX, tileY);
        if (working.IsEmpty)
        {
            _ = _stocked.Remove(key);
        }
        else
        {
            _ = _stocked.Add(key);
        }

        _modified.Clear();
        InventorySlotRules.CollectModifiedSlots(before, bag.Slots, _modified);
        for (int i = 0; i < _modified.Count; i++)
        {
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, _modified[i].SlotIndex, _modified[i].Slot));
        }

        _markInventoryDirty(state);
        _markChunkDirty(tileX, tileY);
        _viewers[connectionId] = key;
        this.BroadcastStatus(key, tileX, tileY, OpStatus.Ok, working.IsEmpty ? null : working);
        return OpStatus.Ok;
    }

    private static OpStatus PutFrom(
        InventoryContainer bag,
        ChestState chest,
        byte chestSlot,
        ushort bagSlot,
        ushort quantity,
        ushort expectedItemId,
        ItemRules rules)
    {
        if (bagSlot >= Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity))
        {
            return OpStatus.Invalid;
        }

        ItemSlot source = bag.GetSlot(bagSlot);
        if (source.IsEmpty || source.ItemId > ushort.MaxValue || (expectedItemId != 0 && source.ItemId != expectedItemId))
        {
            return OpStatus.Conflict;
        }

        ushort itemId = (ushort)source.ItemId;
        int maxStack = Math.Max(1, rules.GetMaxStackSize(itemId));
        int wanted = quantity == 0 ? source.Quantity : Math.Min(quantity, source.Quantity);
        if (!source.IsStackable)
        {
            wanted = 1;
        }

        int moved;
        if (chestSlot == byte.MaxValue)
        {
            moved = PutAuto(chest, in source, itemId, wanted, maxStack);
        }
        else if (chestSlot < ChestState.SlotCount)
        {
            moved = PutIntoSlot(chest, chestSlot, in source, itemId, wanted, maxStack);
        }
        else
        {
            return OpStatus.Invalid;
        }

        if (moved <= 0)
        {
            return OpStatus.Conflict;
        }

        int left = source.Quantity - moved;
        bag.SetSlot(bagSlot, left > 0 ? source with { Quantity = left } : ItemSlot.Empty);
        return OpStatus.Ok;
    }

    private static int PutIntoSlot(ChestState chest, int slotIndex, in ItemSlot source, ushort itemId, int wanted, int maxStack)
    {
        StoredItemSlot target = chest.GetSlot(slotIndex);
        if (target.IsEmpty)
        {
            int placed = Math.Min(wanted, maxStack);
            chest.SetSlot(slotIndex, ToStored(in source) with { Quantity = placed });
            return placed;
        }

        if (target.ItemId == itemId && source.IsStackable && target.IsStackable)
        {
            int room = Math.Max(0, maxStack - target.Quantity);
            int added = Math.Min(wanted, room);
            if (added <= 0)
            {
                return 0;
            }

            float freshness = ItemSlot.MergeFreshness(target.FreshnessSeconds, source.FreshnessSeconds);
            chest.SetSlot(slotIndex, target with { Quantity = target.Quantity + added, FreshnessSeconds = freshness });
            return added;
        }

        return 0;
    }

    private static int PutAuto(ChestState chest, in ItemSlot source, ushort itemId, int wanted, int maxStack)
    {
        int remaining = wanted;
        if (source.IsStackable)
        {
            for (int i = 0; i < ChestState.SlotCount && remaining > 0; i++)
            {
                StoredItemSlot target = chest.GetSlot(i);
                if (!target.IsEmpty && target.ItemId == itemId && target.IsStackable && target.Quantity < maxStack)
                {
                    int room = maxStack - target.Quantity;
                    int added = Math.Min(remaining, room);
                    float freshness = ItemSlot.MergeFreshness(target.FreshnessSeconds, source.FreshnessSeconds);
                    chest.SetSlot(i, target with { Quantity = target.Quantity + added, FreshnessSeconds = freshness });
                    remaining -= added;
                }
            }
        }

        for (int i = 0; i < ChestState.SlotCount && remaining > 0; i++)
        {
            if (chest.GetSlot(i).IsEmpty)
            {
                int placed = Math.Min(remaining, maxStack);
                chest.SetSlot(i, ToStored(in source) with { Quantity = placed });
                remaining -= placed;
            }
        }

        return wanted - remaining;
    }

    private static OpStatus TakeInto(
        InventoryContainer bag,
        ChestState chest,
        byte chestSlot,
        ushort bagSlot,
        ushort quantity,
        ushort expectedItemId,
        ItemRules rules)
    {
        if (chestSlot >= ChestState.SlotCount)
        {
            return OpStatus.Invalid;
        }

        StoredItemSlot source = chest.GetSlot(chestSlot);
        if (source.IsEmpty || (expectedItemId != 0 && source.ItemId != expectedItemId))
        {
            return OpStatus.Conflict;
        }

        int wanted = quantity == 0 ? source.Quantity : Math.Min(quantity, source.Quantity);
        int maxStack = Math.Max(1, rules.GetMaxStackSize(source.ItemId));
        ItemSlot incoming = ToItemSlot(in source) with { Quantity = wanted };

        int moved;
        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity);
        if (bagSlot == ushort.MaxValue)
        {
            int remainder = PlayerInventoryLayout.TryAddBagItem(bag, in incoming, maxStack);
            moved = wanted - remainder;
        }
        else if (bagSlot < bagLimit)
        {
            ItemSlot existing = bag.GetSlot(bagSlot);
            if (existing.IsEmpty)
            {
                moved = Math.Min(wanted, maxStack);
                bag.SetSlot(bagSlot, incoming with { Quantity = moved });
            }
            else if (existing.ItemId == source.ItemId && existing.IsStackable && incoming.IsStackable)
            {
                int room = Math.Max(0, maxStack - existing.Quantity);
                moved = Math.Min(wanted, room);
                if (moved <= 0)
                {
                    return OpStatus.Conflict;
                }

                bag.SetSlot(bagSlot, existing.MergeWith(in incoming, moved));
            }
            else
            {
                return OpStatus.Conflict;
            }
        }
        else
        {
            return OpStatus.Invalid;
        }

        if (moved <= 0)
        {
            return OpStatus.Conflict;
        }

        int left = source.Quantity - moved;
        chest.SetSlot(chestSlot, left > 0 ? source with { Quantity = left } : StoredItemSlot.Empty);
        return OpStatus.Ok;
    }

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        OpStatus status = command.Kind == WorldCommandKind.ChestOpen
            ? this.OpenLocked(command.ConnectionId, command.TileX, command.TileY, command.Arg0 != 0)
            : _isBagFrozen(command.ConnectionId)
                ? OpStatus.Forbidden
                : this.TransferLocked(
                    command.ConnectionId,
                    command.TileX,
                    command.TileY,
                    (byte)command.Arg0,
                    (command.Arg0 & 0x100) != 0,
                    command.Arg1,
                    (ushort)(command.Arg2 & 0xFFFF),
                    (ushort)((uint)command.Arg2 >> 16));
        return new WorldMutationOutcome(status, 0);
    }

    private OpStatus Resolve(ulong connectionId, int tileX, int tileY, out PlayerState? state, out ChunkDelta? delta, out ChestState? chest)
    {
        delta = null;
        chest = null;
        if (!_players.TryGetByConnection(connectionId, out state) || state.IsDead || !_simulation.Entities.HasTransform(state.Entity))
        {
            return OpStatus.Forbidden;
        }

        if (!_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) ||
            structure.Type != StructureKind.WoodChest ||
            structure.IsDestroyed ||
            !_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out delta) ||
            delta is null)
        {
            return OpStatus.NotFound;
        }

        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        int playerTileX = (int)MathF.Floor(position.X / _tileSize);
        int playerTileY = (int)MathF.Floor(position.Y / _tileSize);
        if (Math.Abs(playerTileX - tileX) > StationReach.StructureTiles || Math.Abs(playerTileY - tileY) > StationReach.StructureTiles)
        {
            return OpStatus.OutOfRange;
        }

        if (_chunkWorld.Construction.TryGetRecord(tileX, tileY, out StructureRecord record) &&
            record.OwnerId != 0UL &&
            !StructureOwners.IsFaction(record.OwnerId) &&
            !_permissions.CanModify(ConstructionService.OwnerIdOf(state.SourceCharacter.Id), record.OwnerId))
        {
            return OpStatus.Forbidden;
        }

        _ = delta.TryGetChest(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), out chest);
        return OpStatus.Ok;
    }

    private void SweepDemolishedLocked()
    {
        _sweepScratch.Clear();
        foreach (long key in _stocked)
        {
            Unpack(key, out int tileX, out int tileY);
            if (!_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) || structure.Type != StructureKind.WoodChest)
            {
                _sweepScratch.Add(key);
            }
        }

        for (int i = 0; i < _sweepScratch.Count; i++)
        {
            long key = _sweepScratch[i];
            _ = _stocked.Remove(key);
            Unpack(key, out int tileX, out int tileY);
            if (_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) &&
                delta is not null)
            {
                int localX = Chunk2D.ToLocalCoord(tileX);
                int localY = Chunk2D.ToLocalCoord(tileY);
                if (delta.TryGetChest(localX, localY, out ChestState? chest))
                {
                    Vector2 center = new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
                    ReadOnlySpan<StoredItemSlot> slots = chest.Slots;
                    for (int s = 0; s < slots.Length; s++)
                    {
                        if (slots[s].IsEmpty)
                        {
                            continue;
                        }

                        ItemSlot drop = ToItemSlot(in slots[s]);
                        float angle = s / (float)ChestState.SlotCount * MathF.Tau;
                        Vector2 offset = new(MathF.Cos(angle) * 6f, MathF.Sin(angle) * 6f);
                        _groundLoot.Spawn(center + offset, in drop);
                    }

                    delta.SetChest(localX, localY, null);
                    _markChunkDirty(tileX, tileY);
                }
            }

            this.CloseViewersForChest(key, tileX, tileY);
        }
    }

    private void CloseViewersForChest(long key, int tileX, int tileY)
    {
        if (_viewers.Count == 0)
        {
            return;
        }

        _viewerScratch.Clear();
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            if (viewer.Value == key)
            {
                _viewerScratch.Add(viewer.Key);
            }
        }

        for (int i = 0; i < _viewerScratch.Count; i++)
        {
            ulong connId = _viewerScratch[i];
            _ = _viewers.Remove(connId);
            this.Queue(connId, OpStatus.NotFound, tileX, tileY, null);
        }
    }

    private void BroadcastStatus(long key, int tileX, int tileY, OpStatus status, ChestState? chest)
    {
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            if (viewer.Value == key)
            {
                this.Queue(viewer.Key, status, tileX, tileY, chest);
            }
        }
    }

    private void Queue(ulong connectionId, OpStatus status, int tileX, int tileY, ChestState? chest)
    {
        ChestState? snapshotState = chest is not null && !chest.IsEmpty ? chest.Clone() : null;
        ChestStatusSnapshot snapshot = new(status, tileX, tileY, snapshotState);
        _outbound.Pending.ChestStatuses.Add(new OutboundChestStatus(connectionId, snapshot));
    }

    private static StoredItemSlot ToStored(in ItemSlot s) =>
        new((ushort)s.ItemId, s.Quantity, s.InstanceId, s.Durability, s.UpgradeLevel, s.FreshnessSeconds, s.Enchantments.PackedLines, s.Enchantments.AppliedCount);

    private static ItemSlot ToItemSlot(in StoredItemSlot s) =>
        new(s.ItemId, s.Quantity, s.InstanceId, s.Durability, s.UpgradeLevel, s.FreshnessSeconds, new ItemEnchantments(s.EnchantLines, s.EnchantCount));

    private static ulong Target(int tileX, int tileY) => (uint)tileX | ((ulong)(uint)tileY << 32);

    private static long Pack(int tileX, int tileY) => ((long)tileX << 32) | (uint)tileY;

    private static void Unpack(long key, out int tileX, out int tileY)
    {
        tileX = (int)(key >> 32);
        tileY = (int)(uint)key;
    }
}
