// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Bounties;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Social;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Bounties;

/// <summary>
/// Tick-safe, zero-allocation coordinator for daily bounty contracts (ADR-077).
/// Hydrates character day state outside the world lock, executes accept/abandon/claim/kill transitions
/// atomically under the world gate, and flushes dirty records asynchronously.
/// </summary>
internal sealed class WorldBountyCoordinator : IWorldBountyService
{
    private const float BountyBoardReachTiles = 4.5f;

    private sealed class CharacterBountyState
    {
        public int HydratedDay;
        public readonly BountyProgressRecord?[] Slots = new BountyProgressRecord?[BountyService.DailySlotCount];
        public bool IsHydrating;
        public List<(int DayNumber, ushort ArchetypeId)>? PendingKills;
    }

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly WorldEnvironmentState _environment;
    private readonly Func<ulong> _currentTick;
    private readonly ushort _tickRate;
    private readonly float _tileSize;
    private readonly Func<ItemRules> _itemRules;
    private readonly PlayerTradeService _playerTrade;
    private readonly OutboundTickBuffer _outbound;
    private readonly Action<PlayerState, bool> _markCharacterDirtyLocked;
    private readonly Action<PlayerState, uint> _grantExperienceLocked;
    private readonly Action<Vector2, ItemSlot> _spawnGroundLootLocked;
    private readonly ILogger _logger;

    private readonly Dictionary<Guid, CharacterBountyState> _states = new();
    private readonly Dictionary<(Guid CharacterId, int DayNumber, byte SlotIndex), BountyProgressRecord> _dirty = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _hydrateLocks = new();
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _modifiedSlotsScratch = new(PlayerInventoryLayout.TotalCapacity);
    private readonly BountyProgressRecord[] _updatedScratch = new BountyProgressRecord[BountyService.DailySlotCount];

    private BountyService? _bounties;

    /// <summary>Initializes a new instance of the <see cref="WorldBountyCoordinator"/> class.</summary>
    public WorldBountyCoordinator(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        WorldEnvironmentState environment,
        Func<ulong> currentTick,
        ushort tickRate,
        float tileSize,
        Func<ItemRules> itemRules,
        PlayerTradeService playerTrade,
        OutboundTickBuffer outbound,
        Action<PlayerState, bool> markCharacterDirtyLocked,
        Action<PlayerState, uint> grantExperienceLocked,
        Action<Vector2, ItemSlot> spawnGroundLootLocked,
        ILogger logger,
        BountyService? bounties = null)
    {
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _currentTick = currentTick ?? throw new ArgumentNullException(nameof(currentTick));
        _tickRate = tickRate;
        _tileSize = tileSize;
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _playerTrade = playerTrade ?? throw new ArgumentNullException(nameof(playerTrade));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _markCharacterDirtyLocked = markCharacterDirtyLocked ?? throw new ArgumentNullException(nameof(markCharacterDirtyLocked));
        _grantExperienceLocked = grantExperienceLocked ?? throw new ArgumentNullException(nameof(grantExperienceLocked));
        _spawnGroundLootLocked = spawnGroundLootLocked ?? throw new ArgumentNullException(nameof(spawnGroundLootLocked));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _bounties = bounties;
    }

    /// <summary>Sets or replaces the shared <see cref="BountyService"/> instance.</summary>
    public void SetBountyService(BountyService bounties) =>
        _bounties = bounties ?? throw new ArgumentNullException(nameof(bounties));

    /// <inheritdoc/>
    public async ValueTask<WorldBountyOutcome> SubmitBountyActionAsync(
        ulong connectionId,
        BountyActionKind action,
        byte slotIndex,
        int tileX,
        int tileY,
        CancellationToken ct = default)
    {
        BountyService? service;
        Guid characterId;
        int dayNumber;
        lock (_gate)
        {
            service = _bounties;
            if (service is null || !_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return new WorldBountyOutcome(OpStatus.NotFound, 0, []);
            }

            characterId = state.SourceCharacter.Id;
            dayNumber = Math.Max(1, _environment.ComputeDayNumber(_currentTick(), _tickRate));
        }

        await this.EnsureHydratedAsync(characterId, dayNumber, service, ct).ConfigureAwait(false);

        OpStatus status;
        BountyContractEntry[] entries;
        bool shouldFlush = false;

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return new WorldBountyOutcome(OpStatus.NotFound, dayNumber, []);
            }

