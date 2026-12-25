// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using System.Threading;
using System;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Economy.Trading;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Application.World.Commerce;

/// <summary>
/// Trading with village traders (ADR-025): requests are queued like every world command (ADR-017) and drained on the
/// tick under the world lock; stock comes from <see cref="TraderBook"/> (seeded per restock epoch, only sales are state);
/// buy and sell need a live trader NPC within <see cref="EconomyService.VendorRangeSq"/>. Successful requests stage the
/// changed slots, the wallet and a fresh trader stock into the outbound tick buffer. Sales persist through
/// <see cref="ITraderStockStore"/>.
/// </summary>
internal sealed class TradeService : IWorldTradeService
{
    private readonly WorldCommandQueue _commands = new();
    private readonly TraderBook _book;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actors;
    private readonly WorldTables _tables;
    private readonly OutboundTickBuffer _outbound;
    private readonly TimeProvider _time;
    private readonly Func<ulong, bool> _isBagFrozen;
    private readonly IWorldClock _clock;
    private readonly Action<PlayerState> _markDirty;
    private readonly ITraderStockStore _store;
    private readonly Func<ulong, int> _stageOf;

    // Cached once: a method-group conversion per tick would allocate a delegate on the hot path.
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _modified = new(8);

    /// <summary>Initializes a new instance of the <see cref="TradeService"/> class.</summary>
    public TradeService(
        GameplayKey stockKey,
        PlayerRegistry players,
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actors,
        WorldTables tables,
        OutboundTickBuffer outbound,
        TimeProvider time,
        IWorldClock clock,
        Action<PlayerState> markDirty,
        ITraderStockStore? store,
        Func<ulong, int> stageOf,
        Func<ulong, bool>? isBagFrozen = null)
    {
        _book = new TraderBook(stockKey);
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _actors = actors ?? throw new ArgumentNullException(nameof(actors));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _markDirty = markDirty ?? throw new ArgumentNullException(nameof(markDirty));
        _store = store ?? NullTraderStockStore.Instance;
        _stageOf = stageOf ?? throw new ArgumentNullException(nameof(stageOf));
        _isBagFrozen = isBagFrozen ?? (static _ => false);
        _execute = this.Execute;
    }

    /// <summary>Profile id of the blacksmith, who also repairs gear (ADR-025 D17).</summary>
    public const string BlacksmithProfile = "blacksmith";

    /// <summary>Profile id of the ore broker.</summary>
    public const string OreBrokerProfile = "ore_broker";

    /// <summary>Profile id of the food provisioner.</summary>
    public const string ProvisionerProfile = "provisioner";

    /// <summary>Profile id of the skill scroll merchant.</summary>
    public const string ScrollMerchantProfile = "scroll_merchant";

    /// <summary>Completes every queued, unprocessed trade command with a failure status (host shutdown, ADR-017 D4).</summary>
    public void FailPendingCommands() => _commands.FailAll(OpStatus.Conflict);

