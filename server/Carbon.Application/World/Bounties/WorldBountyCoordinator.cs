// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Persistence;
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

    private struct SlotState
    {
        public BountySlotState State;
        public ushort Progress;
    }

    private sealed class CharacterBountyState
    {
        public int HydratedDay;
        public readonly SlotState[] Slots = new SlotState[BountyService.DailySlotCount];
        public readonly BountyContractTemplate[] Templates = new BountyContractTemplate[BountyService.DailySlotCount];
        public byte DailyTurnsUsed;
        public byte AcceptedSlotMask;
        public byte DirtySlotMask;
        public bool MetaDirty;
        public bool IsHydrating;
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
    private readonly Func<ulong, bool> _isBagLocked;
    private readonly OutboundTickBuffer _outbound;
    private readonly Action<PlayerState, bool> _markCharacterDirtyLocked;
    private readonly Action<PlayerState, ulong> _grantExperienceLocked;
    private readonly Action<Vector2, ItemSlot, PlayerState> _spawnGroundLootLocked;
    private readonly ILogger _logger;

    private readonly Dictionary<Guid, CharacterBountyState> _states = new();
    private readonly Dictionary<(Guid CharacterId, int DayNumber, byte SlotIndex), BountyProgressRecord> _dirty = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _hydrateLocks = new();
    private readonly ConcurrentDictionary<Guid, Task> _pendingHydrations = new();
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _modifiedSlotsScratch = new(PlayerInventoryLayout.TotalCapacity);
    private readonly List<BountyProgressRecord> _flushBatch = new();
    private readonly FlushTurns _flushes = new();

    private BountyService? _bounties;
    private bool _hasDirtySlots;

    /// <summary>Gets or sets who hears a claimed bounty (ADR-108).</summary>
    public Action<PlayerState>? Claimed { get; set; }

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
        Func<ulong, bool> isBagLocked,
        OutboundTickBuffer outbound,
        Action<PlayerState, bool> markCharacterDirtyLocked,
        Action<PlayerState, ulong> grantExperienceLocked,
        Action<Vector2, ItemSlot, PlayerState> spawnGroundLootLocked,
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
        _isBagLocked = isBagLocked ?? throw new ArgumentNullException(nameof(isBagLocked));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _markCharacterDirtyLocked = markCharacterDirtyLocked ?? throw new ArgumentNullException(nameof(markCharacterDirtyLocked));
        _grantExperienceLocked = grantExperienceLocked ?? throw new ArgumentNullException(nameof(grantExperienceLocked));
        _spawnGroundLootLocked = spawnGroundLootLocked ?? throw new ArgumentNullException(nameof(spawnGroundLootLocked));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _bounties = bounties;
    }

    /// <summary>Sets or replaces the shared <see cref="BountyService"/> instance.</summary>
    internal void SetBountyService(BountyService bounties) =>
        _bounties = bounties ?? throw new ArgumentNullException(nameof(bounties));

    /// <summary>
    /// Pre-hydrates an entering player's daily bounty state asynchronously so subsequent monster kills on the tick
    /// thread execute with zero heap allocations.
    /// </summary>
    public void OnPlayerEntered(Guid characterId, int dayNumber)
    {
        BountyService? service = _bounties;
        if (service is null)
        {
            return;
        }

        if (_states.TryGetValue(characterId, out CharacterBountyState? existing) &&
            (existing.IsHydrating || existing.HydratedDay == dayNumber))
        {
            return;
        }

        CharacterBountyState state = this.GetOrCreateStateLocked(characterId);
        state.IsHydrating = true;
        Task hydrateTask = this.HydrateOnKillBackgroundAsync(characterId, 0UL, dayNumber, service);
        _pendingHydrations[characterId] = hydrateTask;
    }

    /// <summary>Awaits completion of any in-flight background bounty hydration tasks.</summary>
    internal async Task WaitForPendingHydrationsAsync()
    {
        foreach (KeyValuePair<Guid, Task> kvp in _pendingHydrations)
        {
            await kvp.Value.ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Evicts cached bounty state and hydration semaphore for a departing player when no unflushed dirty slots remain
    /// (prevents disconnect memory leaks and stale cross-world cache).
    /// </summary>
    public void OnPlayerRemovedLocked(Guid characterId)
    {
        if (!_states.TryGetValue(characterId, out CharacterBountyState? charState))
        {
            return;
        }

        if (charState.IsHydrating || charState.DirtySlotMask != 0 || charState.MetaDirty)
        {
            return;
        }

        _ = _states.Remove(characterId);
        if (_hydrateLocks.TryRemove(characterId, out SemaphoreSlim? sem))
        {
            sem.Dispose();
        }
    }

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
                entries = this.ProjectEntriesLocked(service, dayNumber, state, charState);
                return new WorldBountyOutcome(OpStatus.OutOfRange, dayNumber, entries);
            }

            switch (action)
            {
                case BountyActionKind.Query:
                    status = OpStatus.Ok;
                    break;

                case BountyActionKind.Accept:
                    if (slotIndex >= BountyService.DailySlotCount)
                    {
                        status = OpStatus.Invalid;
                    }
                    else if (HasActiveSlot(charState) ||
                             charState.DailyTurnsUsed >= BountyService.MaxDailyTurns ||
                             charState.Slots[slotIndex].State != BountySlotState.Available)
                    {
                        status = OpStatus.Conflict;
                    }
                    else
                    {
                        charState.DailyTurnsUsed++;
                        charState.MetaDirty = true;
                        service.FillCharacterContracts(characterId, dayNumber, charState.DailyTurnsUsed, charState.Templates);
                        charState.Slots[slotIndex] = new SlotState { State = BountySlotState.Accepted, Progress = 0 };
                        charState.AcceptedSlotMask |= (byte)(1 << slotIndex);
                        charState.DirtySlotMask |= (byte)(1 << slotIndex);
                        _hasDirtySlots = true;
                        status = OpStatus.Ok;
                        this.QueueSimpleNoticeLocked(connectionId, SystemNoticeKind.BountyAccepted, []);
                        shouldFlush = true;
                    }
                    break;

                case BountyActionKind.Abandon:
                    if (slotIndex >= BountyService.DailySlotCount)
                    {
                        status = OpStatus.Invalid;
                    }
                    else if (charState.Slots[slotIndex].State is not (BountySlotState.Accepted or BountySlotState.Completed))
                    {
                        status = OpStatus.Conflict;
                    }
                    else
                    {
                        charState.Slots[slotIndex] = new SlotState { State = BountySlotState.Available, Progress = 0 };
                        charState.AcceptedSlotMask &= (byte)~(1 << slotIndex);
                        charState.DirtySlotMask |= (byte)(1 << slotIndex);
                        _hasDirtySlots = true;
                        status = OpStatus.Ok;
                        shouldFlush = true;
                    }
                    break;

                case BountyActionKind.Claim:
                    if (slotIndex >= BountyService.DailySlotCount)
                    {
                        status = OpStatus.Invalid;
                        break;
                    }

                    ReadOnlySpan<BountyContractTemplate> templates = charState.Templates;
                    BountyContractTemplate template = templates[slotIndex];
                    BountySlotState currentState = charState.Slots[slotIndex].State;

                    // The claim is saved apart from the character, items or not (see AuthoritativeWorld.IsBagLocked).
                    if (currentState == BountySlotState.Claimed || _isBagLocked(connectionId))
                    {
                        status = OpStatus.Conflict;
                        break;
                    }

                    if (template.ObjectiveKind == BountyObjectiveKind.DeliverMaterial)
                    {
                        if (currentState is not (BountySlotState.Accepted or BountySlotState.Completed))
                        {
                            status = OpStatus.Conflict;
                            break;
                        }

                        if (!this.TryConsumeBountyMaterialLocked(state, template.TargetId, template.RequiredCount))
                        {
                            status = OpStatus.Conflict;
                            break;
                        }
                    }
                    else if (currentState != BountySlotState.Completed)
                    {
                        status = OpStatus.Conflict;
                        break;
                    }

                    charState.Slots[slotIndex] = new SlotState { State = BountySlotState.Available, Progress = 0 };
                    charState.AcceptedSlotMask &= (byte)~(1 << slotIndex);
                    charState.DirtySlotMask |= (byte)(1 << slotIndex);
                    _hasDirtySlots = true;
                    status = OpStatus.Ok;
                    this.GrantBountyRewardsLocked(
                        state,
                        template.RewardGold,
                        template.RewardPotential,
                        template.RewardItemId,
                        template.RewardItemCount,
                        template.RewardDiamonds);
                    shouldFlush = true;
                    break;

                case BountyActionKind.None:
                default:
                    status = OpStatus.Invalid;
                    break;
            }

            entries = this.ProjectEntriesLocked(service, dayNumber, state, charState);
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

        byte turnsUsed;
        lock (_gate)
        {
            turnsUsed = _states.TryGetValue(characterId, out CharacterBountyState? cs) ? cs.DailyTurnsUsed : (byte)0;
        }

        return new WorldBountyOutcome(status, dayNumber, entries, turnsUsed, BountyService.MaxDailyTurns);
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
        if (!_states.TryGetValue(characterId, out CharacterBountyState? charState) || charState.IsHydrating)
        {
            return;
        }

        if (charState.HydratedDay != dayNumber)
        {
            if (charState.HydratedDay > 0 && dayNumber > charState.HydratedDay && charState.DirtySlotMask == 0 && !charState.MetaDirty)
            {
                Array.Clear(charState.Slots);
                charState.DailyTurnsUsed = 0;
                charState.AcceptedSlotMask = 0;
                charState.HydratedDay = dayNumber;
                service.FillCharacterContracts(characterId, dayNumber, 1, charState.Templates);
            }

            return;
        }

        if (charState.AcceptedSlotMask == 0)
        {
            return;
        }

        ReadOnlySpan<BountyContractTemplate> templates = charState.Templates;
        int limit = Math.Min(BountyService.DailySlotCount, templates.Length);
        int completedCount = 0;

        for (int i = 0; i < limit; i++)
        {
            byte bit = (byte)(1 << i);
            if ((charState.AcceptedSlotMask & bit) == 0)
            {
                continue;
            }

            BountyContractTemplate template = templates[i];
            if (template.ObjectiveKind == BountyObjectiveKind.DeliverMaterial || template.TargetId != archetypeId)
            {
                continue;
            }

            ushort nextProgress = (ushort)Math.Min(template.RequiredCount, charState.Slots[i].Progress + 1);
            charState.Slots[i].Progress = nextProgress;
            if (nextProgress >= template.RequiredCount)
            {
                charState.Slots[i].State = BountySlotState.Completed;
                charState.AcceptedSlotMask &= (byte)~bit;
                completedCount++;
            }

            charState.DirtySlotMask |= bit;
            _hasDirtySlots = true;
        }

        if (completedCount > 0)
        {
            this.QueueSimpleNoticeLocked(attacker.Session.ConnectionId, SystemNoticeKind.BountyReadyToClaim, []);
        }
    }

    /// <summary>Flushes all dirty bounty progress records to <see cref="IBountyStore"/> outside the world lock.</summary>
    public Task FlushDirtyAsync(CancellationToken ct = default) => _flushes.RunAsync(this.FlushAllAsync, ct);

    // A claim's flush, a transfer's and the periodic one share a buffer, and an older row written after a claimed one
    // would pay the bounty again: one at a time.
    private async Task FlushAllAsync(CancellationToken ct)
    {
        BountyService? service;
        lock (_gate)
        {
            service = _bounties;
            if (service is null || !_hasDirtySlots)
            {
                return;
            }

            this.DrainDirtyLocked();
            if (_flushBatch.Count == 0)
            {
                return;
            }
        }

        int flushed = 0;
        try
        {
            for (int i = 0; i < _flushBatch.Count; i++)
            {
                await service.Store.UpsertAsync(_flushBatch[i], ct).ConfigureAwait(false);
                flushed++;
            }
        }
        catch
        {
            lock (_gate)
            {
                for (int i = flushed; i < _flushBatch.Count; i++)
                {
                    this.StageDirtyLocked(_flushBatch[i]);
                }

                _flushBatch.Clear();
            }

            throw;
        }

        lock (_gate)
        {
            _flushBatch.Clear();
        }
    }

    /// <summary>Flushes dirty bounty progress for a single transferred character outside the world lock (ADR-050, ADR-077).</summary>
    public Task FlushCharacterDirtyAsync(Guid characterId, CancellationToken ct = default) =>
        _flushes.RunAsync(token => this.FlushOneAsync(characterId, token), ct);

    private async Task FlushOneAsync(Guid characterId, CancellationToken ct)
    {
        BountyService? service;
        List<BountyProgressRecord>? batch = null;
        lock (_gate)
        {
            service = _bounties;
            if (service is null || !_hasDirtySlots)
            {
                return;
            }

            if (_states.TryGetValue(characterId, out CharacterBountyState? charState) && (charState.DirtySlotMask != 0 || charState.MetaDirty))
            {
                batch ??= new List<BountyProgressRecord>(BountyService.DailySlotCount + 1);
                for (byte i = 0; i < BountyService.DailySlotCount; i++)
                {
                    if ((charState.DirtySlotMask & (1 << i)) != 0)
                    {
                        batch.Add(new BountyProgressRecord(
                            characterId,
                            charState.HydratedDay,
                            i,
                            charState.Slots[i].State,
                            charState.Slots[i].Progress));
                    }
                }

                if (charState.MetaDirty)
                {
                    batch.Add(new BountyProgressRecord(
                        characterId,
                        charState.HydratedDay,
                        BountyService.DailyTurnsMetaSlot,
                        BountySlotState.Available,
                        charState.DailyTurnsUsed));
                    charState.MetaDirty = false;
                }

                charState.DirtySlotMask = 0;
                if (!charState.IsHydrating && _players.GetNetworkIdOfCharacter(characterId) == 0UL)
                {
                    _ = _states.Remove(characterId);
                    if (_hydrateLocks.TryRemove(characterId, out SemaphoreSlim? sem))
                    {
                        sem.Dispose();
                    }
                }
            }

            if (_dirty.Count > 0)
            {
                foreach (KeyValuePair<(Guid CharacterId, int DayNumber, byte SlotIndex), BountyProgressRecord> kvp in _dirty)
                {
                    if (kvp.Key.CharacterId == characterId)
                    {
                        (batch ??= new List<BountyProgressRecord>(BountyService.DailySlotCount)).Add(kvp.Value);
                    }
                }

                if (batch is not null)
                {
                    for (int i = 0; i < batch.Count; i++)
                    {
                        BountyProgressRecord rec = batch[i];
                        _ = _dirty.Remove((rec.CharacterId, rec.DayNumber, rec.SlotIndex));
                    }
                }
            }

            if (batch is null || batch.Count == 0)
            {
                return;
            }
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
        finally
        {
            _ = _pendingHydrations.TryRemove(characterId, out _);
        }
    }

    private async Task EnsureHydratedAsync(Guid characterId, int dayNumber, BountyService service, CancellationToken ct)
    {
        lock (_gate)
        {
            if (_states.TryGetValue(characterId, out CharacterBountyState? fast) && !fast.IsHydrating)
            {
                if (fast.HydratedDay == dayNumber)
                {
                    return;
                }

                if (fast.HydratedDay > 0 && dayNumber > fast.HydratedDay)
                {
                    if (fast.DirtySlotMask != 0 || fast.MetaDirty)
                    {
                        for (byte i = 0; i < BountyService.DailySlotCount; i++)
                        {
                            if ((fast.DirtySlotMask & (1 << i)) != 0)
                            {
                                this.StageDirtyLocked(new BountyProgressRecord(
                                    characterId,
                                    fast.HydratedDay,
                                    i,
                                    fast.Slots[i].State,
                                    fast.Slots[i].Progress));
                            }
                        }

                        if (fast.MetaDirty)
                        {
                            this.StageDirtyLocked(new BountyProgressRecord(
                                characterId,
                                fast.HydratedDay,
                                BountyService.DailyTurnsMetaSlot,
                                BountySlotState.Available,
                                fast.DailyTurnsUsed));
                            fast.MetaDirty = false;
                        }

                        fast.DirtySlotMask = 0;
                    }

                    Array.Clear(fast.Slots);
                    fast.DailyTurnsUsed = 0;
                    fast.AcceptedSlotMask = 0;
                    fast.HydratedDay = dayNumber;
                    service.FillCharacterContracts(characterId, dayNumber, 1, fast.Templates);
                    return;
                }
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
                    if ((charState.DirtySlotMask != 0 || charState.MetaDirty) && charState.HydratedDay > 0)
                    {
                        for (byte i = 0; i < BountyService.DailySlotCount; i++)
                        {
                            if ((charState.DirtySlotMask & (1 << i)) != 0)
                            {
                                this.StageDirtyLocked(new BountyProgressRecord(
                                    characterId,
                                    charState.HydratedDay,
                                    i,
                                    charState.Slots[i].State,
                                    charState.Slots[i].Progress));
                            }
                        }

                        if (charState.MetaDirty)
                        {
                            this.StageDirtyLocked(new BountyProgressRecord(
                                characterId,
                                charState.HydratedDay,
                                BountyService.DailyTurnsMetaSlot,
                                BountySlotState.Available,
                                charState.DailyTurnsUsed));
                            charState.MetaDirty = false;
                        }

                        charState.DirtySlotMask = 0;
                    }

                    Array.Clear(charState.Slots);
                    charState.DailyTurnsUsed = 0;
                    charState.AcceptedSlotMask = 0;
                    charState.HydratedDay = dayNumber;
                }

                byte legacyTurns = 0;
                bool hasMetaRow = false;
                for (int i = 0; i < loaded.Count; i++)
                {
                    BountyProgressRecord rec = loaded[i];
                    if (rec.SlotIndex == BountyService.DailyTurnsMetaSlot)
                    {
                        BountyProgressRecord resolvedMeta = _dirty.TryGetValue((characterId, dayNumber, BountyService.DailyTurnsMetaSlot), out BountyProgressRecord? dirtyMeta)
                            ? dirtyMeta
                            : rec;
                        charState.DailyTurnsUsed = (byte)Math.Min(byte.MaxValue, (int)resolvedMeta.Progress);
                        hasMetaRow = true;
                        continue;
                    }

                    if (rec.SlotIndex < BountyService.DailySlotCount)
                    {
                        BountyProgressRecord resolved = _dirty.TryGetValue((characterId, dayNumber, rec.SlotIndex), out BountyProgressRecord? dirtyRec)
                            ? dirtyRec
                            : rec;
                        BountySlotState slotState = resolved.State == BountySlotState.Claimed ? BountySlotState.Available : resolved.State;
                        if (resolved.State != BountySlotState.Available)
                        {
                            legacyTurns++;
                        }

                        charState.Slots[rec.SlotIndex] = new SlotState
                        {
                            State = slotState,
                            Progress = slotState == BountySlotState.Available ? (ushort)0 : resolved.Progress,
                        };
                        if (slotState == BountySlotState.Accepted)
                        {
                            charState.AcceptedSlotMask |= (byte)(1 << rec.SlotIndex);
                        }
                        else
                        {
                            charState.AcceptedSlotMask &= (byte)~(1 << rec.SlotIndex);
                        }
                    }
                }

                if (!hasMetaRow && legacyTurns > charState.DailyTurnsUsed)
                {
                    charState.DailyTurnsUsed = legacyTurns;
                }

                service.FillCharacterContracts(characterId, dayNumber, Math.Max(1, (int)charState.DailyTurnsUsed), charState.Templates);
                charState.IsHydrating = false;
            }
        }
        finally
        {
            try
            {
                _ = sem.Release();
            }
            catch (ObjectDisposedException)
            {
                // Semaphore was disposed after player departure.
            }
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

    private void DrainDirtyLocked()
    {
        _flushBatch.Clear();
        if (_dirty.Count > 0)
        {
            foreach (KeyValuePair<(Guid CharacterId, int DayNumber, byte SlotIndex), BountyProgressRecord> kvp in _dirty)
            {
                _flushBatch.Add(kvp.Value);
            }

            _dirty.Clear();
        }

        foreach (KeyValuePair<Guid, CharacterBountyState> kvp in _states)
        {
            CharacterBountyState charState = kvp.Value;
            if (charState.DirtySlotMask == 0 && !charState.MetaDirty)
            {
                continue;
            }

            for (byte i = 0; i < BountyService.DailySlotCount; i++)
            {
                if ((charState.DirtySlotMask & (1 << i)) != 0)
                {
                    _flushBatch.Add(new BountyProgressRecord(
                        kvp.Key,
                        charState.HydratedDay,
                        i,
                        charState.Slots[i].State,
                        charState.Slots[i].Progress));
                }
            }

            if (charState.MetaDirty)
            {
                _flushBatch.Add(new BountyProgressRecord(
                    kvp.Key,
                    charState.HydratedDay,
                    BountyService.DailyTurnsMetaSlot,
                    BountySlotState.Available,
                    charState.DailyTurnsUsed));
                charState.MetaDirty = false;
            }

            charState.DirtySlotMask = 0;
        }

        _hasDirtySlots = false;
    }

    private void StageDirtyLocked(BountyProgressRecord record)
    {
        _dirty[(record.CharacterId, record.DayNumber, record.SlotIndex)] = record;
        _hasDirtySlots = true;
    }

    private static bool HasActiveSlot(CharacterBountyState charState)
    {
        for (int i = 0; i < charState.Slots.Length; i++)
        {
            if (charState.Slots[i].State is BountySlotState.Accepted or BountySlotState.Completed)
            {
                return true;
            }
        }

        return false;
    }

    private BountyContractEntry[] ProjectEntriesLocked(
        BountyService service,
        int dayNumber,
        PlayerState state,
        CharacterBountyState charState)
    {
        if (charState.HydratedDay != dayNumber)
        {
            service.FillCharacterContracts(state.SourceCharacter.Id, dayNumber, 1, charState.Templates);
        }

        ReadOnlySpan<BountyContractTemplate> templates = charState.Templates;
        BountyContractEntry[] entries = new BountyContractEntry[templates.Length];
        InventoryContainer inv = state.Inventory;

        for (byte i = 0; i < templates.Length; i++)
        {
            BountyContractTemplate t = templates[i];
            SlotState s = i < charState.Slots.Length ? charState.Slots[i] : default;
            BountySlotState slotState = s.State;
            ushort progress = Math.Min(s.Progress, t.RequiredCount);

            if (t.ObjectiveKind == BountyObjectiveKind.DeliverMaterial)
            {
                int bagCount = Math.Max(0, CountBagItemsLocked(inv, t.TargetId));
                if (slotState == BountySlotState.Accepted)
                {
                    progress = (ushort)Math.Min(bagCount, t.RequiredCount);
                    if (bagCount >= t.RequiredCount)
                    {
                        slotState = BountySlotState.Completed;
                    }
                }
                else if (slotState == BountySlotState.Available)
                {
                    progress = (ushort)Math.Min(bagCount, t.RequiredCount);
                }
                else if (slotState is BountySlotState.Completed or BountySlotState.Claimed)
                {
                    progress = t.RequiredCount;
                }
            }

            BountyTierSpec spec = BountyTierCatalog.ForSlot(i);
            ushort wireTarget = slotState == BountySlotState.Available ? (ushort)0 : t.TargetId;
            ushort wireRequired = slotState == BountySlotState.Available ? (ushort)0 : t.RequiredCount;
            ushort wireProgress = slotState == BountySlotState.Available ? (ushort)0 : progress;
            int wireGold = slotState == BountySlotState.Claimed ? t.RewardGold : spec.MinGold;
            int wireDiamonds = slotState == BountySlotState.Claimed ? t.RewardDiamonds : spec.MaxDiamonds;
            ushort wireItemId = slotState == BountySlotState.Claimed ? t.RewardItemId : (ushort)0;
            ushort wireItemCount = slotState == BountySlotState.Claimed ? t.RewardItemCount : (ushort)0;

            entries[i] = new BountyContractEntry(
                i,
                t.ObjectiveKind,
                slotState,
                wireTarget,
                wireRequired,
                wireProgress,
                wireGold,
                t.RewardPotential,
                wireItemId,
                wireItemCount,
                wireDiamonds);
        }

        return entries;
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
        if (requiredQty == 0)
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
        ulong potential,
        ushort rewardItemId,
        ushort rewardItemCount,
        int diamonds = 0)
    {
        ulong connectionId = state.Session.ConnectionId;
        ulong tick = _currentTick();

        bool walletChanged = false;
        if (gold > 0)
        {
            walletChanged |= state.Wallet.TryCredit(CurrencyKind.Gold, gold, CurrencyReason.QuestReward, tick).IsOk;
        }

        if (diamonds > 0)
        {
            walletChanged |= state.Wallet.TryCredit(CurrencyKind.Diamond, diamonds, CurrencyReason.QuestReward, tick).IsOk;
        }

        if (walletChanged)
        {
            _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(
                connectionId,
                state.Wallet.Gold,
                state.Wallet.Diamonds,
                state.Wallet.Sequence));
        }

        if (potential > 0UL)
        {
            _grantExperienceLocked(state, potential);
        }

        ItemRules rules = _itemRules();
        if (rewardItemId != 0 && rewardItemCount > 0 && rules.Items.TryGet(rewardItemId, out ItemArchetype? itemDef))
        {
            InventoryContainer inv = state.Inventory;
            Span<ItemSlot> before = stackalloc ItemSlot[inv.Slots.Length];
            inv.Slots.CopyTo(before);

            ItemSlot reward = new(rewardItemId, rewardItemCount, 0, itemDef.MaxDurability);

            // Bag slots only: TryAdd would fill the helmet, armour and accessory slots too.
            int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, inv.Capacity);
            Span<ItemSlot> buffer = stackalloc ItemSlot[bagLimit];
            InventoryDraft draft = InventoryDraft.Begin(inv, buffer, bagLimit);
            int leftover = draft.Add(in reward, rules.GetMaxStackSize(rewardItemId));
            draft.CommitTo(inv);
            this.StageSlotDiffsLocked(state, before);
            if (leftover > 0 && _simulation.Entities.HasTransform(state.Entity))
            {
                Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
                ItemSlot drop = reward with { Quantity = (ushort)leftover };
                _spawnGroundLootLocked(pos, drop, state);
            }
        }

        string[] noticeArgs = rewardItemId != 0 && rewardItemCount > 0
            ? ["ticket", rewardItemCount.ToString(CultureInfo.InvariantCulture)]
            : diamonds > 0
                ? ["diamond", diamonds.ToString(CultureInfo.InvariantCulture)]
                : ["gold", gold.ToString(CultureInfo.InvariantCulture)];

        this.QueueSimpleNoticeLocked(
            connectionId,
            SystemNoticeKind.BountyClaimed,
            noticeArgs);
        this.Claimed?.Invoke(state);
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