            CharacterBountyState charState = this.GetOrCreateStateLocked(characterId);
            if (action is BountyActionKind.Accept or BountyActionKind.Claim &&
                !this.IsNearBountyBoardLocked(state, tileX, tileY))
            {
                entries = this.ProjectEntriesLocked(service, dayNumber, state, charState.Slots);
                return new WorldBountyOutcome(OpStatus.OutOfRange, dayNumber, entries);
            }

            switch (action)
            {
                case BountyActionKind.Query:
                    status = OpStatus.Ok;
                    break;

                case BountyActionKind.Accept:
                    status = BountyService.TryAcceptInMemory(characterId, dayNumber, slotIndex, charState.Slots, out BountyProgressRecord? accepted);
                    if (status == OpStatus.Ok && accepted is not null)
                    {
                        this.StageDirtyLocked(accepted);
                        this.QueueSimpleNoticeLocked(connectionId, SystemNoticeKind.BountyAccepted, []);
                        shouldFlush = true;
                    }
                    break;

                case BountyActionKind.Abandon:
                    status = BountyService.TryAbandonInMemory(characterId, dayNumber, slotIndex, charState.Slots, out BountyProgressRecord? abandoned);
                    if (status == OpStatus.Ok && abandoned is not null)
                    {
                        this.StageDirtyLocked(abandoned);
                        shouldFlush = true;
                    }
                    break;

                case BountyActionKind.Claim:
                    if (slotIndex < BountyService.DailySlotCount)
                    {
                        IReadOnlyList<BountyContractTemplate> templates = service.GetDailyContracts(dayNumber);
                        if (templates[slotIndex].ObjectiveKind == BountyObjectiveKind.DeliverMaterial &&
                            _playerTrade.IsBagFrozen(connectionId))
                        {
                            entries = this.ProjectEntriesLocked(service, dayNumber, state, charState.Slots);
                            return new WorldBountyOutcome(OpStatus.Conflict, dayNumber, entries);
                        }
                    }

                    status = service.TryClaimInMemory(
                        characterId,
                        dayNumber,
                        slotIndex,
                        charState.Slots,
                        tryConsumeItems: (itemId, qty) => this.TryConsumeBountyMaterialLocked(state, itemId, qty),
                        out BountyProgressRecord? claimedRecord,
                        out BountyContractTemplate? claimedTemplate);

                    if (status == OpStatus.Ok && claimedRecord is not null && claimedTemplate is not null)
                    {
                        this.StageDirtyLocked(claimedRecord);
                        this.GrantBountyRewardsLocked(
                            state,
                            claimedTemplate.RewardGold,
                            claimedTemplate.RewardXp,
                            claimedTemplate.RewardItemId,
                            claimedTemplate.RewardItemCount);
                        shouldFlush = true;
                    }
                    break;

                case BountyActionKind.None:
                default:
                    status = OpStatus.Invalid;
                    break;
            }