    /// <summary>Maps a profile id to its wire kind.</summary>
    public static TraderKind KindOf(string? profileId) => profileId switch
    {
        "merchant" => TraderKind.Merchant,
        "general" => TraderKind.General,
        BlacksmithProfile => TraderKind.Blacksmith,
        OreBrokerProfile => TraderKind.OreBroker,
        ProvisionerProfile => TraderKind.Provisioner,
        ScrollMerchantProfile => TraderKind.ScrollMerchant,
        // None is the wandering trader alone: the window hides its sell side. An unknown (modded) profile trades as a general store.
        WanderingSchedule.ProfileId => TraderKind.None,
        _ => TraderKind.General,
    };

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTraderOpenAsync(ulong connectionId, ulong traderNetworkId) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.TraderOpen, connectionId, traderNetworkId, 0, 0, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTraderSellBatchAsync(ulong connectionId, ulong traderNetworkId, ushort[] slotIndices, ushort[] itemIds, ushort[] quantities, long expectedGold)
    {
        ArgumentNullException.ThrowIfNull(slotIndices);
        ArgumentNullException.ThrowIfNull(itemIds);
        ArgumentNullException.ThrowIfNull(quantities);
        return !IsWellFormed(slotIndices.Length, itemIds.Length, quantities.Length, PlayerInventoryLayout.BagLimit)
            ? ValueTask.FromResult(Refused(OpStatus.Invalid, TradeBatchError.InvalidRequest))
            : _commands.SubmitTargetedAsync(WorldCommandKind.TraderSellBatch, connectionId, traderNetworkId, new BatchPayload(slotIndices, null, itemIds, quantities, 0, expectedGold));
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTraderBuyBatchAsync(ulong connectionId, ulong traderNetworkId, long epoch, byte[] stockSlots, ushort[] itemIds, ushort[] quantities, long expectedGold)
    {
        ArgumentNullException.ThrowIfNull(stockSlots);
        ArgumentNullException.ThrowIfNull(itemIds);
        ArgumentNullException.ThrowIfNull(quantities);
        return !IsWellFormed(stockSlots.Length, itemIds.Length, quantities.Length, TraderCatalog.MaxSlots)
            ? ValueTask.FromResult(Refused(OpStatus.Invalid, TradeBatchError.InvalidRequest))
            : _commands.SubmitTargetedAsync(WorldCommandKind.TraderBuyBatch, connectionId, traderNetworkId, new BatchPayload(null, stockSlots, itemIds, quantities, epoch, expectedGold));
    }

    /// <summary>Runs the queued trade requests. Call on the tick, under the world lock.</summary>
    public void DrainLocked() => _commands.Drain(_execute);

    /// <summary>Opens a trader (synchronous form for the tick and tests). Call under the world lock.</summary>
    public OpStatus OpenLocked(ulong connectionId, ulong traderNetworkId) =>
        this.TryResolve(connectionId, traderNetworkId, out PlayerState? state, out TraderIdentity trader, out GameEconomy? economy) is OpStatus status && status != OpStatus.Ok
            ? status
            : this.QueueStock(state!, traderNetworkId, trader, economy!);

    /// <summary>
    /// Sells a whole basket at the economy's vendor sell prices, all or nothing (ADR-025 D18; synchronous form). A
    /// refusal for changed prices still pushes a fresh stock, so the window can show them for a re-confirm. Call under
    /// the world lock.
    /// </summary>
    public WorldMutationOutcome SellBatchLocked(ulong connectionId, ulong traderNetworkId, ReadOnlySpan<TradeLine> lines, long expectedGold)
    {
        OpStatus status = this.TryResolve(connectionId, traderNetworkId, out PlayerState? state, out TraderIdentity trader, out GameEconomy? economy);
        if (status != OpStatus.Ok)
        {
            return Refused(status, TradeBatchError.None);
        }

        if (!economy!.Traders!.TryGet(trader.ProfileId, out TraderProfile profile))
        {
            return Refused(OpStatus.NotFound, TradeBatchError.None);
        }

        InventoryContainer bag = state!.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[bag.Slots.Length];
        bag.Slots.CopyTo(before);
        TradeBatchOutcome sold = economy.Vendor.TrySellBatch(state.Wallet, bag, lines, PlayerInventoryLayout.BagLimit, expectedGold, _clock.CurrentTick, profile);
        return this.Finish(sold, state, before, traderNetworkId, trader, economy);
    }

    /// <summary>Buys a whole cart, all or nothing (ADR-025 D18; synchronous form). Call under the world lock.</summary>
    public WorldMutationOutcome BuyBatchLocked(ulong connectionId, ulong traderNetworkId, ReadOnlySpan<TradeLine> lines, long epoch, long expectedGold)
    {
        OpStatus status = this.TryResolve(connectionId, traderNetworkId, out PlayerState? state, out TraderIdentity trader, out GameEconomy? economy);
        if (status != OpStatus.Ok)
        {
            return Refused(status, TradeBatchError.None);
        }

        InventoryContainer bag = state!.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[bag.Slots.Length];
        bag.Slots.CopyTo(before);
        TradeBatchOutcome bought = _book.TryBuyBatch(
            economy!.Traders!,
            economy.Prices,
            trader,
            _time.GetUtcNow().ToUnixTimeSeconds(),
            state.Wallet,
            bag,
            lines,
            epoch,
            expectedGold,
            this.PriceStage(state, economy),
            Math.Min(PlayerInventoryLayout.BagLimit, bag.Capacity),
            _clock.CurrentTick);
        return this.Finish(bought, state, before, traderNetworkId, trader, economy);
    }

    /// <summary>Reads the persisted sales. Call once at boot, then pass them to <see cref="ImportSalesLocked"/>.</summary>
    public Task<IReadOnlyList<TraderStockRecord>> ReadSalesAsync(CancellationToken ct = default) => _store.LoadAllAsync(ct);

    /// <summary>Imports persisted sales. Call under the world lock.</summary>
    public void ImportSalesLocked(IReadOnlyList<TraderStockRecord> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        foreach (TraderStockRecord row in rows)
        {
            int[] sold = new int[row.Sold.Length / 4];
            for (int i = 0; i < sold.Length; i++)
            {
                sold[i] = BinaryPrimitives.ReadInt32LittleEndian(row.Sold.AsSpan(i * 4));
            }

            _book.Import(new TraderSalesRecord(unchecked((ulong)row.TraderKey), row.Epoch, sold));
        }
    }

    /// <summary>Takes the sales changed since the last flush. Call under the world lock.</summary>
    public List<TraderSalesRecord> DrainDirtyLocked()
    {
        List<TraderSalesRecord> dirty = [];
        _book.DrainDirty(dirty);
        return dirty;
    }

    /// <summary>Saves drained sales outside the world lock; on failure pass them to <see cref="RequeueLocked"/>.</summary>
    public Task SaveAsync(List<TraderSalesRecord> dirty, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(dirty);
        if (dirty.Count == 0)
        {
            return Task.CompletedTask;
        }

        List<TraderStockRecord> rows = new(dirty.Count);
        foreach (TraderSalesRecord record in dirty)
        {
            byte[] blob = new byte[record.Sold.Length * 4];
            for (int i = 0; i < record.Sold.Length; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(blob.AsSpan(i * 4), record.Sold[i]);
            }

            rows.Add(new TraderStockRecord(unchecked((long)record.TraderKey), record.Epoch, blob));
        }

        return _store.SaveBatchAsync(rows, ct);
    }

    /// <summary>Marks sales whose save failed dirty again, for the next flush. Call under the world lock.</summary>
    public void RequeueLocked(List<TraderSalesRecord> dirty)
    {
        ArgumentNullException.ThrowIfNull(dirty);
        foreach (TraderSalesRecord record in dirty)
        {
            _book.MarkDirty(record.TraderKey);
        }
    }

    // The stage the price bands read, the same for the quote and the purchase.
    private ushort PriceStage(PlayerState state, GameEconomy economy) =>
        (ushort)Math.Clamp(_stageOf(state.Power), 1, economy.Config.MaxLevel);

    private static bool IsWellFormed(int slots, int items, int quantities, int maxLines) =>
        slots > 0 && slots <= maxLines && items == slots && quantities == slots;

    private static WorldMutationOutcome Refused(OpStatus status, TradeBatchError error, int line = -1) =>
        new(status, new TraderBatchReceipt(error, line is >= 0 and < byte.MaxValue ? (byte)line : byte.MaxValue).Pack());

    private WorldMutationOutcome Finish(in TradeBatchOutcome outcome, PlayerState state, ReadOnlySpan<ItemSlot> before, ulong traderNetworkId, in TraderIdentity trader, GameEconomy economy)
    {
        if (!outcome.IsOk)
        {
            // Both mean the buyer's stock is out of date, so they get the stock as it is now.
            if (outcome.Error is TradeBatchError.PricesChanged or TradeBatchError.SoldOut)
            {
                _ = this.QueueStock(state, traderNetworkId, trader, economy);
            }

            return Refused(TradeBatchOutcome.ToOpStatus(outcome.Error), outcome.Error, outcome.Line);
        }

        this.StageChanges(state, before);
        OpStatus stock = this.QueueStock(state, traderNetworkId, trader, economy);
        return new WorldMutationOutcome(stock, new TraderBatchReceipt(TradeBatchError.None, byte.MaxValue).Pack());
    }

    private WorldMutationOutcome ExecuteBatch(in WorldCommand command, ulong trader)
    {
        if (command.Payload is not BatchPayload batch)
        {
            return Refused(OpStatus.Invalid, TradeBatchError.InvalidRequest);
        }

        int lineCount = batch.SellSlots?.Length ?? batch.BuySlots?.Length ?? 0;
        if (lineCount == 0 || lineCount > PlayerInventoryLayout.BagLimit)
        {
            return Refused(OpStatus.Invalid, TradeBatchError.InvalidRequest);
        }

        Span<TradeLine> lines = stackalloc TradeLine[PlayerInventoryLayout.BagLimit];
        if (batch.SellSlots is { } sellSlots)
        {
            for (int i = 0; i < lineCount; i++)
            {
                lines[i] = new TradeLine(sellSlots[i], batch.ItemIds[i], batch.Quantities[i]);
            }
        }
        else
        {
            byte[] buySlots = batch.BuySlots!;
            for (int i = 0; i < lineCount; i++)
            {
                lines[i] = new TradeLine(buySlots[i], batch.ItemIds[i], batch.Quantities[i]);
            }
        }

        ReadOnlySpan<TradeLine> used = lines[..lineCount];
        return command.Kind == WorldCommandKind.TraderSellBatch
            ? this.SellBatchLocked(command.ConnectionId, trader, used, batch.ExpectedGold)
            : this.BuyBatchLocked(command.ConnectionId, trader, used, batch.Epoch, batch.ExpectedGold);
    }

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        ulong trader = (uint)command.TileX | ((ulong)(uint)command.TileY << 32);
        if (command.Kind is WorldCommandKind.TraderSellBatch or WorldCommandKind.TraderBuyBatch)
        {
            // A bag frozen by an open player-to-player trade sells and buys nothing (ADR-059).
            return _isBagFrozen(command.ConnectionId)
                ? Refused(OpStatus.Forbidden, TradeBatchError.InvalidRequest)
                : this.ExecuteBatch(command, trader);
        }

        OpStatus status = command.Kind switch
        {
            WorldCommandKind.TraderOpen => this.OpenLocked(command.ConnectionId, trader),
            WorldCommandKind.TraderSellBatch or WorldCommandKind.TraderBuyBatch => OpStatus.Invalid,
            WorldCommandKind.HarvestProp or WorldCommandKind.PlaceStructure or WorldCommandKind.PlaceStructureBatch or
            WorldCommandKind.DemolishStructure or WorldCommandKind.RepairStructure or WorldCommandKind.UninstallStructure or
            WorldCommandKind.ToggleDoor or WorldCommandKind.ToggleNoRoof or WorldCommandKind.UpdateBuildPermission or
            WorldCommandKind.SetResting or WorldCommandKind.SelectHotbarSlot or
            WorldCommandKind.FarmPlant or WorldCommandKind.FarmWater or WorldCommandKind.FarmHarvest or WorldCommandKind.FarmClear or
            WorldCommandKind.CraftRecipe or WorldCommandKind.MoveInventorySlot or WorldCommandKind.UpgradeInventoryItem or
            WorldCommandKind.DropInventoryItem or WorldCommandKind.SplitInventorySlot or WorldCommandKind.SortInventory or
            WorldCommandKind.DestroyInventoryItem or
            WorldCommandKind.RepairItem or WorldCommandKind.EnchantItem or WorldCommandKind.SocketItem or WorldCommandKind.AllocateCharacterPoint or WorldCommandKind.EquipSkillSlot or
            WorldCommandKind.ShrinePray or WorldCommandKind.WaystoneRename or
            WorldCommandKind.SkillTraining or WorldCommandKind.CharacterRespec or
            WorldCommandKind.CreativeSpawnItem or WorldCommandKind.CreativeFlight or
            WorldCommandKind.Respawn or WorldCommandKind.FurnaceOpen or WorldCommandKind.FurnaceTransfer or
            WorldCommandKind.ChestOpen or WorldCommandKind.ChestTransfer or WorldCommandKind.QuickStack or WorldCommandKind.StorageWatch or
            WorldCommandKind.FishingCast or WorldCommandKind.FishingReel or WorldCommandKind.TreasureDig or WorldCommandKind.SeasonExchange or WorldCommandKind.SeasonSwitch or
            WorldCommandKind.QuestAccept or WorldCommandKind.QuestTurnIn or WorldCommandKind.QuestTrack or WorldCommandKind.QuestSkip or
            WorldCommandKind.BountyAccept or WorldCommandKind.BountyAbandon or WorldCommandKind.BountyClaim or
            WorldCommandKind.AuctionOpen or WorldCommandKind.AuctionCreate or WorldCommandKind.AuctionBuy or
            WorldCommandKind.AuctionCancel or WorldCommandKind.AuctionClaim or
            WorldCommandKind.MailOpen or WorldCommandKind.MailSend or WorldCommandKind.MailClaim or
            WorldCommandKind.GuildVaultOpen or WorldCommandKind.GuildVaultDeposit or WorldCommandKind.GuildVaultWithdraw or
            WorldCommandKind.GuildVaultDonate or
            WorldCommandKind.PlayerTradeRequest or WorldCommandKind.PlayerTradeRespond or WorldCommandKind.PlayerTradeOffer or
            WorldCommandKind.PlayerTradeCommand or WorldCommandKind.DuelCommand or WorldCommandKind.GuildWarCommand or WorldCommandKind.PetCommand => OpStatus.Invalid,
            _ => OpStatus.Invalid,
        };
        return new WorldMutationOutcome(status, 0);
    }

