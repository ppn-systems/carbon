// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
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
using Carbon.Contracts.Items;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Storage;

/// <summary>
/// Server-authoritative storage chests (ADR-072): players open a placed <see cref="StructureKind.WoodChest"/> (27 slots,
/// or 54 slots when paired into a double chest) and move item stacks between their bag and chest slots through queued
/// commands (ADR-017). Contents live in the chunk delta of each chest tile and persist across restarts; demolished
/// stocked chests spill their contents as ground loot immediately on removal (with a periodic sweep fallback).
/// Everything runs under the world lock.
/// </summary>
internal sealed class ChestService : IWorldStorageService, IChestAccess
{
    /// <summary>Ticks between sweeps that spill the contents of demolished chests onto the ground.</summary>
    public const int SweepIntervalTicks = 30;

    private readonly WorldCommandQueue _commands = new();

    /// <summary>Gets what is told each command that succeeded on this queue.</summary>
    public Action<WorldCommand>? Succeeded { get; init; }
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly IBuildPermissions _permissions;
    private readonly float _tileSize;
    private readonly WorldTables _tables;
    private readonly OutboundTickBuffer _outbound;
    private readonly GroundLootService _groundLoot;
    private readonly Action<int, int> _markChunkDirty;
    private readonly Action<PlayerState> _markInventoryDirty;
    private readonly Func<ulong, bool> _isBagFrozen;
    private readonly IGameplayEntropy _entropy;
    private readonly IWorldClock _clock;
    private readonly Func<int, int, bool> _isChestBossLocked;
    private readonly string _worldId;
    private readonly Func<int, int, ulong> _ownerOf;
    private readonly HashSet<long> _stocked = new(64);
    private readonly Dictionary<ulong, long> _viewers = new(16);
    private readonly List<long> _sweepScratch = new(16);
    private readonly List<ulong> _viewerScratch = new(8);
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _modified = new(8);
    private readonly StorageWatchers _watchers;

    /// <summary>Gets the chests drawn from without opening them (ADR-123).</summary>
    public NearbyChests Nearby { get; }

    /// <summary>Initializes a new instance of the <see cref="ChestService"/> class.</summary>
    public ChestService(
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        IBuildPermissions permissions,
        float tileSize,
        ushort tickRate,
        WorldTables tables,
        OutboundTickBuffer outbound,
        GroundLootService groundLoot,
        Action<int, int> markChunkDirty,
        Action<PlayerState> markInventoryDirty,
        Func<ulong, bool>? isBagFrozen = null,
        IGameplayEntropy? entropy = null,
        IWorldClock? clock = null,
        Func<int, int, bool>? isChestBossLocked = null,
        string worldId = "")
    {
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
        _tileSize = tileSize;
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _groundLoot = groundLoot ?? throw new ArgumentNullException(nameof(groundLoot));
        _markChunkDirty = markChunkDirty ?? throw new ArgumentNullException(nameof(markChunkDirty));
        _markInventoryDirty = markInventoryDirty ?? throw new ArgumentNullException(nameof(markInventoryDirty));
        _isBagFrozen = isBagFrozen ?? (static _ => false);
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _isChestBossLocked = isChestBossLocked ?? (static (_, _) => false);
        _worldId = worldId ?? throw new ArgumentNullException(nameof(worldId));
        _ownerOf = this.OwnerOf;
        _execute = this.Execute;
        this.Nearby = new NearbyChests(this, players, simulation, chunkWorld, tileSize, tables, outbound, markInventoryDirty, _isBagFrozen);
        _watchers = new StorageWatchers(this.Nearby, players, simulation, tileSize, tickRate, outbound, _clock);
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

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuickStackAsync(ulong connectionId, ulong excludedSlots) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.QuickStack, connectionId, excludedSlots, 0, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitStorageWatchAsync(ulong connectionId, StorageWatchPurpose purpose) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.StorageWatch, connectionId, 0, (ushort)purpose, 0, 0);

    /// <summary>Fails every queued request (world shutting down or player list being reset).</summary>
    public void FailPendingCommands() => _commands.FailAll(OpStatus.Conflict);

    /// <summary>Runs queued chest requests. Call on the tick, under the world lock.</summary>
    public void DrainLocked() => _commands.Drain(_execute);

