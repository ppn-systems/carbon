// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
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
using Carbon.Items.Smelting;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Application.World.Smelting;

/// <summary>
/// Furnaces on the server (ADR-053). A furnace with an owner is used like a chest (<see cref="StructureAccess"/>). Players open a furnace window and move items between their bag and its input, fuel
/// and output slots through queued commands (ADR-017); the world tick then advances only the <em>active</em> furnaces
/// (those that can make progress) with <see cref="FurnaceSmelter"/>, whether or not anyone is near, so a furnace keeps
/// smelting while its owner walks away or logs off. Contents live in the chunk delta of the furnace tile and are saved
/// with it; the lit state travels as the furnace structure's door state. Everything runs under the world lock, and the
/// tick path allocates nothing.
/// </summary>
internal sealed class FurnaceService : IWorldSmeltingService
{
    /// <summary>Ticks between sweeps that spill the contents of demolished furnaces on the ground.</summary>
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
    private readonly ushort _tickRate;
    private readonly WorldTables _tables;
    private readonly OutboundTickBuffer _outbound;
    private readonly GroundLootService _groundLoot;
    private readonly Action<int, int> _markChunkDirty;
    private readonly AreaOfInterest _area;
    private readonly Action<PlayerState> _markInventoryDirty;
    private readonly Func<ulong, bool> _isBagFrozen;
    private readonly List<long> _active = new(64);
    private readonly HashSet<long> _activeSet = new(64);
    private readonly HashSet<long> _stocked = new(64);
    private readonly Dictionary<ulong, long> _viewers = new(16);
    private readonly List<long> _sweepScratch = new(16);
    private readonly List<long> _litScratch = new(8);
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _modified = new(8);

    /// <summary>Initializes a new instance of the <see cref="FurnaceService"/> class.</summary>
    /// <param name="players">Players in the world.</param>
    /// <param name="simulation">The simulation (player positions).</param>
    /// <param name="chunkWorld">The chunk world (furnace structures and the deltas that hold their contents).</param>
    /// <param name="permissions">Who may build for whom, which is who may use an owned furnace.</param>
    /// <param name="tileSize">Tile size in world units.</param>
    /// <param name="tickRate">World ticks per second.</param>
    /// <param name="tables">The tables as they are when read.</param>
    /// <param name="outbound">Outbound tick buffer.</param>
    /// <param name="groundLoot">Ground loot, for the contents of a demolished furnace.</param>
    /// <param name="markChunkDirty">Marks a tile's chunk for saving.</param>
    /// <param name="area">Who is near a tile, told when a furnace's lit state changes.</param>
    /// <param name="markInventoryDirty">Marks a player's inventory for saving.</param>
    /// <param name="isBagFrozen">Whether a player's bag is frozen by an open player-to-player trade (ADR-059).</param>
    public FurnaceService(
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
        AreaOfInterest area,
        Action<PlayerState> markInventoryDirty,
        Func<ulong, bool>? isBagFrozen = null)
    {
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
        _tileSize = tileSize;
        _tickRate = tickRate == 0 ? (ushort)30 : tickRate;
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _groundLoot = groundLoot ?? throw new ArgumentNullException(nameof(groundLoot));
        _markChunkDirty = markChunkDirty ?? throw new ArgumentNullException(nameof(markChunkDirty));
        _area = area ?? throw new ArgumentNullException(nameof(area));
        _markInventoryDirty = markInventoryDirty ?? throw new ArgumentNullException(nameof(markInventoryDirty));
        _isBagFrozen = isBagFrozen ?? (static _ => false);
        _execute = this.Execute;
    }

    /// <summary>Gets the number of furnaces the tick advances.</summary>
    internal int ActiveCount => _active.Count;

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFurnaceOpenAsync(ulong connectionId, int tileX, int tileY, bool open) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.FurnaceOpen, connectionId, Target(tileX, tileY), open ? (ushort)1 : (ushort)0, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFurnaceTransferAsync(
        ulong connectionId,
        int tileX,
        int tileY,
        FurnaceSlot slot,
        bool take,
        ushort bagSlot,
        ushort quantity,
        ushort expectedItemId) =>
        _commands.SubmitTargetedAsync(
            WorldCommandKind.FurnaceTransfer,
            connectionId,
            Target(tileX, tileY),
            (ushort)((byte)slot | (take ? 0x100 : 0)),
            bagSlot,
            quantity | (expectedItemId << 16));