    private OpStatus TryResolve(ulong connectionId, ulong traderNetworkId, out PlayerState? state, out TraderIdentity trader, out GameEconomy? economy)
    {
        trader = default;
        economy = _tables.Economy;
        if (!_players.TryGetByConnection(connectionId, out state) || state.IsDead || !_simulation.Entities.HasTransform(state.Entity))
        {
            return OpStatus.Forbidden;
        }

        if (economy?.Traders is null)
        {
            return OpStatus.Forbidden;
        }

        if (!_actors.TryGetValue(traderNetworkId, out NpcActorProfile meta) || meta.TraderProfileId is null ||
            !_simulation.TryGetEntityByNetworkId(traderNetworkId, out Entity npc) || !_simulation.Entities.HasTransform(npc))
        {
            return OpStatus.NotFound;
        }

        // The wandering trader is gone from the second the visit ends, even before the NPC is removed (ADR-089 D7).
        if (meta.DepartsAtUnixSeconds != 0L && _time.GetUtcNow().ToUnixTimeSeconds() >= meta.DepartsAtUnixSeconds)
        {
            return OpStatus.NotFound;
        }

        Vector2 playerPos = _simulation.Entities.GetTransform(state.Entity).Position;
        Vector2 npcPos = _simulation.Entities.GetTransform(npc).Position;
        if (Vector2.DistanceSquared(playerPos, npcPos) > EconomyService.VendorRangeSq)
        {
            return OpStatus.OutOfRange;
        }

        trader = new TraderIdentity(meta.TraderKey, meta.TraderProfileId, meta.TraderStyle);
        return OpStatus.Ok;
    }