    /// <summary>Stops sending chest updates to a leaving player. Call under the world lock.</summary>
    public void RemoveViewerLocked(ulong connectionId)
    {
        _ = _viewers.Remove(connectionId);
        _watchers.RemoveLocked(connectionId);
    }

    /// <summary>
    /// Populates a newly materialized village or shrine chest with themed random loot once (ADR-072),
    /// subject to per-village chest caps and role probabilities. Leaves existing stocked chests untouched.
    /// Call under the world lock.
    /// </summary>
    /// <returns><see langword="true"/> if loot was placed into the chest.</returns>
    public bool SeedVillageChestLocked(int tileX, int tileY, VillageBuildingRole role, int siteX, int siteY, int alreadySeededInSite)
    {
        if (!_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) ||
            delta is null)
        {
            return false;
        }

        int localX = Chunk2D.ToLocalCoord(tileX);
        int localY = Chunk2D.ToLocalCoord(tileY);
        if (delta.Contents.TryGetChest(localX, localY, out ChestState? existing) && existing is not null && !existing.IsEmpty)
        {
            return false;
        }

        if (!VillageChestLootRoller.TryRollForSite(
                role,
                tileX,
                tileY,
                siteX,
                siteY,
                alreadySeededInSite,
                _tables.ItemRules,
                _entropy.KeyAt(_clock.CurrentTick),
                out ChestState rolled))
        {
            return false;
        }

