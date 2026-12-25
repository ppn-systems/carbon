// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Progression;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Bounties;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Hosting;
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
using Carbon.Application.World.WorldChat;

namespace Carbon.Application.World.Bounties;

/// <summary>
/// Tick-safe, zero-allocation coordinator for daily bounty contracts (ADR-077).
/// Hydrates character day state outside the world lock; accept, abandon and claim are commands of the world that run on
/// its tick, like kills, and dirty records are flushed asynchronously.
/// </summary>
internal sealed class WorldBountyCoordinator : IWorldBountyService
{
    private const float BountyBoardReachTiles = 4.5f;

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly WorldEnvironmentState _environment;
    private readonly IWorldClock _clock;
    private readonly ushort _tickRate;
    private readonly float _tileSize;
    private readonly WorldTables _tables;
    private readonly CharacterProgressionService _progression;
    private readonly Func<ulong, bool> _isBagLocked;
    private readonly OutboundTickBuffer _outbound;
    private readonly Action<PlayerState, bool> _markCharacterDirtyLocked;
    private readonly Action<PlayerState, ulong> _grantExperienceLocked;
    private readonly Action<Vector2, ItemSlot, PlayerState> _spawnGroundLootLocked;
    private readonly ILogger _logger;
    private readonly WorldCommandQueue _commands;
    private readonly WorldChatService _notices;

    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _modifiedSlotsScratch = new(PlayerInventoryLayout.TotalCapacity);

    // Every world's coordinator works on the same book: the progress belongs to the character, not to a world. Its lock
    // is taken inside the world lock, never the other way round.
    private readonly BountyProgressBook _book;

    private BountyService? _bounties;

    /// <summary>Gets or sets who hears a claimed bounty (ADR-108).</summary>
    public Action<PlayerState>? Claimed { get; set; }

    /// <summary>Initializes a new instance of the <see cref="WorldBountyCoordinator"/> class.</summary>
    public WorldBountyCoordinator(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        WorldEnvironmentState environment,
        IWorldClock clock,
        ushort tickRate,
        float tileSize,
        WorldTables tables,
        Func<ulong, bool> isBagLocked,
        CharacterProgressionService progression,
        OutboundTickBuffer outbound,
        Action<PlayerState, bool> markCharacterDirtyLocked,
        Action<PlayerState, ulong> grantExperienceLocked,
        Action<Vector2, ItemSlot, PlayerState> spawnGroundLootLocked,
        ILogger logger,
        WorldCommandQueue commands,
        WorldChatService notices,
        BountyService? bounties = null,
        BountyProgressBook? book = null)
    {
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _tickRate = tickRate;
        _tileSize = tileSize;
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _isBagLocked = isBagLocked ?? throw new ArgumentNullException(nameof(isBagLocked));
        _progression = progression ?? throw new ArgumentNullException(nameof(progression));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _markCharacterDirtyLocked = markCharacterDirtyLocked ?? throw new ArgumentNullException(nameof(markCharacterDirtyLocked));
        _grantExperienceLocked = grantExperienceLocked ?? throw new ArgumentNullException(nameof(grantExperienceLocked));
        _spawnGroundLootLocked = spawnGroundLootLocked ?? throw new ArgumentNullException(nameof(spawnGroundLootLocked));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _notices = notices ?? throw new ArgumentNullException(nameof(notices));
        _bounties = bounties;
        _book = book ?? new BountyProgressBook();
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

        lock (_book.Gate)
        {
            BountyProgressBook.Character state = _book.GetOrCreateLocked(characterId);
            state.Holder = this;
            if (state.IsHydrating || state.HydratedDay == dayNumber)
            {
                return;
            }

            state.IsHydrating = true;
        }

        Task hydrateTask = this.HydrateOnKillBackgroundAsync(characterId, 0UL, dayNumber, service);
        _book.PendingHydrations[characterId] = hydrateTask;
    }