    private void StageChanges(PlayerState state, ReadOnlySpan<ItemSlot> before)
    {
        _modified.Clear();
        InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _modified);
        for (int i = 0; i < _modified.Count; i++)
        {
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, _modified[i].SlotIndex, _modified[i].Slot));
        }

        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(state.Session.ConnectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
        _markDirty(state);
    }

    private OpStatus QueueStock(PlayerState state, ulong traderNetworkId, in TraderIdentity trader, GameEconomy economy)
    {
        Span<TraderOffer> offers = stackalloc TraderOffer[TraderCatalog.MaxSlots];
        int count = _book.GetOffers(
            economy.Traders!,
            economy.Prices,
            trader,
            _time.GetUtcNow().ToUnixTimeSeconds(),
            this.PriceStage(state, economy),
            offers,
            out long epoch,
            out int secondsToRestock);

        // The wandering trader counts down to departure, not to the next window.
        if (_actors.TryGetValue(traderNetworkId, out NpcActorProfile meta) && meta.DepartsAtUnixSeconds != 0L)
        {
            secondsToRestock = (int)Math.Max(1L, meta.DepartsAtUnixSeconds - _time.GetUtcNow().ToUnixTimeSeconds());
        }

        if (count < 0 || !economy.Traders!.TryGet(trader.ProfileId, out TraderProfile profile))
        {
            return OpStatus.NotFound;
        }

        OutboundBatch pending = _outbound.Pending;
        int offerOffset = pending.TraderItemIds.Count;
        for (int i = 0; i < count; i++)
        {
            pending.TraderItemIds.Add((ushort)offers[i].ItemId);
            pending.TraderUnitPrices.Add((int)Math.Min(int.MaxValue, offers[i].UnitPrice));
            pending.TraderStocked.Add((ushort)Math.Min(ushort.MaxValue, offers[i].Stocked));
            pending.TraderRemaining.Add((ushort)Math.Min(ushort.MaxValue, offers[i].Remaining));
        }

        // What the trader pays for each distinct item in the player's bag that its specialty accepts.
        int sellOffset = pending.TraderSellItemIds.Count;
        ReadOnlySpan<ItemSlot> slots = state.Inventory.Slots;
        for (int i = 0; i < Math.Min(PlayerInventoryLayout.BagLimit, slots.Length); i++)
        {
            ItemSlot slot = slots[i];
            long price = slot.IsEmpty ? 0 : economy.Prices.GetSellPrice(slot.ItemId, profile);
            if (price > 0)
            {
                ushort itemId = (ushort)slot.ItemId;
                int sellCountSoFar = pending.TraderSellItemIds.Count - sellOffset;
                if (!pending.TraderSellItemIds.SpanSlice(sellOffset, sellCountSoFar).Contains(itemId))
                {
                    pending.TraderSellItemIds.Add(itemId);
                    pending.TraderSellPrices.Add((int)Math.Min(int.MaxValue, price));
                }
            }
        }

        int sellCount = pending.TraderSellItemIds.Count - sellOffset;

        // A blacksmith repairs (ADR-028). The window prices a repair from the synced repair.json.
        bool canRepair = trader.ProfileId == BlacksmithProfile;

        pending.TraderStocks.Add(new OutboundTraderStock(
            state.Session.ConnectionId,
            traderNetworkId,
            KindOf(trader.ProfileId),
            epoch,
            secondsToRestock,
            offerOffset,
            count,
            sellOffset,
            sellCount,
            canRepair,
            (byte)profile.Currency));
        return OpStatus.Ok;
    }

    /// <summary>The lines of a queued basket or cart (allocated on the I/O thread, read on the tick).</summary>
    private sealed record BatchPayload(ushort[]? SellSlots, byte[]? BuySlots, ushort[] ItemIds, ushort[] Quantities, long Epoch, long ExpectedGold);

    private sealed class NullTraderStockStore : ITraderStockStore
    {
        public static readonly NullTraderStockStore Instance = new();

        public Task<IReadOnlyList<TraderStockRecord>> LoadAllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<TraderStockRecord>>([]);

        public Task SaveBatchAsync(IReadOnlyList<TraderStockRecord> sales, CancellationToken ct = default) =>
            Task.CompletedTask;
    }
}
