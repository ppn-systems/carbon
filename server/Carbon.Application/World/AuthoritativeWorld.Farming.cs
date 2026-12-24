// Copyright (c) 2026 PPN Systems. All rights reserved.

using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Farming;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Hydrology;
using Carbon.Primitives.Random;

namespace Carbon.Application.World;

/// <summary>
/// Farming (ADR-103). A plot is a structure; its crop is a row whose growth is worked out from UTC times and the past
/// weather when somebody looks, so idle plots cost the tick nothing. Weather set by <c>/weather</c> does not water plots:
/// they follow the schedule of ADR-091, which can be computed again for any past time.
/// </summary>
public sealed partial class AuthoritativeWorld
{
    private readonly FarmPlotBook _farm = new();
    private FarmingRules? _farmingRules;
    private FarmingOddsDocument? _farmingOdds;
    private IFarmPlotStore? _farmStore;
    private Func<long, bool>? _rainsIn;
    private ulong _farmNonce;
    private bool _harvestSaveQueued;
    private bool _plotsSaving;

    // Characters that left while plots were unsaved, until a save commits them together.
    private readonly Dictionary<Guid, CharacterRecord> _owedTransfers = [];

    private void ConfigureFarming(AuthoritativeWorldDependencies dependencies)
    {
        _farmingRules = dependencies.Farming;
        _farmingOdds = dependencies.FarmingOdds;
        _farmStore = dependencies.FarmPlots;
        _rainsIn = period => _weatherRules!.Resolve(_entropy.WeatherKey, period) != WeatherKind.Clear;
        _construction.PlotGate = this.CheckNewPlotLocked;
        _construction.FootprintChanged = this.ReconcilePlotsLocked;
    }

    /// <summary>Gets whether a character that left this world still has to be saved here with the plots.</summary>
    internal bool OwesCharacterSaves
    {
        get
        {
            lock (_gate)
            {
                return _owedTransfers.Count > 0;
            }
        }
    }