    /// <summary>Fails every queued request (world shutting down or the player list being reset).</summary>
    public void FailPendingCommands() => _commands.FailAll(OpStatus.Conflict);

    /// <summary>Runs the queued furnace requests. Call on the tick, under the world lock.</summary>
    public void DrainLocked() => _commands.Drain(_execute);

    /// <summary>Stops sending furnace updates to a player leaving the world. Call under the world lock.</summary>
    /// <param name="connectionId">The leaving player's connection.</param>
    public void RemoveViewerLocked(ulong connectionId) => _ = _viewers.Remove(connectionId);

    /// <summary>
    /// Rebuilds the active and stocked furnace sets from the loaded chunk deltas (after boot). Call under the world lock.
    /// </summary>
    public void RebuildLocked()
    {
        _active.Clear();
        _activeSet.Clear();
        _stocked.Clear();
        SmeltingTable table = _tables.ItemRules.RecipeCatalog.Smelting;
        ReadOnlySpan<ChunkDelta> deltas = _chunkWorld.Deltas;
        for (int d = 0; d < deltas.Length; d++)
        {
            ChunkDelta delta = deltas[d];
            foreach (KeyValuePair<int, FurnaceState> kvp in delta.Contents.Furnaces)
            {
                int tileX = (delta.ChunkX * Chunk2D.Size) + (kvp.Key % Chunk2D.Size);
                int tileY = (delta.ChunkY * Chunk2D.Size) + (kvp.Key / Chunk2D.Size);
                long key = Pack(tileX, tileY);
                _ = _stocked.Add(key);
                if (FurnaceSmelter.CanProgress(kvp.Value, table))
                {
                    this.Activate(key, kvp.Value);
                }
            }
        }

        // A furnace saved lit that can no longer smelt goes out (the tick only puts out active furnaces).
        for (int d = 0; d < deltas.Length; d++)
        {
            ChunkDelta delta = deltas[d];
            foreach (KeyValuePair<int, StructureTile> kvp in delta.Buildings.Structures)
            {
                int tileX = (delta.ChunkX * Chunk2D.Size) + (kvp.Key % Chunk2D.Size);
                int tileY = (delta.ChunkY * Chunk2D.Size) + (kvp.Key / Chunk2D.Size);
                if (kvp.Value.Type == StructureKind.Furnace && kvp.Value.DoorState == DoorState.Open && !_activeSet.Contains(Pack(tileX, tileY)))
                {
                    _litScratch.Add(Pack(tileX, tileY));
                }
            }
        }

        for (int i = 0; i < _litScratch.Count; i++)
        {
            Unpack(_litScratch[i], out int tileX, out int tileY);
            this.SetLit(tileX, tileY, lit: false);
        }

        _litScratch.Clear();
    }

    /// <summary>Puts back the contents of a furnace built again after a base defence battle (ADR-096 D4).</summary>
    /// <param name="tileX">World tile X.</param>
    /// <param name="tileY">World tile Y.</param>
    /// <param name="state">What it held when it broke.</param>
    public void RestoreLocked(int tileX, int tileY, in FurnaceState state)
    {
        if (state.IsEmpty || !_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) || delta is null)
        {
            return;
        }