            entries = this.ProjectEntriesLocked(service, dayNumber, state, charState.Slots);
        }

        if (shouldFlush)
        {
            try
            {
                await this.FlushDirtyAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException && ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Immediate bounty persistence flush failed for character {CharacterId}; dirty records remain queued for tick flush.", characterId);
            }
        }

        return new WorldBountyOutcome(status, dayNumber, entries);
    }

    /// <summary>
    /// Advances accepted kill contracts synchronously inside the world tick lock with zero heap allocations
    /// once the character's active day is hydrated.
    /// </summary>
    public void OnMonsterKilledLocked(PlayerState attacker, ushort archetypeId, int dayNumber)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        BountyService? service = _bounties;
        if (service is null)
        {
            return;
        }

        Guid characterId = attacker.SourceCharacter.Id;
        CharacterBountyState charState = this.GetOrCreateStateLocked(characterId);
        if (charState.HydratedDay == dayNumber && !charState.IsHydrating)
        {
            Span<byte> completed = stackalloc byte[BountyService.DailySlotCount];
            int updatedCount = service.AdvanceMonsterKillInMemory(
                characterId,
                dayNumber,
                archetypeId,
                charState.Slots,
                _updatedScratch,
                completed,
                out int completedCount);

            for (int i = 0; i < updatedCount; i++)
            {
                this.StageDirtyLocked(_updatedScratch[i]);
            }

            if (completedCount > 0)
            {
                this.QueueSimpleNoticeLocked(attacker.Session.ConnectionId, SystemNoticeKind.BountyReadyToClaim, []);
            }

            return;
        }

        (charState.PendingKills ??= []).Add((dayNumber, archetypeId));
        if (!charState.IsHydrating)
        {
            charState.IsHydrating = true;
            ulong connectionId = attacker.Session.ConnectionId;
            _ = this.HydrateOnKillBackgroundAsync(characterId, connectionId, dayNumber, service);
        }
    }

    /// <summary>Flushes all dirty bounty progress records to <see cref="IBountyStore"/> outside the world lock.</summary>
    public async Task FlushDirtyAsync(CancellationToken ct = default)
    {
        BountyService? service;
        List<BountyProgressRecord> batch;
        lock (_gate)
        {
            service = _bounties;
            if (service is null || _dirty.Count == 0)
            {
                return;
            }

            batch = new List<BountyProgressRecord>(_dirty.Count);
            foreach (KeyValuePair<(Guid CharacterId, int DayNumber, byte SlotIndex), BountyProgressRecord> kvp in _dirty)
            {
                batch.Add(kvp.Value);
            }

            _dirty.Clear();
        }

        int flushed = 0;
        try
        {
            for (int i = 0; i < batch.Count; i++)
            {
                await service.Store.UpsertAsync(batch[i], ct).ConfigureAwait(false);
                flushed++;
            }
        }
        catch
        {
            lock (_gate)
            {
                for (int i = flushed; i < batch.Count; i++)
                {
                    this.StageDirtyLocked(batch[i]);
                }
            }

            throw;
        }
    }

    private async Task HydrateOnKillBackgroundAsync(Guid characterId, ulong connectionId, int dayNumber, BountyService service)
    {
        try
        {
            await this.EnsureHydratedAsync(characterId, dayNumber, service, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            lock (_gate)
            {
                if (_states.TryGetValue(characterId, out CharacterBountyState? charState))
                {
                    charState.IsHydrating = false;
                }
            }

            _logger.LogWarning(ex, "Background bounty hydration failed for character {CharacterId} (connection {ConnectionId}).", characterId, connectionId);
        }
    }

    private async Task EnsureHydratedAsync(Guid characterId, int dayNumber, BountyService service, CancellationToken ct)
    {
        lock (_gate)
        {
            if (_states.TryGetValue(characterId, out CharacterBountyState? fast) &&
                fast.HydratedDay == dayNumber &&
                !fast.IsHydrating)
            {
                return;
            }
        }

        SemaphoreSlim sem = _hydrateLocks.GetOrAdd(characterId, static _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            lock (_gate)
            {
                if (_states.TryGetValue(characterId, out CharacterBountyState? checkedState) &&
                    checkedState.HydratedDay == dayNumber &&
                    !checkedState.IsHydrating)
                {
                    return;
                }

                CharacterBountyState state = this.GetOrCreateStateLocked(characterId);
                state.IsHydrating = true;
            }

            IReadOnlyList<BountyProgressRecord> loaded = await service.Store
                .LoadByCharacterDayAsync(characterId, dayNumber, ct)
                .ConfigureAwait(false);

            lock (_gate)
            {
                CharacterBountyState charState = this.GetOrCreateStateLocked(characterId);
                if (charState.HydratedDay != dayNumber)
                {
                    Array.Clear(charState.Slots);
                    charState.HydratedDay = dayNumber;
                }

                for (int i = 0; i < loaded.Count; i++)
                {
                    BountyProgressRecord rec = loaded[i];
                    if (rec.SlotIndex < BountyService.DailySlotCount)
                    {
                        if (_dirty.TryGetValue((characterId, dayNumber, rec.SlotIndex), out BountyProgressRecord? dirtyRec))
                        {
                            charState.Slots[rec.SlotIndex] = dirtyRec;
                        }
                        else
                        {
                            charState.Slots[rec.SlotIndex] = rec;
                        }
                    }
                }

                charState.IsHydrating = false;

                if (charState.PendingKills is { Count: > 0 } pending)
                {
                    bool anyCompleted = false;
                    Span<byte> completed = stackalloc byte[BountyService.DailySlotCount];

                    for (int i = 0; i < pending.Count; i++)
                    {
                        (int killDay, ushort archetypeId) = pending[i];
                        if (killDay != dayNumber)
                        {
                            continue;
                        }

                        int updatedCount = service.AdvanceMonsterKillInMemory(
                            characterId,
                            dayNumber,
                            archetypeId,
                            charState.Slots,
                            _updatedScratch,
                            completed,
                            out int completedCount);

                        for (int u = 0; u < updatedCount; u++)
                        {
                            this.StageDirtyLocked(_updatedScratch[u]);
                        }

                        if (completedCount > 0)
                        {
                            anyCompleted = true;
                        }
                    }

                    pending.Clear();
                    if (anyCompleted)
                    {
                        ulong netId = _players.GetNetworkIdOfCharacter(characterId);
                        if (netId != 0UL && _players.TryGetByNetworkId(netId, out PlayerState? onlinePlayer))
                        {
                            this.QueueSimpleNoticeLocked(onlinePlayer.Session.ConnectionId, SystemNoticeKind.BountyReadyToClaim, []);
                        }
                    }
                }
            }
        }
        finally
        {
            _ = sem.Release();
        }
    }

    private CharacterBountyState GetOrCreateStateLocked(Guid characterId)
    {
        if (!_states.TryGetValue(characterId, out CharacterBountyState? state))
        {
            state = new CharacterBountyState();
            _states[characterId] = state;
        }

        return state;
    }

    private void StageDirtyLocked(BountyProgressRecord record) =>
        _dirty[(record.CharacterId, record.DayNumber, record.SlotIndex)] = record;

    private BountyContractEntry[] ProjectEntriesLocked(
        BountyService service,
        int dayNumber,
        PlayerState state,
        BountyProgressRecord?[] slots)
    {
        InventoryContainer inv = state.Inventory;
        return service.ProjectEntries(dayNumber, slots, itemId => CountBagItemsLocked(inv, itemId));
    }

    private static int CountBagItemsLocked(InventoryContainer inv, ushort itemId)
    {
        int total = 0;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit && i < inv.Capacity; i++)
        {
            ItemSlot slot = inv.GetSlot(i);
            if (!slot.IsEmpty && slot.ItemId == itemId)
            {
                total += slot.Quantity;
            }
        }

        return total;
    }

    private bool IsNearBountyBoardLocked(PlayerState state, int tileX, int tileY)
    {
        if (!_simulation.Entities.HasTransform(state.Entity))
        {
            return false;
        }

        Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
        float cx = (tileX + 0.5f) * _tileSize;
        float cy = (tileY + 0.5f) * _tileSize;
        float maxDist = BountyBoardReachTiles * _tileSize;
        float dx = pos.X - cx;
        float dy = pos.Y - cy;
        if ((dx * dx) + (dy * dy) > maxDist * maxDist)
        {
            return false;
        }

        for (int oy = -1; oy <= 1; oy++)
        {
            for (int ox = -1; ox <= 1; ox++)
            {
                if (_chunkWorld.Buildings.TryGetStructure(tileX + ox, tileY + oy, out StructureTile st) &&
                    st.IsOccupied &&
                    !st.IsDestroyed &&
                    st.Type == StructureKind.BountyBoard)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool TryConsumeBountyMaterialLocked(PlayerState state, ushort itemId, ushort requiredQty)
    {
        if (requiredQty == 0 || _playerTrade.IsBagFrozen(state.Session.ConnectionId))
        {
            return false;
        }

        InventoryContainer inv = state.Inventory;
        if (CountBagItemsLocked(inv, itemId) < requiredQty)
        {
            return false;
        }

        Span<ItemSlot> before = stackalloc ItemSlot[inv.Slots.Length];
        inv.Slots.CopyTo(before);

        int remaining = requiredQty;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit && i < inv.Capacity && remaining > 0; i++)
        {
            ItemSlot slot = inv.GetSlot(i);
            if (slot.IsEmpty || slot.ItemId != itemId)
            {
                continue;
            }

            int take = Math.Min(remaining, slot.Quantity);
            int left = slot.Quantity - take;
            inv.SetSlot(i, left > 0 ? slot with { Quantity = (ushort)left } : ItemSlot.Empty);
            remaining -= take;
        }

        this.StageSlotDiffsLocked(state, before);
        _markCharacterDirtyLocked(state, true);
        return true;
    }

    private void GrantBountyRewardsLocked(
        PlayerState state,
        int gold,
        int xp,
        ushort rewardItemId,
        ushort rewardItemCount)
    {
        ulong connectionId = state.Session.ConnectionId;
        ulong tick = _currentTick();

        if (gold > 0)
        {
            _ = state.Wallet.TryCredit(CurrencyKind.Gold, gold, CurrencyReason.QuestReward, tick);
            _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(
                connectionId,
                state.Wallet.Gold,
                state.Wallet.Diamonds,
                state.Wallet.Sequence));
        }

        if (xp > 0)
        {
            _grantExperienceLocked(state, (uint)xp);
        }

        ItemRules rules = _itemRules();
        if (rewardItemId != 0 && rewardItemCount > 0 && rules.Items.TryGet(rewardItemId, out ItemArchetype? itemDef))
        {
            InventoryContainer inv = state.Inventory;
            Span<ItemSlot> before = stackalloc ItemSlot[inv.Slots.Length];
            inv.Slots.CopyTo(before);

            ItemSlot reward = new(rewardItemId, rewardItemCount, 0, itemDef.MaxDurability);
            int leftover = inv.TryAdd(in reward, rules.Items);
            this.StageSlotDiffsLocked(state, before);
            if (leftover > 0 && _simulation.Entities.HasTransform(state.Entity))
            {
                Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
                ItemSlot drop = reward with { Quantity = (ushort)leftover };
                _spawnGroundLootLocked(pos, drop);
            }
        }

        this.QueueSimpleNoticeLocked(
            connectionId,
            SystemNoticeKind.BountyClaimed,
            [gold.ToString(CultureInfo.InvariantCulture), xp.ToString(CultureInfo.InvariantCulture)]);
        _markCharacterDirtyLocked(state, true);
    }

    private void StageSlotDiffsLocked(PlayerState state, ReadOnlySpan<ItemSlot> before)
    {
        _modifiedSlotsScratch.Clear();
        InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _modifiedSlotsScratch);
        for (int i = 0; i < _modifiedSlotsScratch.Count; i++)
        {
            (ushort slotIndex, ItemSlot slot) = _modifiedSlotsScratch[i];
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(
                state.Session.ConnectionId,
                slotIndex,
                slot));
        }
    }

    private void QueueSimpleNoticeLocked(ulong connectionId, SystemNoticeKind kind, string[] args)
    {
        int offset = _outbound.Pending.Recipients.Count;
        _outbound.Pending.Recipients.Add(connectionId);
        _outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, 1, kind, args, _currentTick()));
    }
}