    private long UtcSeconds => _time.GetUtcNow().ToUnixTimeSeconds();

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFarmActionAsync(ulong connectionId, FarmActionKind action, int tileX, int tileY)
    {
        WorldCommandKind kind = action switch
        {
            FarmActionKind.Plant => WorldCommandKind.FarmPlant,
            FarmActionKind.Water => WorldCommandKind.FarmWater,
            FarmActionKind.Harvest => WorldCommandKind.FarmHarvest,
            FarmActionKind.Clear => WorldCommandKind.FarmClear,
            FarmActionKind.None or _ => default,
        };
        return kind == default
            ? ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Invalid, 0))
            : _commands.SubmitAsync(kind, connectionId, tileX: tileX, tileY: tileY);
    }

    /// <summary>
    /// Plants, waters, harvests or clears the plot with the held item. Synchronous form used by the tick and tests;
    /// handlers use <see cref="SubmitFarmActionAsync"/>. A refused request changes nothing.
    /// </summary>
    public OpStatus TryFarmAction(ulong connectionId, FarmActionKind action, int tileX, int tileY)
    {
        lock (_gate)
        {
            if (_farmingRules is not { } rules || _farmingOdds is null || this.WorldKind != WorldKind.Overworld ||
                !_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead || this.IsBagLocked(connectionId) || !_simulation.Entities.HasTransform(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
            int reach = _construction.Catalog.Rules.BuilderReachTiles;
            if (Math.Abs((long)tileX - (int)MathF.Floor(position.X / this.TileSize)) > reach ||
                Math.Abs((long)tileY - (int)MathF.Floor(position.Y / this.TileSize)) > reach)
            {
                return OpStatus.OutOfRange;
            }

            if (this.IsRidingLocked(state))
            {
                return OpStatus.Invalid; // ADR-105 D3: no work from the saddle.
            }

            byte slotIndex = state.Session.SelectedHotbarSlot;
            ItemSlot held = state.Inventory.GetSlot(slotIndex);
            string heldCode = !held.IsEmpty && _itemRules.ItemCatalog.TryGet(held.ItemId, out ItemCatalogEntry? entry) ? entry.Code : string.Empty;

            this.ReconcilePlotsLocked(tileX, tileY, 1, 1);
            bool standing = _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile) &&
                tile.Type == StructureKind.FarmPlot && !tile.IsDestroyed;
            if (!standing || !_farm.TryGet(tileX, tileY, out FarmPlot plot))
            {
                return action == FarmActionKind.Water
                    ? this.FillWateringCanLocked(state, slotIndex, held, heldCode, tileX, tileY)
                    : OpStatus.NotFound;
            }

            if (!_construction.Permissions.CanModify(ConstructionService.OwnerIdOf(state.SourceCharacter.Id), plot.OwnerId))
            {
                return OpStatus.Forbidden;
            }

            Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
            state.Inventory.Slots.CopyTo(before);
            long now = this.UtcSeconds;
            OpStatus status = action switch
            {
                FarmActionKind.Plant => this.PlantLocked(state, plot, slotIndex, held, heldCode, now),
                FarmActionKind.Water => this.WaterLocked(state, plot, slotIndex, held, heldCode, now),
                FarmActionKind.Harvest => this.HarvestLocked(state, plot, now),
                FarmActionKind.Clear => this.ClearPlotLocked(plot, heldCode, now),
                FarmActionKind.None or _ => OpStatus.Invalid,
            };

            // The asker's view may be behind, so a refusal shows the plot as it is too.
            if (status != OpStatus.Ok)
            {
                this.QueueFarmPlotLocked(plot, removed: false);
                return status;
            }

            _farm.MarkDirty(plot);
            _farm.Touch(plot, state.SourceCharacter.Id);
            this.QueueFarmPlotLocked(plot, removed: false);
            this.StageBagChangesLocked(state, before);
            if (action == FarmActionKind.Harvest)
            {
                this.StartHarvestSaveLocked();
            }

            return OpStatus.Ok;
        }
    }

    private OpStatus PlantLocked(PlayerState state, FarmPlot plot, byte slotIndex, ItemSlot held, string heldCode, long now)
    {
        if (plot.Crop != CropKind.None)
        {
            return OpStatus.Conflict;
        }

        if (!_farmingRules!.TryGetCropOfSeed(heldCode, out CropKind crop))
        {
            return OpStatus.Invalid;
        }

        if (!state.IsCreative)
        {
            state.Inventory.SetSlot(slotIndex, held.Quantity > 1 ? held with { Quantity = held.Quantity - 1 } : ItemSlot.Empty);
        }

        plot.Crop = crop;
        plot.PlantedAt = now;
        plot.GrownSeconds = 0;
        plot.SettledAt = Math.Max(plot.SettledAt, now);
        return OpStatus.Ok;
    }

    private OpStatus WaterLocked(PlayerState state, FarmPlot plot, byte slotIndex, ItemSlot held, string heldCode, long now)
    {
        if (!string.Equals(heldCode, _farmingRules!.WateringCan, StringComparison.Ordinal) || held.Durability < 1f)
        {
            return OpStatus.Invalid;
        }

        if (!state.IsCreative)
        {
            // The durability of the can is the water in it; an empty can stays in the bag.
            state.Inventory.SetSlot(slotIndex, held with { Durability = held.Durability - 1f });
        }

        this.SettleLocked(plot, now);
        plot.WateredUntil = now + _farmingRules.WaterSeconds;
        return OpStatus.Ok;
    }

    private OpStatus FillWateringCanLocked(PlayerState state, byte slotIndex, ItemSlot held, string heldCode, int tileX, int tileY)
    {
        if (!string.Equals(heldCode, _farmingRules!.WateringCan, StringComparison.Ordinal))
        {
            return OpStatus.NotFound;
        }

        if (this.FishingTierLocked(tileX, tileY) == WaterDepthTier.Dry ||
            !_itemRules.Items.TryGet(held.ItemId, out ItemArchetype? can))
        {
            return OpStatus.NotFound;
        }

        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        state.Inventory.SetSlot(slotIndex, held with { Durability = can.MaxDurability });
        this.StageBagChangesLocked(state, before);
        return OpStatus.Ok;
    }

    private OpStatus HarvestLocked(PlayerState state, FarmPlot plot, long now)
    {
        if (!_farmingRules!.TryGet(plot.Crop, out CropDocument crop))
        {
            return OpStatus.NotFound;
        }

        this.SettleLocked(plot, now);
        if (plot.GrownSeconds < _farmingRules.GrowSeconds(plot.Crop))
        {
            return OpStatus.Invalid;
        }

        if (!_itemRules.ItemCatalog.TryGetByCode(crop.Produce, out ItemCatalogEntry? produce) ||
            !_itemRules.ItemCatalog.TryGetByCode(crop.Seed, out ItemCatalogEntry? seed))
        {
            return OpStatus.Invalid;
        }

        FarmingOddsDocument odds = _farmingOdds!;
        DeterministicRandom random = _entropy.KeyAt(_currentTick)
            .CreateRandom(GameplayDomain.Farming, _currentTick, state.Session.PlayerNetworkId, ++_farmNonce);
        ItemSlot crops = new(produce.Id, random.NextInt(odds.ProduceMin, odds.ProduceMax + 1));
        ItemSlot seeds = new(seed.Id, random.NextInt(0, 100) < odds.BonusSeedPercent ? 2 : 1);

        // Both stacks or nothing: a full bag leaves the crop standing.
        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        Span<ItemSlot> buffer = stackalloc ItemSlot[bagLimit];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, buffer, bagLimit);
        if (draft.Add(in crops, _itemRules.GetMaxStackSize(crops.ItemId)) != 0 ||
            draft.Add(in seeds, _itemRules.GetMaxStackSize(seeds.ItemId)) != 0)
        {
            return OpStatus.InventoryFull;
        }

        draft.CommitTo(state.Inventory);
        _codex.RecordItemDiscoveredLocked(state, crops.ItemId);
        plot.Crop = CropKind.None;
        plot.GrownSeconds = 0;
        return OpStatus.Ok;
    }

    private OpStatus ClearPlotLocked(FarmPlot plot, string heldCode, long now)
    {
        if (!string.Equals(heldCode, _farmingRules!.Hoe, StringComparison.Ordinal))
        {
            return OpStatus.Invalid;
        }

        if (plot.Crop == CropKind.None)
        {
            return OpStatus.NotFound;
        }

        plot.Crop = CropKind.None;
        plot.GrownSeconds = 0;
        plot.SettledAt = Math.Max(plot.SettledAt, now);
        return OpStatus.Ok;
    }

    private void StageBagChangesLocked(PlayerState state, ReadOnlySpan<ItemSlot> before)
    {
        _mutationSlotScratch.Clear();
        InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _mutationSlotScratch);
        this.StageMutationSlotsLocked(state.Session.ConnectionId);
        this.MarkCharacterDirtyLocked(state, inventoryChanged: _mutationSlotScratch.Count > 0);
    }

    private long GrownAtLocked(FarmPlot plot, long now) =>
        plot.Crop == CropKind.None || plot.IsBroken
            ? plot.GrownSeconds
            : CropGrowth.GrownAt(
                plot.GrownSeconds,
                plot.SettledAt,
                plot.WateredUntil,
                now,
                _farmingRules!.GrowSeconds(plot.Crop),
                plot.Roofed,
                _weatherRules?.PeriodSeconds ?? 0,
                _weatherRules is null ? null : _rainsIn);

    private void SettleLocked(FarmPlot plot, long now)
    {
        plot.GrownSeconds = this.GrownAtLocked(plot, now);

        // A clock set back must not give the same interval twice.
        plot.SettledAt = Math.Max(plot.SettledAt, now);
    }

    private FarmPlotSnapshot SnapshotPlotLocked(FarmPlot plot, long now, bool removed) =>
        new(
            plot.TileX,
            plot.TileY,
            (byte)plot.Crop,
            (byte)((plot.Roofed ? FarmPlotSync.FlagRoofed : 0) | (removed || plot.IsBroken ? FarmPlotSync.FlagRemoved : 0)),
            (int)this.GrownAtLocked(plot, now),
            (int)Math.Max(0, plot.WateredUntil - now));

    private void QueueFarmPlotLocked(FarmPlot plot, bool removed)
    {
        (int offset, int count) = this.AppendTileRecipientsLocked(plot.TileX, plot.TileY);
        if (count > 0)
        {
            _outbound.Pending.FarmPlots.Add(new OutboundFarmPlot(offset, count, this.SnapshotPlotLocked(plot, this.UtcSeconds, removed)));
        }
    }

    /// <inheritdoc/>
    public bool TryPopulateFarmPlotSync(ulong connectionId, int chunkX, int chunkY, int start, FarmPlotSync packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        lock (_gate)
        {
            if (_farmingRules is null || !_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                !_simulation.Entities.HasTransform(state.Entity) || !_farm.TryGetChunk(chunkX, chunkY, out List<FarmPlot> plots) ||
                start >= plots.Count)
            {
                return false;
            }

            Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
            if (Math.Abs((long)chunkX - Chunk2D.ToChunkCoord((int)MathF.Floor(position.X / this.TileSize))) > ChunkRequestReach ||
                Math.Abs((long)chunkY - Chunk2D.ToChunkCoord((int)MathF.Floor(position.Y / this.TileSize))) > ChunkRequestReach)
            {
                return false;
            }

            int count = Math.Min(FarmPlotSync.MaxPlots, plots.Count - start);
            packet.TileXs = new int[count];
            packet.TileYs = new int[count];
            packet.Crops = new byte[count];
            packet.PlotFlags = new byte[count];
            packet.GrownSeconds = new int[count];
            packet.WateredSeconds = new int[count];
            long now = this.UtcSeconds;
            for (int i = 0; i < count; i++)
            {
                FarmPlotSnapshot plot = this.SnapshotPlotLocked(plots[start + i], now, removed: false);
                packet.TileXs[i] = plot.TileX;
                packet.TileYs[i] = plot.TileY;
                packet.Crops[i] = plot.Crop;
                packet.PlotFlags[i] = plot.Flags;
                packet.GrownSeconds[i] = plot.GrownSeconds;
                packet.WateredSeconds[i] = plot.WateredSeconds;
            }

            return true;
        }
    }

    // ADR-103 D1: farm soil in the Overworld, and no more plots than the limit. Runs on the tick, so builds cannot race.
    private BuildOutcomeCode CheckNewPlotLocked(ulong ownerId, int tileX, int tileY)
    {
        BuildOutcomeCode code = BuildOutcomeCode.Ok;
        SystemNoticeKind notice = default;
        string[] args = [];
        if (_farmingRules is null || this.WorldKind != WorldKind.Overworld ||
            !BuildingFoundation.IsFarmland(_chunkWorld.GetTileAtWorld(tileX, tileY).Biome))
        {
            (code, notice) = (BuildOutcomeCode.InsufficientAffordance, SystemNoticeKind.FarmGroundUnsuitable);
        }
        else if (_farm.CountOf(ownerId) >= _farmingRules.PlotLimit)
        {
            (code, notice) = (BuildOutcomeCode.PermissionDenied, SystemNoticeKind.FarmPlotLimit);
            args = [_farmingRules.PlotLimit.ToString(System.Globalization.CultureInfo.InvariantCulture)];
        }

        if (code != BuildOutcomeCode.Ok)
        {
            foreach (KeyValuePair<ulong, PlayerState> pair in _players)
            {
                if (ConstructionService.OwnerIdOf(pair.Value.SourceCharacter.Id) == ownerId)
                {
                    this.QueueSystemNoticeLocked(pair.Key, notice, args);
                }
            }
        }

        return code;
    }

    // Every change of a structure comes through here: the rows follow the plots, and a roof that came or went closes the
    // growth counted under the old one.
    private void ReconcilePlotsLocked(int tileX, int tileY, int width, int height)
    {
        if (_farmingRules is null)
        {
            return;
        }

        for (int y = tileY; y < tileY + Math.Max(1, height); y++)
        {
            for (int x = tileX; x < tileX + Math.Max(1, width); x++)
            {
                this.ReconcilePlotLocked(x, y);
            }
        }

        this.RefreshRoofsLocked(tileX, tileY);
    }

    private bool TryFindPlotStructureLocked(int tileX, int tileY, out ulong ownerId)
    {
        ownerId = 0;
        if (_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile tile) && tile.Type == StructureKind.FarmPlot && !tile.IsDestroyed)
        {
            ownerId = _chunkWorld.Construction.TryGetRecord(tileX, tileY, out StructureRecord record) ? record.OwnerId : 0;
            return true;
        }

        if (_chunkWorld.Construction.TryGetSiteAt(tileX, tileY, out _, out _, out ConstructionSite site) && site.Type == StructureKind.FarmPlot)
        {
            ownerId = site.OwnerId;
            return true;
        }

        return false;
    }

    private void ReconcilePlotLocked(int tileX, int tileY)
    {
        bool exists = this.TryFindPlotStructureLocked(tileX, tileY, out ulong owner);
        if (_farm.TryGet(tileX, tileY, out FarmPlot plot))
        {
            if (exists && plot.OwnerId == owner)
            {
                if (plot.IsBroken)
                {
                    plot.IsBroken = false;
                    plot.SettledAt = Math.Max(plot.SettledAt, this.UtcSeconds);
                    _farm.MarkDirty(plot);
                    this.QueueFarmPlotLocked(plot, removed: false);
                }

                return;
            }

            // ADR-113 D1: a plot broken in a running battle keeps its row, crop and place in the owner's count.
            if (!exists && _defence.IsLocked(tileX, tileY) && _defence.TryGetRuin(tileX, tileY, out DefenceRuin? ruin) &&
                ruin!.Type == StructureKind.FarmPlot)
            {
                if (!plot.IsBroken)
                {
                    this.SettleLocked(plot, this.UtcSeconds);
                    plot.IsBroken = true;
                    _farm.MarkDirty(plot);
                    this.QueueFarmPlotLocked(plot, removed: true);
                }

                return;
            }

            _farm.Remove(plot);
            this.QueueFarmPlotLocked(plot, removed: true);
        }

        if (exists)
        {
            FarmPlot added = new()
            {
                TileX = tileX,
                TileY = tileY,
                OwnerId = owner,
                SettledAt = this.UtcSeconds,
                Roofed = _chunkWorld.Buildings.IsRoofedAt(tileX, tileY),
            };
            _farm.Add(added);
            this.QueueFarmPlotLocked(added, removed: false);
        }
    }

    private void RefreshRoofsLocked(int tileX, int tileY)
    {
        if (_farm.Count == 0)
        {
            return;
        }

        const int Span = RoomDetector.DefaultMaxRoofSpan * 2;
        for (int cy = Chunk2D.ToChunkCoord(tileY - Span); cy <= Chunk2D.ToChunkCoord(tileY + Span); cy++)
        {
            for (int cx = Chunk2D.ToChunkCoord(tileX - Span); cx <= Chunk2D.ToChunkCoord(tileX + Span); cx++)
            {
                if (!_farm.TryGetChunk(cx, cy, out List<FarmPlot> plots))
                {
                    continue;
                }

                foreach (FarmPlot plot in plots)
                {
                    bool roofed = _chunkWorld.Buildings.IsRoofedAt(plot.TileX, plot.TileY);
                    if (roofed == plot.Roofed)
                    {
                        continue;
                    }

                    this.SettleLocked(plot, this.UtcSeconds);
                    plot.Roofed = roofed;
                    _farm.MarkDirty(plot);
                    this.QueueFarmPlotLocked(plot, removed: false);
                }
            }
        }
    }

    // CARBON_DEBUG_FARM: the ripe row lies just north of the spawn; the three western columns stay watered.
    private void PlantDebugFarmLocked(int spawnX, int spawnY)
    {
        if (_farmingRules is null)
        {
            return;
        }

        ReadOnlySpan<int> percents = [100, 70, 40, 0];
        long now = this.UtcSeconds;
        for (int row = 0; row < percents.Length; row++)
        {
            for (int column = 0; column < (int)CropKind.Moonflower; column++)
            {
                int x = spawnX - 3 + column;
                int y = spawnY - 1 - row;
                _chunkWorld.Buildings.ForcePlaceStructure(x, y, StructureKind.FarmPlot);
                this.ReconcilePlotLocked(x, y);
                if (_farm.TryGet(x, y, out FarmPlot plot))
                {
                    plot.Crop = (CropKind)(column + 1);
                    plot.GrownSeconds = _farmingRules.GrowSeconds(plot.Crop) * percents[row] / 100;
                    plot.SettledAt = now;
                    plot.WateredUntil = column < 3 ? now + _farmingRules.WaterSeconds : 0;
                }
            }
        }
    }

    // A character that leaves while plots are unsaved is saved with them, as in a flush: its bag never runs ahead of them.
    // Until then no other world saves it.
    private void OweUnsavedPlotsLocked(CharacterRecord character)
    {
        if (_farmStore is not null && (_farm.HasChanges || _plotsSaving))
        {
            _owedTransfers[character.Id] = character;
            _persistence.Owe(character.Id);
        }
    }

    private async Task SaveTransferredCharacterAsync(CharacterRecord character, CancellationToken ct)
    {
        await _treasureLedger.EnterAsync(ct).ConfigureAwait(false);
        try
        {
            bool owed;
            lock (_gate)
            {
                owed = _owedTransfers.ContainsKey(character.Id);
            }

            if (!owed)
            {
                await _flusher.SaveSingleCharacterAsync(character, ct).ConfigureAwait(false);
                return;
            }

            if (await this.SaveRowsGatedAsync(ct).ConfigureAwait(false) is { } failures)
            {
                throw new AggregateException("The transferred character was not saved.", failures);
            }
        }
        finally
        {
            _treasureLedger.Exit();
        }
    }

    // The owed records join the batch by hand: their characters have left. One whose hunt was not saved waits, and so do
    // its plots. Returns the added records.
    private List<CharacterRecord> AddOwedLocked(
        WorldPersistenceFlusher.FlushBatch batch, TreasureHuntLedger.Batch hunts, bool huntsFailed, bool traded)
    {
        List<CharacterRecord> added = [];
        HashSet<Guid> waiting = [];
        foreach ((Guid id, CharacterRecord left) in _owedTransfers)
        {
            if (huntsFailed && (traded || hunts.HasHuntOf(id)))
            {
                _ = waiting.Add(id);
            }
            else if (!batch.Characters.Exists(c => c.Id == id))
            {
                // Back in this world, the live state is the newer one.
                added.Add(_persistence.TryGetPending(_players.Values, id, out CharacterRecord? live) ? live! : left);
            }
        }

        _flusher.HoldBackPlotsLocked(batch, waiting);
        batch.Characters.AddRange(added);
        return added;
    }

    // Call once the batch is saved: an owed character that was in it, with no failure, is free again.
    private void SettleOwedLocked(WorldPersistenceFlusher.FlushBatch batch)
    {
        if (batch.HasCharacterFailure || batch.HasFarmFailure)
        {
            return;
        }

        foreach (CharacterRecord saved in batch.Characters)
        {
            if (_owedTransfers.Remove(saved.Id))
            {
                _persistence.Settle(saved.Id);
            }
        }
    }

    /// <summary>Gets the save started by the latest harvest.</summary>
    internal Task HarvestSave { get; private set; } = Task.CompletedTask;

    // A harvested crop is in the bag before its plot is saved, and another commit may write the bag: save both at once.
    private void StartHarvestSaveLocked()
    {
        if (_farmStore is not null && !_harvestSaveQueued)
        {
            _harvestSaveQueued = true;
            this.HarvestSave = Task.Run(this.SaveHarvestAsync);
        }
    }

    private async Task SaveHarvestAsync()
    {
        try
        {
            await _treasureLedger.EnterAsync(CancellationToken.None).ConfigureAwait(false);
            try
            {
                lock (_gate)
                {
                    _harvestSaveQueued = false;
                }

                if (await this.SaveRowsGatedAsync(CancellationToken.None).ConfigureAwait(false) is { } failures)
                {
                    _logger.LogWarning(new AggregateException(failures), "Saving a harvest failed; the next flush retries.");
                }
            }
            finally
            {
                _treasureLedger.Exit();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Saving a harvest failed; the next flush retries.");
        }
    }

    private async Task<IReadOnlyList<FarmPlotRecord>> ReadFarmPlotsAsync(CancellationToken ct) =>
        _farmStore is null ? [] : await _farmStore.LoadAsync(this.WorldId, ct).ConfigureAwait(false);

    // The buildings are already in: a row without its plot is dropped. A plot rebuilt just now did not grow while it was
    // in ruins (ADR-113 D4).
    private void ImportFarmPlotsLocked(IReadOnlyList<FarmPlotRecord> records, List<(int X, int Y)> rebuilt)
    {
        foreach (FarmPlotRecord record in records)
        {
            if (_farm.TryGet(record.TileX, record.TileY, out _))
            {
                continue;
            }

            FarmPlot plot = new()
            {
                TileX = record.TileX,
                TileY = record.TileY,
                OwnerId = record.OwnerId,
                Crop = (CropKind)record.Crop,
                PlantedAt = record.PlantedAt,
                GrownSeconds = record.GrownSeconds,
                SettledAt = record.SettledAt,
                WateredUntil = record.WateredUntil,
                Roofed = _chunkWorld.Buildings.IsRoofedAt(record.TileX, record.TileY),
            };
            _farm.Add(plot, saved: true);
            if (!this.TryFindPlotStructureLocked(record.TileX, record.TileY, out _))
            {
                _farm.Remove(plot);
            }
            else if (rebuilt.Contains((record.TileX, record.TileY)))
            {
                plot.SettledAt = Math.Max(plot.SettledAt, this.UtcSeconds);
                _farm.MarkDirty(plot);
            }
        }

        // A rebuilt plot that had no row gets an empty one.
        foreach ((int x, int y) in rebuilt)
        {
            this.ReconcilePlotsLocked(x, y, 1, 1);
        }
    }
}