    /// <summary>Awaits completion of any in-flight background bounty hydration tasks.</summary>
    internal async Task WaitForPendingHydrationsAsync()
    {
        foreach (KeyValuePair<Guid, Task> kvp in _book.PendingHydrations)
        {
            await kvp.Value.ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Lets go of a departing character. Progress that is not in the store yet stays in the shared book, where the next
    /// world finds it, until a flush has written it.
    /// </summary>
    public void OnPlayerRemovedLocked(Guid characterId)
    {
        lock (_book.Gate)
        {
            if (_book.States.TryGetValue(characterId, out BountyProgressBook.Character? state) && ReferenceEquals(state.Holder, this))
            {
                state.Holder = null;
                _book.DropIfSavedLocked(characterId);
            }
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
            dayNumber = Math.Max(1, _environment.ComputeDayNumber(_clock.CurrentTick, _tickRate));
        }

        await this.EnsureHydratedAsync(characterId, dayNumber, service, ct).ConfigureAwait(false);

        OpStatus status = action switch
        {
            BountyActionKind.Query => OpStatus.Ok,
            BountyActionKind.Accept => await this.RunOnTickAsync(WorldCommandKind.BountyAccept, connectionId, slotIndex, tileX, tileY, dayNumber).ConfigureAwait(false),
            BountyActionKind.Abandon => await this.RunOnTickAsync(WorldCommandKind.BountyAbandon, connectionId, slotIndex, tileX, tileY, dayNumber).ConfigureAwait(false),
            BountyActionKind.Claim => await this.RunOnTickAsync(WorldCommandKind.BountyClaim, connectionId, slotIndex, tileX, tileY, dayNumber).ConfigureAwait(false),
            BountyActionKind.None or _ => OpStatus.Invalid,
        };

        if (status == OpStatus.Ok && action != BountyActionKind.Query)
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

        // The board as it is now, a read like any other.
        lock (_gate)
        {
            using Lock.Scope held = _book.Gate.EnterScope();
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return new WorldBountyOutcome(OpStatus.NotFound, dayNumber, []);
            }

            BountyProgressBook.Character charState = _book.GetOrCreateLocked(characterId);
            charState.Holder = this;
            return new WorldBountyOutcome(
                status,
                dayNumber,
                this.ProjectEntriesLocked(service, dayNumber, state, charState),
                charState.DailyTurnsUsed,
                BountyService.MaxDailyTurns);
        }
    }

    /// <summary>Accepts, abandons or claims a contract of <paramref name="dayNumber"/>. Call under the world lock.</summary>
    public OpStatus TryActLocked(ulong connectionId, BountyActionKind action, byte slotIndex, int tileX, int tileY, int dayNumber)
    {
        BountyService? service = _bounties;
        if (service is null || !_players.TryGetByConnection(connectionId, out PlayerState? state))
        {
            return OpStatus.NotFound;
        }

        if (action != BountyActionKind.Abandon && !this.IsNearBountyBoardLocked(state, tileX, tileY))
        {
            return OpStatus.OutOfRange;
        }

        if (slotIndex >= BountyService.DailySlotCount)
        {
            return OpStatus.Invalid;
        }

        using Lock.Scope held = _book.Gate.EnterScope();

        // A day that changed since the request was made leaves nothing to act on.
        if (!_book.States.TryGetValue(state.SourceCharacter.Id, out BountyProgressBook.Character? charState) ||
            charState.IsHydrating || charState.HydratedDay != dayNumber)
        {
            return OpStatus.Conflict;
        }

        charState.Holder = this;
        return action switch
        {
            BountyActionKind.Accept => this.AcceptLocked(service, state, charState, slotIndex, dayNumber),
            BountyActionKind.Abandon => this.AbandonLocked(charState, slotIndex),
            BountyActionKind.Claim => this.ClaimLocked(state, charState, slotIndex),
            BountyActionKind.Query or BountyActionKind.None or _ => OpStatus.Invalid,
        };
    }

    private async ValueTask<OpStatus> RunOnTickAsync(WorldCommandKind kind, ulong connectionId, byte slotIndex, int tileX, int tileY, int dayNumber)
    {
        WorldMutationOutcome outcome = await _commands.SubmitTileSlotAsync(kind, connectionId, tileX, tileY, slotIndex, dayNumber).ConfigureAwait(false);
        return outcome.Status;
    }

    private OpStatus AcceptLocked(BountyService service, PlayerState state, BountyProgressBook.Character charState, byte slotIndex, int dayNumber)
    {
        if (HasActiveSlot(charState) ||
            charState.DailyTurnsUsed >= BountyService.MaxDailyTurns ||
            charState.Slots[slotIndex].State != BountySlotState.Available)
        {
            return OpStatus.Conflict;
        }

        charState.DailyTurnsUsed++;
        charState.MetaDirty = true;
        service.FillCharacterContracts(state.SourceCharacter.Id, dayNumber, charState.DailyTurnsUsed, charState.Templates);
        charState.Slots[slotIndex] = new BountyProgressBook.SlotState { State = BountySlotState.Accepted, Progress = 0 };
        charState.AcceptedSlotMask |= (byte)(1 << slotIndex);
        charState.DirtySlotMask |= (byte)(1 << slotIndex);
        _book.HasDirtySlots = true;
        this.QueueSimpleNoticeLocked(state.Session.ConnectionId, SystemNoticeKind.BountyAccepted, []);
        return OpStatus.Ok;
    }

    private OpStatus AbandonLocked(BountyProgressBook.Character charState, byte slotIndex)
    {
        if (charState.Slots[slotIndex].State is not (BountySlotState.Accepted or BountySlotState.Completed))
        {
            return OpStatus.Conflict;
        }

        this.OpenSlotLocked(charState, slotIndex);
        return OpStatus.Ok;
    }

    private OpStatus ClaimLocked(PlayerState state, BountyProgressBook.Character charState, byte slotIndex)
    {
        BountyContractTemplate template = charState.Templates[slotIndex];
        BountySlotState currentState = charState.Slots[slotIndex].State;

        // The claim is saved apart from the character, items or not (see AuthoritativeWorld.IsBagLocked).
        if (currentState == BountySlotState.Claimed || _isBagLocked(state.Session.ConnectionId))
        {
            return OpStatus.Conflict;
        }

        bool delivers = template.ObjectiveKind == BountyObjectiveKind.DeliverMaterial;
        bool ready = delivers
            ? currentState is BountySlotState.Accepted or BountySlotState.Completed &&
              template.RequiredCount > 0 && CountBagItemsLocked(state.Inventory, template.TargetId) >= template.RequiredCount
            : currentState == BountySlotState.Completed;
        if (!ready)
        {
            return OpStatus.Conflict;
        }

        // ADR-120: gold and diamonds are both asked before anything is taken.
        int gold = (int)Math.Min(template.RewardGold, this.GoldCapOf(state.Power));
        if (!WalletRoom.Fits(state, gold, template.RewardDiamonds))
        {
            WalletRoom.Tell(_notices, state, gold, template.RewardDiamonds);
            return OpStatus.Conflict;
        }

        if (delivers)
        {
            this.ConsumeBountyMaterialLocked(state, template.TargetId, template.RequiredCount);
        }

        this.OpenSlotLocked(charState, slotIndex);
        this.GrantBountyRewardsLocked(
            state,
            gold,
            template.RewardPotential,
            template.RewardItemId,
            template.RewardItemCount,
            template.RewardDiamonds);
        return OpStatus.Ok;
    }

    private void OpenSlotLocked(BountyProgressBook.Character charState, byte slotIndex)
    {
        charState.Slots[slotIndex] = new BountyProgressBook.SlotState { State = BountySlotState.Available, Progress = 0 };
        charState.AcceptedSlotMask &= (byte)~(1 << slotIndex);
        charState.DirtySlotMask |= (byte)(1 << slotIndex);
        _book.HasDirtySlots = true;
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
        using Lock.Scope held = _book.Gate.EnterScope();
        if (!_book.States.TryGetValue(characterId, out BountyProgressBook.Character? charState) || charState.IsHydrating)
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
            _book.HasDirtySlots = true;
        }

        if (completedCount > 0)
        {
            this.QueueSimpleNoticeLocked(attacker.Session.ConnectionId, SystemNoticeKind.BountyReadyToClaim, []);
        }
    }