        delta.Contents.SetChest(localX, localY, rolled);
        _ = _stocked.Add(Pack(tileX, tileY));
        _markChunkDirty(tileX, tileY);
        return true;
    }

    /// <summary>
    /// Populates an empty chest at (<paramref name="tileX"/>, <paramref name="tileY"/>) with the provided
    /// <paramref name="items"/>. Leaves already-stocked chests untouched. Call under the world lock.
    /// </summary>
    public void SeedLootIfEmptyLocked(int tileX, int tileY, ReadOnlySpan<StoredItemSlot> items, long filledAtUnixMs = 0L)
    {
        if (items.IsEmpty ||
            !_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) ||
            delta is null)
        {
            return;
        }

        int localX = Chunk2D.ToLocalCoord(tileX);
        int localY = Chunk2D.ToLocalCoord(tileY);
        if (delta.Contents.TryGetChest(localX, localY, out ChestState? existing) && existing is not null && !existing.IsEmpty)
        {
            return;
        }

        ChestState chest = new() { FilledAtUnixMs = filledAtUnixMs };
        int count = Math.Min(items.Length, ChestState.SlotCount);
        for (int i = 0; i < count; i++)
        {
            if (!items[i].IsEmpty)
            {
                chest.SetSlot(i, in items[i]);
            }
        }

        if (chest.IsEmpty)
        {
            return;
        }

        delta.Contents.SetChest(localX, localY, chest);
        _ = _stocked.Add(Pack(tileX, tileY));
        _markChunkDirty(tileX, tileY);
        this.RefreshTileViewersLocked(tileX, tileY);
    }

    /// <summary>
    /// Gets whether the chest on the tile holds nothing and was last filled at or before <paramref name="filledAtUnixMs"/>.
    /// Call under the world lock.
    /// </summary>
    public bool IsEmptySinceLocked(int tileX, int tileY, long filledAtUnixMs)
    {
        if (!_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) || delta is null)
        {
            return false;
        }

        return !delta.Contents.TryGetChest(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), out ChestState? chest) ||
            (chest.IsEmpty && chest.FilledAtUnixMs <= filledAtUnixMs);
    }

    /// <summary>Rebuilds the stocked chest set from loaded chunk deltas (after boot). Call under the world lock.</summary>
    public void RebuildLocked()
    {
        _stocked.Clear();
        ReadOnlySpan<ChunkDelta> deltas = _chunkWorld.Deltas;
        for (int d = 0; d < deltas.Length; d++)
        {
            ChunkDelta delta = deltas[d];
            foreach (KeyValuePair<int, ChestState> kvp in delta.Contents.Chests)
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

        _watchers.TickLocked();
    }

    /// <summary>
    /// Immediately spills any items stored in a demolished/destroyed chest tile onto the ground, closes viewers of that
    /// tile, and refreshes viewers of any orthogonal neighbor whose double-chest pairing may have changed.
    /// Call under the world lock.
    /// </summary>
    public void OnStructureRemovedLocked(int tileX, int tileY)
    {
        this.SpillTileLocked(tileX, tileY);
        this.RefreshAdjacentViewersLocked(tileX, tileY);
    }

    /// <summary>
    /// Refreshes open chest windows on orthogonal neighbors when a new <see cref="StructureKind.WoodChest"/> finishes
    /// building beside them (for example upgrading a 27-slot single chest to 54 slots). Call under the world lock.
    /// </summary>
    public void OnStructureCompletedLocked(int tileX, int tileY, StructureKind type)
    {
        if (type == StructureKind.WoodChest)
        {
            this.RefreshAdjacentViewersLocked(tileX, tileY);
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

        OpStatus status = this.Resolve(
            connectionId,
            tileX,
            tileY,
            out _,
            out ChestPair pair,
            out _,
            out ChestState? primaryChest,
            out _,
            out ChestState? secondaryChest);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        _viewers[connectionId] = Pack(tileX, tileY);
        this.Queue(connectionId, OpStatus.Ok, tileX, tileY, (byte)pair.Capacity, primaryChest, secondaryChest);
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
        OpStatus status = this.Resolve(
            connectionId,
            tileX,
            tileY,
            out PlayerState? state,
            out ChestPair pair,
            out ChunkDelta? primaryDelta,
            out ChestState? existingPrimary,
            out ChunkDelta? secondaryDelta,
            out ChestState? existingSecondary);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        // ADR-126 D3: nothing goes into a crypt chest, so junk cannot block its refill.
        if (!take && _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile target) && target.Type == StructureKind.CryptChest)
        {
            return OpStatus.Forbidden;
        }

        ChestState workingPrimary = existingPrimary?.Clone() ?? new ChestState();
        ChestState? workingSecondary = pair.IsDouble ? (existingSecondary?.Clone() ?? new ChestState()) : null;
        int capacity = pair.Capacity;
        ItemRules rules = _tables.ItemRules;
        InventoryContainer bag = state!.Inventory;
        ReadOnlySpan<ItemSlot> live = bag.Slots;
        Span<ItemSlot> before = stackalloc ItemSlot[live.Length];
        live.CopyTo(before);

        status = take
            ? TakeInto(bag, workingPrimary, workingSecondary, capacity, chestSlot, bagSlot, quantity, expectedItemId, rules)
            : PutFrom(bag, workingPrimary, workingSecondary, capacity, chestSlot, bagSlot, quantity, expectedItemId, rules);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        _modified.Clear();
        InventorySlotRules.CollectModifiedSlots(before, bag.Slots, _modified);
        for (int i = 0; i < _modified.Count; i++)
        {
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, _modified[i].SlotIndex, _modified[i].Slot));
        }

        _markInventoryDirty(state);
        _viewers[connectionId] = Pack(tileX, tileY);
        ChestHalves halves = new(pair, primaryDelta!, existingPrimary, secondaryDelta, existingSecondary);
        this.Store(in halves, workingPrimary, workingSecondary);
        return OpStatus.Ok;
    }

    internal static OpStatus PutFrom(
        InventoryContainer bag,
        ChestState primary,
        ChestState? secondary,
        int capacity,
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
            moved = PutAuto(primary, secondary, capacity, in source, itemId, wanted, maxStack);
        }
        else if (chestSlot < capacity)
        {
            moved = PutIntoSlot(primary, secondary, chestSlot, in source, itemId, wanted, maxStack);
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

    private static int PutIntoSlot(
        ChestState primary,
        ChestState? secondary,
        int slotIndex,
        in ItemSlot source,
        ushort itemId,
        int wanted,
        int maxStack)
    {
        StoredItemSlot target = GetSlot(primary, secondary, slotIndex);
        if (target.IsEmpty)
        {
            int placed = Math.Min(wanted, maxStack);
            SetSlot(primary, secondary, slotIndex, ToStored(in source) with { Quantity = placed });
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
            SetSlot(primary, secondary, slotIndex, target with { Quantity = target.Quantity + added, FreshnessSeconds = freshness });
            return added;
        }

        return 0;
    }

    private static int PutAuto(
        ChestState primary,
        ChestState? secondary,
        int capacity,
        in ItemSlot source,
        ushort itemId,
        int wanted,
        int maxStack)
    {
        int remaining = wanted;
        if (source.IsStackable)
        {
            for (int i = 0; i < capacity && remaining > 0; i++)
            {
                StoredItemSlot target = GetSlot(primary, secondary, i);
                if (!target.IsEmpty && target.ItemId == itemId && target.IsStackable && target.Quantity < maxStack)
                {
                    int room = maxStack - target.Quantity;
                    int added = Math.Min(remaining, room);
                    float freshness = ItemSlot.MergeFreshness(target.FreshnessSeconds, source.FreshnessSeconds);
                    SetSlot(primary, secondary, i, target with { Quantity = target.Quantity + added, FreshnessSeconds = freshness });
                    remaining -= added;
                }
            }
        }

        for (int i = 0; i < capacity && remaining > 0; i++)
        {
            if (GetSlot(primary, secondary, i).IsEmpty)
            {
                int placed = Math.Min(remaining, maxStack);
                SetSlot(primary, secondary, i, ToStored(in source) with { Quantity = placed });
                remaining -= placed;
            }
        }

        return wanted - remaining;
    }

    internal static OpStatus TakeInto(
        InventoryContainer bag,
        ChestState primary,
        ChestState? secondary,
        int capacity,
        byte chestSlot,
        ushort bagSlot,
        ushort quantity,
        ushort expectedItemId,
        ItemRules rules)
    {
        if (chestSlot >= capacity)
        {
            return OpStatus.Invalid;
        }

        StoredItemSlot source = GetSlot(primary, secondary, chestSlot);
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
            // Only "wherever it fits" can find no room at all; a chosen slot that takes none is in the way.
            return bagSlot == ushort.MaxValue ? OpStatus.InventoryFull : OpStatus.Conflict;
        }

        int left = source.Quantity - moved;
        SetSlot(primary, secondary, chestSlot, left > 0 ? source with { Quantity = left } : StoredItemSlot.Empty);
        return OpStatus.Ok;
    }

    private static StoredItemSlot GetSlot(ChestState primary, ChestState? secondary, int slotIndex) =>
        slotIndex < ChestState.SlotCount
            ? primary.GetSlot(slotIndex)
            : secondary!.GetSlot(slotIndex - ChestState.SlotCount);

    private static void SetSlot(ChestState primary, ChestState? secondary, int slotIndex, in StoredItemSlot slot)
    {
        if (slotIndex < ChestState.SlotCount)
        {
            primary.SetSlot(slotIndex, in slot);
        }
        else
        {
            secondary!.SetSlot(slotIndex - ChestState.SlotCount, in slot);
        }
    }

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        OpStatus status;
        if (command.Kind == WorldCommandKind.ChestOpen)
        {
            status = this.OpenLocked(command.ConnectionId, command.TileX, command.TileY, command.Arg0 != 0);
        }
        else if (command.Kind == WorldCommandKind.StorageWatch)
        {
            status = _watchers.WatchLocked(command.ConnectionId, (StorageWatchPurpose)command.Arg0);
        }
        else if (command.Kind == WorldCommandKind.QuickStack)
        {
            status = this.ExecuteQuickStack(command);
        }
        else
        {
            status = _isBagFrozen(command.ConnectionId)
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
        }

        if (status == OpStatus.Ok)
        {
            this.Succeeded?.Invoke(command);
        }

        return new WorldMutationOutcome(status, 0);
    }

    private OpStatus ExecuteQuickStack(WorldCommand command)
    {
        // The command's target carries the excluded slot mask as its two tile halves.
        ulong excluded = (uint)command.TileX | ((ulong)(uint)command.TileY << 32);
        OpStatus status = this.Nearby.QuickStackLocked(command.ConnectionId, excluded, out int moved);
        if (status == OpStatus.Ok)
        {
            _outbound.Pending.QuickStacks.Add(new OutboundQuickStack(command.ConnectionId, moved));
        }

        return status;
    }

    private ulong OwnerOf(int tileX, int tileY) =>
        _chunkWorld.Construction.TryGetRecord(tileX, tileY, out StructureRecord record) ? record.OwnerId : 0UL;

    // A crypt chest stays shut while its warden lives (ADR-126).
    private bool IsSealed(int tileX, int tileY, StructureKind type) => type == StructureKind.CryptChest && _isChestBossLocked(tileX, tileY);

    // Whether the player may have the contents of the chest at all, wherever they stand. The guild chest holds the guild
    // vault (ADR-085), never a shared world chest.
    private bool MayOpenLocked(ulong actorId, int tileX, int tileY, StructureKind type) =>
        !GuildVaultWorldService.IsGuildChest(_worldId, tileX, tileY) &&
        !this.IsSealed(tileX, tileY, type) &&
        StructureAccess.MayUse(_chunkWorld.Construction, _permissions, actorId, tileX, tileY);

    private OpStatus Resolve(
        ulong connectionId,
        int tileX,
        int tileY,
        out PlayerState? state,
        out ChestPair pair,
        out ChunkDelta? primaryDelta,
        out ChestState? primaryChest,
        out ChunkDelta? secondaryDelta,
        out ChestState? secondaryChest)
    {
        pair = default;
        primaryDelta = null;
        primaryChest = null;
        secondaryDelta = null;
        secondaryChest = null;
        if (!_players.TryGetByConnection(connectionId, out state) || state.IsDead || !_simulation.Entities.HasTransform(state.Entity))
        {
            return OpStatus.Forbidden;
        }

        if (!_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) ||
            !IsChestTile(structure.Type) ||
            structure.IsDestroyed)
        {
            return OpStatus.NotFound;
        }

        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        if (!StationReach.CanReachTile(_chunkWorld.Buildings, position, _tileSize, tileX, tileY, StationReach.StructureTiles))
        {
            return OpStatus.OutOfRange;
        }

        // A closed chest says why: the warden still lives, or it is not this player's.
        if (this.IsSealed(tileX, tileY, structure.Type))
        {
            return OpStatus.Conflict;
        }

        if (!this.MayOpenLocked(ConstructionService.OwnerIdOf(state.SourceCharacter.Id), tileX, tileY, structure.Type))
        {
            return OpStatus.Forbidden;
        }

        if (!this.TryResolveHalves(tileX, tileY, structure.Type, out ChestHalves halves))
        {
            return OpStatus.NotFound;
        }

        (pair, primaryDelta, primaryChest, secondaryDelta, secondaryChest) = halves;
        return OpStatus.Ok;
    }

    // The one place a chest tile becomes its halves: a double chest only while both chunks are there.
    private bool TryResolveHalves(int tileX, int tileY, StructureKind type, out ChestHalves halves)
    {
        halves = default;
        ChestPair pair = type == StructureKind.WoodChest
            ? ChestPairing.Resolve(_chunkWorld.Buildings, tileX, tileY, _ownerOf)
            : new ChestPair(tileX, tileY, tileX, tileY, false, ChestHalfKind.Standalone);
        ChunkDelta? secondaryDelta = null;
        if (pair.IsDouble &&
            (!_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(pair.SecondaryX), Chunk2D.ToChunkCoord(pair.SecondaryY), out secondaryDelta) ||
             secondaryDelta is null))
        {
            pair = new ChestPair(tileX, tileY, tileX, tileY, false, ChestHalfKind.Standalone);
            secondaryDelta = null;
        }

        if (!_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(pair.PrimaryX), Chunk2D.ToChunkCoord(pair.PrimaryY), out ChunkDelta? primaryDelta) ||
            primaryDelta is null)
        {
            return false;
        }

        _ = primaryDelta.Contents.TryGetChest(Chunk2D.ToLocalCoord(pair.PrimaryX), Chunk2D.ToLocalCoord(pair.PrimaryY), out ChestState? primary);
        ChestState? secondary = null;
        if (pair.IsDouble && secondaryDelta is not null)
        {
            _ = secondaryDelta.Contents.TryGetChest(Chunk2D.ToLocalCoord(pair.SecondaryX), Chunk2D.ToLocalCoord(pair.SecondaryY), out secondary);
        }

        halves = new ChestHalves(pair, primaryDelta, primary, secondaryDelta, secondary);
        return true;
    }

    int IChestAccess.StockedCount => _stocked.Count;

    HashSet<long>.Enumerator IChestAccess.Stocked() => _stocked.GetEnumerator();

    // Never a CryptChest, a village or faction chest, the guild chest or one another player has open.
    bool IChestAccess.MayDrawFrom(ulong connectionId, ulong actorId, int tileX, int tileY) =>
        _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) &&
        structure.Type == StructureKind.WoodChest &&
        !structure.IsDestroyed &&
        !StructureOwners.IsFaction(this.OwnerOf(tileX, tileY)) &&
        this.MayOpenLocked(actorId, tileX, tileY, structure.Type) &&
        !this.IsOpenByAnother(connectionId, tileX, tileY);

    bool IChestAccess.TryGetHalves(int tileX, int tileY, out ChestHalves halves) =>
        this.TryResolveHalves(tileX, tileY, StructureKind.WoodChest, out halves);

    /// <inheritdoc/>
    public void Store(in ChestHalves halves, ChestState? primary, ChestState? secondary)
    {
        ChestPair pair = halves.Pair;
        if (primary is not null)
        {
            halves.PrimaryDelta.Contents.SetChest(Chunk2D.ToLocalCoord(pair.PrimaryX), Chunk2D.ToLocalCoord(pair.PrimaryY), primary);
            this.UpdateStockedFlag(pair.PrimaryX, pair.PrimaryY, primary.IsEmpty);
            _markChunkDirty(pair.PrimaryX, pair.PrimaryY);
        }

        if (secondary is not null && halves.SecondaryDelta is { } delta)
        {
            delta.Contents.SetChest(Chunk2D.ToLocalCoord(pair.SecondaryX), Chunk2D.ToLocalCoord(pair.SecondaryY), secondary);
            this.UpdateStockedFlag(pair.SecondaryX, pair.SecondaryY, secondary.IsEmpty);
            _markChunkDirty(pair.SecondaryX, pair.SecondaryY);
        }

        this.BroadcastStatus(in pair, primary ?? halves.Primary, secondary ?? halves.Secondary);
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
                Unpack(viewer.Value, out int openX, out int openY);
                if (this.HoldsRightLocked(viewer.Key, openX, openY))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void UpdateStockedFlag(int tileX, int tileY, bool isEmpty)
    {
        long key = Pack(tileX, tileY);
        if (isEmpty)
        {
            _ = _stocked.Remove(key);
        }
        else
        {
            _ = _stocked.Add(key);
        }
    }

    private void SweepDemolishedLocked()
    {
        _sweepScratch.Clear();
        foreach (long key in _stocked)
        {
            Unpack(key, out int tileX, out int tileY);
            if (!_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) || !IsChestTile(structure.Type))
            {
                _sweepScratch.Add(key);
            }
        }

        for (int i = 0; i < _sweepScratch.Count; i++)
        {
            Unpack(_sweepScratch[i], out int tileX, out int tileY);
            this.SpillTileLocked(tileX, tileY);
        }
    }

    private void SpillTileLocked(int tileX, int tileY)
    {
        long key = Pack(tileX, tileY);
        _ = _stocked.Remove(key);
        if (_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) &&
            delta is not null)
        {
            int localX = Chunk2D.ToLocalCoord(tileX);
            int localY = Chunk2D.ToLocalCoord(tileY);
            if (delta.Contents.TryGetChest(localX, localY, out ChestState? chest) && chest is not null)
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
                    float angle = s / (float)slots.Length * MathF.Tau;
                    Vector2 offset = new(MathF.Cos(angle) * 6f, MathF.Sin(angle) * 6f);
                    _groundLoot.Spawn(center + offset, in drop);
                }

                delta.Contents.SetChest(localX, localY, null);
                _markChunkDirty(tileX, tileY);
            }
        }

        this.CloseViewersForChest(key, tileX, tileY);
    }

    private void RefreshAdjacentViewersLocked(int tileX, int tileY)
    {
        if (_viewers.Count == 0)
        {
            return;
        }

        this.RefreshTileViewersLocked(tileX - 1, tileY);
        this.RefreshTileViewersLocked(tileX + 1, tileY);
        this.RefreshTileViewersLocked(tileX, tileY - 1);
        this.RefreshTileViewersLocked(tileX, tileY + 1);
    }

    private void RefreshTileViewersLocked(int tileX, int tileY)
    {
        long key = Pack(tileX, tileY);
        if (!this.HasViewersForKey(key))
        {
            return;
        }

        if (!_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) ||
            !IsChestTile(structure.Type) ||
            structure.IsDestroyed)
        {
            return;
        }

        if (!this.TryResolveHalves(tileX, tileY, structure.Type, out ChestHalves halves))
        {
            return;
        }

        (ChestPair pair, _, ChestState? primaryChest, _, ChestState? secondaryChest) = halves;
        byte capacity = (byte)pair.Capacity;
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            if (viewer.Value == key)
            {
                this.PushContentsLocked(viewer.Key, tileX, tileY, capacity, primaryChest, secondaryChest);
            }
        }
    }

    private bool HasViewersForKey(long key)
    {
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            if (viewer.Value == key)
            {
                return true;
            }
        }

        return false;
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
            this.Queue(connId, OpStatus.NotFound, tileX, tileY, ChestState.SlotCount, null, null);
        }
    }

    private void BroadcastStatus(in ChestPair pair, ChestState? primary, ChestState? secondary)
    {
        long primaryKey = Pack(pair.PrimaryX, pair.PrimaryY);
        long secondaryKey = Pack(pair.SecondaryX, pair.SecondaryY);
        byte capacity = (byte)pair.Capacity;
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            if (viewer.Value == primaryKey)
            {
                this.PushContentsLocked(viewer.Key, pair.PrimaryX, pair.PrimaryY, capacity, primary, secondary);
            }
            else if (pair.IsDouble && viewer.Value == secondaryKey)
            {
                this.PushContentsLocked(viewer.Key, pair.SecondaryX, pair.SecondaryY, capacity, primary, secondary);
            }
        }
    }

    // The right is asked again at every push: a viewer who has lost it is closed and no viewer any more. Removing the
    // current entry does not disturb the callers' walk over the viewers.
    private void PushContentsLocked(
        ulong connectionId,
        int tileX,
        int tileY,
        byte capacity,
        ChestState? primary,
        ChestState? secondary)
    {
        if (this.HoldsRightLocked(connectionId, tileX, tileY))
        {
            this.Queue(connectionId, OpStatus.Ok, tileX, tileY, capacity, primary, secondary);
            return;
        }

        _ = _viewers.Remove(connectionId);
        this.Queue(connectionId, OpStatus.Forbidden, tileX, tileY, capacity, null, null);
    }

    private bool HoldsRightLocked(ulong connectionId, int tileX, int tileY) =>
        _players.TryGetByConnection(connectionId, out PlayerState? state) &&
        _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) &&
        this.MayOpenLocked(ConstructionService.OwnerIdOf(state.SourceCharacter.Id), tileX, tileY, structure.Type);

    private void Queue(
        ulong connectionId,
        OpStatus status,
        int tileX,
        int tileY,
        byte capacity,
        ChestState? primary,
        ChestState? secondary)
    {
        ChestState? primarySnapshot = primary is not null && !primary.IsEmpty ? primary.Clone() : null;
        ChestState? secondarySnapshot = secondary is not null && !secondary.IsEmpty ? secondary.Clone() : null;
        ChestStatusSnapshot snapshot = new(status, tileX, tileY, capacity, primarySnapshot, secondarySnapshot);
        _outbound.Pending.ChestStatuses.Add(new OutboundChestStatus(connectionId, snapshot));
    }

    private static StoredItemSlot ToStored(in ItemSlot s) =>
        new((ushort)s.ItemId, s.Quantity, s.InstanceId, s.Durability, s.UpgradeLevel, s.FreshnessSeconds, s.Enchantments.PackedLines, s.Enchantments.AppliedCount, s.Sockets.Packed);

    private static ItemSlot ToItemSlot(in StoredItemSlot s) =>
        new(s.ItemId, s.Quantity, s.InstanceId, s.Durability, s.UpgradeLevel, s.FreshnessSeconds, new ItemEnchantments(s.EnchantLines, s.EnchantCount), new ItemSockets(s.Sockets));

    private static ulong Target(int tileX, int tileY) => (uint)tileX | ((ulong)(uint)tileY << 32);

    private static bool IsChestTile(StructureKind kind) =>
        kind is StructureKind.WoodChest or StructureKind.CryptChest;

    private static long Pack(int tileX, int tileY) => ((long)tileX << 32) | (uint)tileY;

    private static void Unpack(long key, out int tileX, out int tileY)
    {
        tileX = (int)(key >> 32);
        tileY = (int)(uint)key;
    }
}