        delta.Contents.SetFurnace(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), in state);
        long key = Pack(tileX, tileY);
        _ = _stocked.Add(key);
        if (FurnaceSmelter.CanProgress(state, _tables.ItemRules.RecipeCatalog.Smelting))
        {
            this.Activate(key, in state);
        }

        _markChunkDirty(tileX, tileY);
    }

    /// <summary>
    /// Advances every active furnace by one tick; furnaces that run out of input, fuel or room go out and leave the active
    /// set. Every <see cref="SweepIntervalTicks"/> ticks the contents of furnaces that were demolished are spilled on the
    /// ground. Call on the tick, under the world lock. Allocation-free.
    /// </summary>
    /// <param name="tick">The current world tick.</param>
    public void TickLocked(ulong tick)
    {
        if (_active.Count > 0)
        {
            SmeltingTable table = _tables.ItemRules.RecipeCatalog.Smelting;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                long key = _active[i];
                Unpack(key, out int tileX, out int tileY);
                if (!this.TryGetFurnace(tileX, tileY, out ChunkDelta? delta, out FurnaceState furnace))
                {
                    this.DeactivateAt(i);
                    continue;
                }

                bool wasSmelting = furnace.IsSmelting;
                FurnaceStep step = FurnaceSmelter.Advance(ref furnace, table, _tickRate);
                delta.Contents.SetFurnace(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), in furnace);
                switch (step)
                {
                    case FurnaceStep.Smelting when wasSmelting:
                        break;
                    case FurnaceStep.Smelting:
                    case FurnaceStep.Produced:
                        this.SetLit(tileX, tileY, lit: true);
                        this.Changed(tileX, tileY, in furnace, table);
                        break;
                    case FurnaceStep.Idle:
                    case FurnaceStep.NoFuel:
                    case FurnaceStep.OutputBlocked:
                    default:
                        this.DeactivateAt(i);
                        this.SetLit(tileX, tileY, lit: false);
                        this.Changed(tileX, tileY, in furnace, table);
                        break;
                }
            }
        }

        if (tick % SweepIntervalTicks == 0)
        {
            this.SweepDemolishedLocked();
            this.DismissViewersOfGoneFurnacesLocked();
        }
    }

    /// <summary>Opens or closes a furnace window (synchronous form for the tick and tests). Call under the world lock.</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="tileX">World tile X of the furnace.</param>
    /// <param name="tileY">World tile Y of the furnace.</param>
    /// <param name="open">Whether to open or close.</param>
    /// <returns>The outcome.</returns>
    public OpStatus OpenLocked(ulong connectionId, int tileX, int tileY, bool open)
    {
        if (!open)
        {
            _ = _viewers.Remove(connectionId);
            return OpStatus.Ok;
        }

        OpStatus status = this.Resolve(connectionId, tileX, tileY, out _, out _, out FurnaceState furnace);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        _viewers[connectionId] = Pack(tileX, tileY);
        this.Queue(connectionId, OpStatus.Ok, tileX, tileY, in furnace, _tables.ItemRules.RecipeCatalog.Smelting);
        return OpStatus.Ok;
    }

    /// <summary>
    /// Moves items between the bag and a furnace slot (synchronous form for the tick and tests). Call under the world lock.
    /// </summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="tileX">World tile X of the furnace.</param>
    /// <param name="tileY">World tile Y of the furnace.</param>
    /// <param name="slot">The furnace slot.</param>
    /// <param name="take">Whether to take into the bag.</param>
    /// <param name="bagSlot">The bag slot to put from.</param>
    /// <param name="quantity">Units to move; 0 moves the whole stack.</param>
    /// <param name="expectedItemId">Item id the client saw in the source slot.</param>
    /// <returns>The outcome.</returns>
    public OpStatus TransferLocked(ulong connectionId, int tileX, int tileY, FurnaceSlot slot, bool take, ushort bagSlot, ushort quantity, ushort expectedItemId)
    {
        OpStatus status = this.Resolve(connectionId, tileX, tileY, out PlayerState? state, out ChunkDelta? delta, out FurnaceState furnace);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        ItemRules rules = _tables.ItemRules;
        SmeltingTable table = rules.RecipeCatalog.Smelting;
        InventoryContainer bag = state!.Inventory;
        ReadOnlySpan<ItemSlot> live = bag.Slots;
        Span<ItemSlot> before = stackalloc ItemSlot[live.Length];
        live.CopyTo(before);

        status = take
            ? TakeInto(bag, ref furnace, slot, quantity, expectedItemId, rules)
            : PutFrom(bag, ref furnace, slot, bagSlot, quantity, expectedItemId, rules, table);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        delta!.Contents.SetFurnace(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), in furnace);
        long key = Pack(tileX, tileY);
        if (furnace.IsEmpty)
        {
            _ = _stocked.Remove(key);
        }
        else
        {
            _ = _stocked.Add(key);
        }

        if (FurnaceSmelter.CanProgress(in furnace, table))
        {
            this.Activate(key, in furnace);
        }

        _modified.Clear();
        InventorySlotRules.CollectModifiedSlots(before, bag.Slots, _modified);
        for (int i = 0; i < _modified.Count; i++)
        {
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, _modified[i].SlotIndex, _modified[i].Slot));
        }

        _markInventoryDirty(state);
        _viewers[connectionId] = key;
        this.Changed(tileX, tileY, in furnace, table);
        return OpStatus.Ok;
    }

    private static OpStatus PutFrom(
        InventoryContainer bag,
        ref FurnaceState furnace,
        FurnaceSlot slot,
        ushort bagSlot,
        ushort quantity,
        ushort expectedItemId,
        ItemRules rules,
        SmeltingTable table)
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
        bool accepted = slot switch
        {
            FurnaceSlot.Input => table.TryGetByInput(itemId, out _),
            FurnaceSlot.Fuel => table.AcceptsAsFuel(itemId),
            FurnaceSlot.Output => false,
            _ => false,
        };
        if (!accepted)
        {
            return OpStatus.Conflict;
        }

        ushort heldId = slot == FurnaceSlot.Input ? furnace.InputItemId : furnace.FuelItemId;
        ushort heldCount = slot == FurnaceSlot.Input ? furnace.InputCount : furnace.FuelCount;
        if (heldCount > 0 && heldId != itemId)
        {
            return OpStatus.Conflict;
        }

        int room = Math.Min(rules.GetMaxStackSize(itemId), ushort.MaxValue) - heldCount;
        int moved = Math.Min(Math.Min(quantity == 0 ? source.Quantity : quantity, source.Quantity), room);
        if (moved <= 0)
        {
            return OpStatus.Conflict;
        }

        int left = source.Quantity - moved;
        bag.SetSlot(bagSlot, left > 0 ? source with { Quantity = left } : ItemSlot.Empty);
        if (slot == FurnaceSlot.Input)
        {
            furnace.InputItemId = itemId;
            furnace.InputCount = (ushort)(heldCount + moved);
        }
        else
        {
            furnace.FuelItemId = itemId;
            furnace.FuelCount = (ushort)(heldCount + moved);
        }

        return OpStatus.Ok;
    }

    private static OpStatus TakeInto(InventoryContainer bag, ref FurnaceState furnace, FurnaceSlot slot, ushort quantity, ushort expectedItemId, ItemRules rules)
    {
        (ushort itemId, ushort count) = slot switch
        {
            FurnaceSlot.Input => (furnace.InputItemId, furnace.InputCount),
            FurnaceSlot.Fuel => (furnace.FuelItemId, furnace.FuelCount),
            FurnaceSlot.Output => (furnace.OutputItemId, furnace.OutputCount),
            _ => ((ushort)0, (ushort)0),
        };
        if (count == 0 || (expectedItemId != 0 && itemId != expectedItemId))
        {
            return OpStatus.Conflict;
        }

        int wanted = quantity == 0 ? count : Math.Min(quantity, count);
        ItemSlot incoming = new(itemId, wanted);
        int remainder = PlayerInventoryLayout.TryAddBagItem(bag, in incoming, rules.GetMaxStackSize(itemId));
        int moved = wanted - remainder;
        if (moved <= 0)
        {
            return OpStatus.Conflict;
        }

        ushort left = (ushort)(count - moved);
        ushort leftId = left > 0 ? itemId : (ushort)0;
        switch (slot)
        {
            case FurnaceSlot.Input:
                furnace.InputCount = left;
                furnace.InputItemId = leftId;
                break;
            case FurnaceSlot.Fuel:
                furnace.FuelCount = left;
                furnace.FuelItemId = leftId;
                break;
            case FurnaceSlot.Output:
            default:
                furnace.OutputCount = left;
                furnace.OutputItemId = leftId;
                break;
        }

        return OpStatus.Ok;
    }

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        // Only the two furnace kinds are ever queued here; a bag frozen by a player-to-player trade moves nothing (ADR-059).
        OpStatus status = command.Kind == WorldCommandKind.FurnaceOpen ? this.OpenLocked(command.ConnectionId, command.TileX, command.TileY, command.Arg0 != 0)
            : _isBagFrozen(command.ConnectionId) ? OpStatus.Forbidden
            : this.TransferLocked(
                command.ConnectionId,
                command.TileX,
                command.TileY,
                (FurnaceSlot)(byte)command.Arg0,
                (command.Arg0 & 0x100) != 0,
                command.Arg1,
                (ushort)(command.Arg2 & 0xFFFF),
                (ushort)((uint)command.Arg2 >> 16));
        if (status == OpStatus.Ok)
        {
            this.Succeeded?.Invoke(command);
        }

        return new WorldMutationOutcome(status, 0);
    }

    private OpStatus Resolve(ulong connectionId, int tileX, int tileY, out PlayerState? state, out ChunkDelta? delta, out FurnaceState furnace)
    {
        delta = null;
        furnace = default;
        if (!_players.TryGetByConnection(connectionId, out state) || state.IsDead || !_simulation.Entities.HasTransform(state.Entity))
        {
            return OpStatus.Forbidden;
        }

        if (!_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) ||
            structure.Type != StructureKind.Furnace ||
            structure.IsDestroyed ||
            !_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out delta) ||
            delta is null)
        {
            return OpStatus.NotFound;
        }

        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        if (!StationReach.CanReachTile(_chunkWorld.Buildings, position, _tileSize, tileX, tileY, StationReach.StructureTiles))
        {
            return OpStatus.OutOfRange;
        }

        if (!this.MayUse(state, tileX, tileY))
        {
            return OpStatus.Forbidden;
        }

        _ = delta.Contents.TryGetFurnace(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), out furnace);
        return OpStatus.Ok;
    }

    private bool TryGetFurnace(int tileX, int tileY, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ChunkDelta? delta, out FurnaceState furnace)
    {
        furnace = default;
        if (_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) &&
            structure.Type == StructureKind.Furnace &&
            !structure.IsDestroyed &&
            _chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out delta) &&
            delta is not null)
        {
            _ = delta.Contents.TryGetFurnace(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), out furnace);
            return true;
        }

        delta = null;
        return false;
    }

    private void SweepDemolishedLocked()
    {
        _sweepScratch.Clear();
        foreach (long key in _stocked)
        {
            Unpack(key, out int tileX, out int tileY);
            if (!_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) || structure.Type != StructureKind.Furnace)
            {
                _sweepScratch.Add(key);
            }
        }

        for (int i = 0; i < _sweepScratch.Count; i++)
        {
            long key = _sweepScratch[i];
            _ = _stocked.Remove(key);
            Unpack(key, out int tileX, out int tileY);
            if (!_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) || delta is null)
            {
                continue;
            }

            int localX = Chunk2D.ToLocalCoord(tileX);
            int localY = Chunk2D.ToLocalCoord(tileY);
            if (!delta.Contents.TryGetFurnace(localX, localY, out FurnaceState furnace))
            {
                continue;
            }

            Vector2 at = new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
            this.Spill(at, furnace.InputItemId, furnace.InputCount);
            this.Spill(at + new Vector2(6f, 0f), furnace.FuelItemId, furnace.FuelCount);
            this.Spill(at + new Vector2(-6f, 4f), furnace.OutputItemId, furnace.OutputCount);
            delta.Contents.SetFurnace(localX, localY, default);
            _markChunkDirty(tileX, tileY);
        }
    }

    // An open furnace need not hold anything, so the viewers are asked on their own. Removing the current entry does not
    // disturb the walk.
    private void DismissViewersOfGoneFurnacesLocked()
    {
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            Unpack(viewer.Value, out int tileX, out int tileY);
            if (_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) && structure.Type == StructureKind.Furnace)
            {
                continue;
            }

            _ = _viewers.Remove(viewer.Key);
            this.Queue(viewer.Key, OpStatus.NotFound, tileX, tileY, default, _tables.ItemRules.RecipeCatalog.Smelting);
        }
    }

    private void Spill(Vector2 at, ushort itemId, ushort count)
    {
        if (count > 0 && itemId != 0)
        {
            ItemSlot stack = new(itemId, count);
            _groundLoot.Spawn(at, in stack);
        }
    }

    // A smelt already under way is lit here: the tick lights a furnace only when it starts one, so a furnace that becomes
    // active part-way through (world start, built again after a battle, output taken out) would otherwise stay dark.
    private void Activate(long key, in FurnaceState furnace)
    {
        if (!_activeSet.Add(key))
        {
            return;
        }

        _active.Add(key);
        if (furnace.IsSmelting)
        {
            Unpack(key, out int tileX, out int tileY);
            this.SetLit(tileX, tileY, lit: true);
        }
    }

    private void DeactivateAt(int index)
    {
        long key = _active[index];
        int last = _active.Count - 1;
        _active[index] = _active[last];
        _active.RemoveAt(last);
        _ = _activeSet.Remove(key);
    }

    private void SetLit(int tileX, int tileY, bool lit)
    {
        if (_chunkWorld.Buildings.SetFurnaceLit(tileX, tileY, lit, out StructureTile updated))
        {
            this.ReplicateLit(tileX, tileY, updated);
        }
    }

    private void Changed(int tileX, int tileY, in FurnaceState furnace, SmeltingTable table)
    {
        _markChunkDirty(tileX, tileY);
        if (_viewers.Count == 0)
        {
            return;
        }

        long key = Pack(tileX, tileY);
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            if (viewer.Value != key)
            {
                continue;
            }

            // A right taken back while the window is open ends the pushes, as it ends the transfers.
            if (_players.TryGetByConnection(viewer.Key, out PlayerState? state) && this.MayUse(state, tileX, tileY))
            {
                this.Queue(viewer.Key, OpStatus.Ok, tileX, tileY, in furnace, table);
            }
            else
            {
                _ = _viewers.Remove(viewer.Key);
            }
        }
    }

    private bool MayUse(PlayerState state, int tileX, int tileY) =>
        StructureAccess.MayUse(_chunkWorld.Construction, _permissions, ConstructionService.OwnerIdOf(state.SourceCharacter.Id), tileX, tileY);

    private void Queue(ulong connectionId, OpStatus status, int tileX, int tileY, in FurnaceState furnace, SmeltingTable table)
    {
        float smeltSeconds = table.TryGetByInput(furnace.InputItemId, out SmeltingRecipe recipe) ? recipe.SmeltSeconds : 0f;
        bool lit = _activeSet.Contains(Pack(tileX, tileY)) && furnace.IsSmelting;
        FurnaceStatusSnapshot snapshot = new(status, tileX, tileY, furnace, (float)furnace.ProgressTicks / _tickRate, smeltSeconds, lit);
        _outbound.Pending.FurnaceStatuses.Add(new OutboundFurnaceStatus(connectionId, snapshot));
    }

    // The command queue carries a target as TileX in the low and TileY in the high 32 bits.
    private static ulong Target(int tileX, int tileY) => (uint)tileX | ((ulong)(uint)tileY << 32);

    private static long Pack(int tileX, int tileY) => ((long)tileX << 32) | (uint)tileY;

    private static void Unpack(long key, out int tileX, out int tileY)
    {
        tileX = (int)(key >> 32);
        tileY = (int)(uint)key;
    }

    // Sends a furnace whose lit state changed to the players near it (ADR-053).
    private void ReplicateLit(int tileX, int tileY, StructureTile updated)
    {
        _markChunkDirty(tileX, tileY);
        (int offset, int count) = _area.AppendTileRecipients(tileX, tileY);
        if (count > 0)
        {
            _outbound.Pending.StructureChanges.Add(new OutboundStructureChange(offset, count, tileX, tileY, (byte)updated.Type, (byte)updated.DoorState));
        }
    }
}