    /// <summary>Flushes all dirty bounty progress records to <see cref="IBountyStore"/> outside the world lock.</summary>
    public Task FlushDirtyAsync(CancellationToken ct = default) => _book.Flushes.RunAsync(this.FlushAllAsync, ct);

    // A claim's flush, a transfer's and the periodic one of every world share a buffer, and an older row written after a
    // claimed one would pay the bounty again: one at a time.
    private async Task FlushAllAsync(CancellationToken ct)
    {
        BountyService? service = _bounties;
        if (service is null)
        {
            return;
        }

        lock (_book.Gate)
        {
            _book.DrainDirtyLocked(only: null);
        }

        await this.WriteBatchAsync(service, ct).ConfigureAwait(false);
    }

    /// <summary>Flushes dirty bounty progress for a single transferred character outside the world lock (ADR-050, ADR-077).</summary>
    public Task FlushCharacterDirtyAsync(Guid characterId, CancellationToken ct = default) =>
        _book.Flushes.RunAsync(token => this.FlushOneAsync(characterId, token), ct);

    private async Task FlushOneAsync(Guid characterId, CancellationToken ct)
    {
        BountyService? service = _bounties;
        if (service is null)
        {
            return;
        }

        lock (_book.Gate)
        {
            _book.DrainDirtyLocked(characterId);
        }

        await this.WriteBatchAsync(service, ct).ConfigureAwait(false);
    }

    private async Task WriteBatchAsync(BountyService service, CancellationToken ct)
    {
        List<BountyProgressRecord> batch = _book.Batch;
        int flushed = 0;
        try
        {
            for (int i = 0; i < batch.Count; i++)
            {
                await service.Store.UpsertAsync(batch[i], ct).ConfigureAwait(false);
                flushed++;
            }
        }
        finally
        {
            lock (_book.Gate)
            {
                _book.EndWriteLocked(flushed);
            }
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
            _logger.LogWarning(ex, "Background bounty hydration failed for character {CharacterId} (connection {ConnectionId}).", characterId, connectionId);
        }
        finally
        {
            _ = _book.PendingHydrations.TryRemove(characterId, out _);
        }
    }

    private async Task EnsureHydratedAsync(Guid characterId, int dayNumber, BountyService service, CancellationToken ct)
    {
        lock (_book.Gate)
        {
            if (_book.States.TryGetValue(characterId, out BountyProgressBook.Character? fast) && !fast.IsHydrating)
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
                                _book.StageDirtyLocked(new BountyProgressRecord(
                                    characterId,
                                    fast.HydratedDay,
                                    i,
                                    fast.Slots[i].State,
                                    fast.Slots[i].Progress));
                            }
                        }

                        if (fast.MetaDirty)
                        {
                            _book.StageDirtyLocked(new BountyProgressRecord(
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

        SemaphoreSlim sem = _book.HydrateLocks.GetOrAdd(characterId, static _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync(ct).ConfigureAwait(false);
        bool filled = false;
        try
        {
            lock (_book.Gate)
            {
                if (_book.States.TryGetValue(characterId, out BountyProgressBook.Character? checkedState) &&
                    checkedState.HydratedDay == dayNumber &&
                    !checkedState.IsHydrating)
                {
                    return;
                }

                BountyProgressBook.Character state = _book.GetOrCreateLocked(characterId);
                state.IsHydrating = true;
            }

            IReadOnlyList<BountyProgressRecord> loaded = await service.Store
                .LoadByCharacterDayAsync(characterId, dayNumber, ct)
                .ConfigureAwait(false);

            lock (_book.Gate)
            {
                BountyProgressBook.Character charState = _book.GetOrCreateLocked(characterId);
                if (charState.HydratedDay != dayNumber)
                {
                    if ((charState.DirtySlotMask != 0 || charState.MetaDirty) && charState.HydratedDay > 0)
                    {
                        for (byte i = 0; i < BountyService.DailySlotCount; i++)
                        {
                            if ((charState.DirtySlotMask & (1 << i)) != 0)
                            {
                                _book.StageDirtyLocked(new BountyProgressRecord(
                                    characterId,
                                    charState.HydratedDay,
                                    i,
                                    charState.Slots[i].State,
                                    charState.Slots[i].Progress));
                            }
                        }

                        if (charState.MetaDirty)
                        {
                            _book.StageDirtyLocked(new BountyProgressRecord(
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

                // Slot rows and the turn counter row are written one at a time, the counter last: a stop between them
                // leaves turns that only the slot rows show.
                byte turnsInSlots = 0;
                bool hasMetaRow = false;
                for (int i = 0; i < loaded.Count; i++)
                {
                    BountyProgressRecord rec = loaded[i];
                    if (rec.SlotIndex == BountyService.DailyTurnsMetaSlot)
                    {
                        BountyProgressRecord resolvedMeta = _book.Dirty.TryGetValue((characterId, dayNumber, BountyService.DailyTurnsMetaSlot), out BountyProgressRecord? dirtyMeta)
                            ? dirtyMeta
                            : rec;
                        charState.DailyTurnsUsed = (byte)Math.Min(byte.MaxValue, (int)resolvedMeta.Progress);
                        hasMetaRow = true;
                        continue;
                    }

                    if (rec.SlotIndex < BountyService.DailySlotCount)
                    {
                        BountyProgressRecord resolved = _book.Dirty.TryGetValue((characterId, dayNumber, rec.SlotIndex), out BountyProgressRecord? dirtyRec)
                            ? dirtyRec
                            : rec;
                        BountySlotState slotState = resolved.State == BountySlotState.Claimed ? BountySlotState.Available : resolved.State;
                        if (resolved.State != BountySlotState.Available)
                        {
                            turnsInSlots++;
                        }

                        charState.Slots[rec.SlotIndex] = new BountyProgressBook.SlotState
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

                if (!hasMetaRow && turnsInSlots > charState.DailyTurnsUsed)
                {
                    charState.DailyTurnsUsed = turnsInSlots;
                }

                service.FillCharacterContracts(characterId, dayNumber, Math.Max(1, (int)charState.DailyTurnsUsed), charState.Templates);
                charState.IsHydrating = false;

                filled = true;

                // The character may have left while the rows were read.
                _book.DropIfSavedLocked(characterId);
            }
        }
        finally
        {
            // A load that failed or was cancelled must not leave the entry loading: no kill would count in any world.
            if (!filled)
            {
                lock (_book.Gate)
                {
                    if (_book.States.TryGetValue(characterId, out BountyProgressBook.Character? unfilled))
                    {
                        unfilled.IsHydrating = false;
                        _book.DropIfSavedLocked(characterId);
                    }
                }
            }

            _ = sem.Release();
        }
    }

    private static bool HasActiveSlot(BountyProgressBook.Character charState)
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
        BountyProgressBook.Character charState)
    {
        if (charState.HydratedDay != dayNumber)
        {
            service.FillCharacterContracts(state.SourceCharacter.Id, dayNumber, 1, charState.Templates);
        }

        ReadOnlySpan<BountyContractTemplate> templates = charState.Templates;
        BountyContractEntry[] entries = new BountyContractEntry[templates.Length];
        InventoryContainer inv = state.Inventory;
        long goldCap = this.GoldCapOf(state.Power);

        for (byte i = 0; i < templates.Length; i++)
        {
            BountyContractTemplate t = templates[i];
            BountyProgressBook.SlotState s = i < charState.Slots.Length ? charState.Slots[i] : default;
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
            // An open slot carries the most it can pay: the roll stays hidden until the claim.
            int wireGold = (int)Math.Min(slotState == BountySlotState.Claimed ? t.RewardGold : spec.MaxGold, goldCap);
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

    // The caller has counted the material.
    private void ConsumeBountyMaterialLocked(PlayerState state, ushort itemId, ushort requiredQty)
    {
        InventoryContainer inv = state.Inventory;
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
        ulong tick = _clock.CurrentTick;

        // The claim asked the wallet first (WalletRoom), so neither credit is refused.
        if (gold > 0)
        {
            _ = state.Wallet.TryCredit(CurrencyKind.Gold, gold, CurrencyReason.QuestReward, tick);
        }

        if (diamonds > 0)
        {
            _ = state.Wallet.TryCredit(CurrencyKind.Diamond, diamonds, CurrencyReason.QuestReward, tick);
        }

        if (gold > 0 || diamonds > 0)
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

        ItemRules rules = _tables.ItemRules;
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
        _outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, 1, kind, args, _clock.CurrentTick));
    }

    // A bounty pays no more gold than the stage of the claimant allows.
    private long GoldCapOf(ulong power) =>
        _tables.Economy?.Config.Bounty.GetGoldCap(_progression.Config.GetEquivalentStage(power)) ?? long.MaxValue;
}
