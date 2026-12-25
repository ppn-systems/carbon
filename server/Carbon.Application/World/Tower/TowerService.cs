// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Persistence;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using Carbon.Economy;
using Carbon.Simulation.World;
using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Arenas;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Economy.Currency;
using Carbon.Economy.Tower;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Tower;
using Carbon.Maps.Tower;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Microsoft.Extensions.Logging;
using Carbon.Progression.Achievements;

namespace Carbon.Application.World.Tower;

/// <summary>
/// The challenge tower (ADR-095). In the tower world this runs the arenas: waves, timers and the end of runs. In every
/// world it answers the Tower Keeper's progress queries and pays the weekly milestones.
/// </summary>
internal sealed class TowerService
{
    private readonly TowerRun?[] _towerRuns = new TowerRun?[TowerArenaLayout.ArenaCount];
    private readonly Dictionary<Guid, int> _unsavedTowerBest = new();
    private ulong _towerRunOrdinal;
    private readonly ConcurrentQueue<PendingTowerPayment> _towerPayments = new();
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _changedSlots = new(8);
    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly NpcCatalog _npcs;
    private readonly StatusEffectService _statusEffects;
    private readonly Func<ItemRules> _itemRules;
    private readonly Func<GameEconomy?> _economy;
    private readonly GameplayEntropy _entropy;
    private readonly OutboundTickBuffer _outbound;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly ITowerStore? _towerStore;
    private readonly bool _isTowerWorld;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly ArenaGrounds _grounds;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _characters;
    private readonly IBagLocks _bags;
    private readonly IPlayerDeeds _deeds;

    public TowerService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        NpcCatalog npcs,
        StatusEffectService statusEffects,
        Func<ItemRules> itemRules,
        Func<GameEconomy?> economy,
        GameplayEntropy entropy,
        OutboundTickBuffer outbound,
        TimeProvider time,
        ILogger logger,
        ITowerStore? towerStore,
        bool isTowerWorld,
        float tileSize,
        ushort tickRate,
        ArenaGrounds grounds,
        IWorldClock clock,
        ICharacterChanges characters,
        IBagLocks bags,
        IPlayerDeeds deeds)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _npcs = npcs;
        _statusEffects = statusEffects;
        _itemRules = itemRules;
        _economy = economy;
        _entropy = entropy;
        _outbound = outbound;
        _time = time;
        _logger = logger;
        _towerStore = towerStore;
        _isTowerWorld = isTowerWorld;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _grounds = grounds;
        _clock = clock;
        _characters = characters;
        _bags = bags;
        _deeds = deeds;
    }

    /// <summary>Gets whether tower progress is kept at all.</summary>
    public bool HasStore => _towerStore is not null;

    /// <summary>Gets whether the character has a run here, connected or not.</summary>
    public bool HasTowerRun(Guid characterId)
    {
        lock (_gate)
        {
            return this.FindTowerRunLocked(characterId) is not null;
        }
    }

    /// <summary>Whether a frozen bag keeps the player from starting a run.</summary>
    public bool IsTowerEntryLocked(ulong connectionId)
    {
        lock (_gate)
        {
            return _bags.IsBagLocked(connectionId);
        }
    }

    /// <summary>Takes a free arena for a climber who has not arrived yet.</summary>
    public TowerError TryReserveTowerArena(Guid characterId, int floor, out Vector2 entry)
    {
        entry = default;
        lock (_gate)
        {
            if (this.FindTowerRunLocked(characterId) is not null)
            {
                return TowerError.InvalidRequest;
            }

            for (int arena = 0; arena < _towerRuns.Length; arena++)
            {
                if (_towerRuns[arena] is null)
                {
                    _towerRuns[arena] = new TowerRun(characterId, arena, floor);
                    (int x, int y) = TowerArenaLayout.GetEntryTile(arena);
                    entry = new Vector2((x + 0.5f) * _tileSize, (y + 0.5f) * _tileSize);
                    return TowerError.None;
                }
            }

            return TowerError.Full;
        }
    }

    /// <summary>Starts the run once the climber is in the arena; the next tick spawns the first floor.</summary>
    public bool StartTowerRun(Guid characterId, ulong connectionId)
    {
        lock (_gate)
        {
            TowerRun? run = this.FindTowerRunLocked(characterId);
            if (run is null || _economy()?.Tower is null || !_players.TryGetByConnection(connectionId, out _))
            {
                this.ReleaseTowerRunLocked(characterId);
                return false;
            }

            _grounds.Forget(connectionId);
            run.ConnectionId = connectionId;

            // A rest that is already over: the tick spawns the chosen floor.
            run.Floor--;
            run.Phase = TowerPhase.Break;
            run.DeadlineTick = _clock.CurrentTick;
            return true;
        }
    }

    /// <summary>Frees the arena of a run without a result: a failed entry, or a climber moved out of the tower.</summary>
    public void ReleaseTowerRun(Guid characterId)
    {
        lock (_gate)
        {
            this.ReleaseTowerRunLocked(characterId);
        }
    }

    /// <summary>
    /// A climber moved out by a route that is not the run's own end (home recall, an admin move): the run is given up and
    /// its client told, so its run display does not stay behind.
    /// </summary>
    public void AbandonTowerRunLocked(Guid characterId)
    {
        if (this.FindTowerRunLocked(characterId) is { ConnectionId: not 0UL } run)
        {
            _outbound.Pending.TowerStatuses.Add((run.ConnectionId, new TowerStatusSnapshot(
                OpStatus.Ok, TowerError.None, IsReply: false, TowerPhase.Ended, run.LeaveReason, (byte)run.Floor, 0, 0)));
        }

        this.ReleaseTowerRunLocked(characterId);
    }

    private void ReleaseTowerRunLocked(Guid characterId)
    {
        TowerRun? run = this.FindTowerRunLocked(characterId);
        if (run is not null)
        {
            this.ClearArenaLocked(run.Arena);
            _towerRuns[run.Arena] = null;
        }
    }

    /// <summary>Gives up the player's run; the tower step ends it on the next tick.</summary>
    public bool TryLeaveTower(ulong connectionId)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                this.FindTowerRunLocked(state.SourceCharacter.Id) is not { } run)
            {
                return false;
            }

            if (run.PendingEnd == TowerEndReason.None)
            {
                run.PendingEnd = run.LeaveReason;
            }

            return true;
        }
    }

    private TowerRun? FindTowerRunLocked(Guid characterId)
    {
        for (int i = 0; i < _towerRuns.Length; i++)
        {
            if (_towerRuns[i] is { } run && run.CharacterId == characterId)
            {
                return run;
            }
        }

        return null;
    }

    /// <summary>ADR-095 D4: a climber never stays dead and loses nothing; the run is lost.</summary>
    public void DieInTowerLocked(PlayerState victim)
    {
        HealthComponent hp = _simulation.Entities.GetHealth(victim.Entity);
        _simulation.Entities.SetHealth(victim.Entity, new HealthComponent(hp.Max, hp.Max));
        _simulation.MarkDirty(victim.Entity, EntityDirtyMask.Health);
        _statusEffects.Clear(victim.Entity);
        victim.HasPendingAttack = false;
        victim.IsStatsDirty = true;
        if (this.FindTowerRunLocked(victim.SourceCharacter.Id) is { PendingEnd: TowerEndReason.None, IsFarewell: false } run)
        {
            run.PendingEnd = TowerEndReason.Died;
        }
    }

    /// <summary>Whether the climber's run is won or over and they only wait to be moved: nothing hurts them any more.</summary>
    public bool IsLeavingTowerLocked(PlayerState victim) =>
        _isTowerWorld &&
        (this.FindTowerRunLocked(victim.SourceCharacter.Id) is not { } run || run.PendingEnd != TowerEndReason.None || run.IsFarewell);

    public void StepTowerLocked()
    {
        this.DrainTowerPaymentsLocked();
        if (!_isTowerWorld)
        {
            return;
        }

        TowerTable? table = _economy()?.Tower;
        bool anyRun = false;
        for (int arena = 0; arena < _towerRuns.Length; arena++)
        {
            if (_towerRuns[arena] is { Phase: not TowerPhase.None } run && table is not null)
            {
                anyRun = true;
                run.MonstersLeft = 0;
                run.ConnectionId = 0UL;
            }
        }

        // Whoever stands in the tower without a run (restart, admin move, ended run) goes back to Skyhaven.
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            if (this.FindTowerRunLocked(kvp.Value.SourceCharacter.Id) is { } run)
            {
                run.ConnectionId = kvp.Key;
            }
            else
            {
                _ = _grounds.SendOut(kvp.Key);
            }
        }

        if (!anyRun)
        {
            return;
        }

        foreach (KeyValuePair<ulong, NpcActorProfile> kvp in _actorsByNetworkId)
        {
            if (kvp.Value.Kind == EntityKind.Monster &&
                _simulation.TryGetEntityByNetworkId(kvp.Key, out Entity monster) &&
                _simulation.Entities.HasTransform(monster) &&
                this.TryGetArenaAt(_simulation.Entities.GetTransform(monster).Position, out int at) &&
                _towerRuns[at] is { } owner)
            {
                owner.MonstersLeft++;
            }
        }

        for (int arena = 0; arena < _towerRuns.Length; arena++)
        {
            if (_towerRuns[arena] is { Phase: not TowerPhase.None } run)
            {
                this.StepTowerRunLocked(run, table!);
            }
        }
    }

    private void StepTowerRunLocked(TowerRun run, TowerTable table)
    {
        bool present = run.ConnectionId != 0UL;
        if (present)
        {
            run.AbsentSinceTick = 0UL;
        }
        else if (run.AbsentSinceTick == 0UL)
        {
            run.AbsentSinceTick = _clock.CurrentTick;
        }

        if (run.PendingEnd != TowerEndReason.None)
        {
            this.EndTowerRunLocked(run, run.PendingEnd);
            return;
        }

        if (run.IsFarewell)
        {
            if (_clock.CurrentTick >= run.DeadlineTick)
            {
                this.EndTowerRunLocked(run, TowerEndReason.Completed);
                return;
            }
        }
        else if (!present && _clock.CurrentTick - run.AbsentSinceTick > (ulong)table.ReconnectSeconds * _tickRate)
        {
            this.EndTowerRunLocked(run, TowerEndReason.Disconnected);
            return;
        }
        else if (run.Phase == TowerPhase.Fighting)
        {
            if (run.MonstersLeft == 0 && present)
            {
                this.RecordTowerBestLocked(run.CharacterId, run.Floor);
                if (_players.TryGetByConnection(run.ConnectionId, out PlayerState? climber))
                {
                    _deeds.RecordQuestDeed(climber, PlayerDeed.TowerFloor, 0U, run.Floor);
                }

                run.Phase = TowerPhase.Break;
                int rest = run.IsFarewell ? TowerRules.FarewellSeconds : table.BreakSeconds;
                run.DeadlineTick = _clock.CurrentTick + ((ulong)rest * _tickRate);
            }
            else if (_clock.CurrentTick >= run.DeadlineTick)
            {
                this.EndTowerRunLocked(run, TowerEndReason.TimedOut);
                return;
            }
        }
        else if (_clock.CurrentTick >= run.DeadlineTick && present)
        {
            this.StartFloorLocked(run, table, run.Floor + 1);
        }

        this.PushTowerStatusLocked(run);
    }

    private void PushTowerStatusLocked(TowerRun run)
    {
        if (run.ConnectionId == 0UL)
        {
            run.SentSecondsLeft = -1;
            return;
        }

        ulong left = run.DeadlineTick > _clock.CurrentTick ? run.DeadlineTick - _clock.CurrentTick : 0UL;
        int seconds = (int)((left + _tickRate - 1UL) / _tickRate);
        if (seconds == run.SentSecondsLeft && run.MonstersLeft == run.SentMonstersLeft)
        {
            return;
        }

        run.SentSecondsLeft = seconds;
        run.SentMonstersLeft = run.MonstersLeft;
        _outbound.Pending.TowerStatuses.Add((run.ConnectionId, new TowerStatusSnapshot(
            OpStatus.Ok,
            TowerError.None,
            IsReply: false,
            run.Phase,
            TowerEndReason.None,
            (byte)run.Floor,
            (byte)Math.Min(run.MonstersLeft, byte.MaxValue),
            (ushort)Math.Min(seconds, ushort.MaxValue))));
    }

    private void EndTowerRunLocked(TowerRun run, TowerEndReason reason)
    {
        this.ClearArenaLocked(run.Arena);
        _towerRuns[run.Arena] = null;
        if (run.ConnectionId == 0UL || !_players.TryGetByConnection(run.ConnectionId, out PlayerState? state))
        {
            return;
        }

        HealthComponent hp = _simulation.Entities.GetHealth(state.Entity);
        _simulation.Entities.SetHealth(state.Entity, new HealthComponent(hp.Max, hp.Max));
        _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        _statusEffects.Clear(state.Entity);
        state.IsStatsDirty = true;
        _outbound.Pending.TowerStatuses.Add((run.ConnectionId, new TowerStatusSnapshot(
            OpStatus.Ok, TowerError.None, IsReply: false, TowerPhase.Ended, reason, (byte)run.Floor, 0, 0)));
        _ = _grounds.SendOut(run.ConnectionId);
    }

    private bool TryGetArenaAt(Vector2 position, out int arena) =>
        TowerArenaLayout.TryGetArena((int)MathF.Floor(position.X / _tileSize), (int)MathF.Floor(position.Y / _tileSize), out arena);

    private void ClearArenaLocked(int arena)
    {
        (int x, int y) = TowerArenaLayout.GetOrigin(arena);
        _grounds.ClearSquare(x, y, TowerArenaLayout.ArenaSize);
    }

    private void StartFloorLocked(TowerRun run, TowerTable table, int floor)
    {
        this.ClearArenaLocked(run.Arena);
        TowerBand band = table.GetBand(floor);
        int level = table.GetLevel(floor);
        bool hasBoss = TowerRules.IsBossFloor(floor);
        DeterministicRandom random = TowerWaveRoller.CreateRandom(_entropy.KeyAt(_clock.CurrentTick), _clock.CurrentTick, ++_towerRunOrdinal, (ulong)floor);

        int ordinal = 0;
        if (hasBoss)
        {
            this.SpawnTowerMonsterLocked(run.Arena, ordinal++, band.Boss, level, MonsterRank.Boss, band.HealthScale);
        }

        int count = hasBoss ? band.BossEscort : band.Count;
        for (int i = 0; i < count; i++)
        {
            string id = band.Monsters[random.NextInt(0, band.Monsters.Count)];
            this.SpawnTowerMonsterLocked(run.Arena, ordinal++, id, level, MonsterRank.Normal);
        }

        _grounds.BindSpawned();
        run.Floor = floor;
        run.Phase = TowerPhase.Fighting;
        run.DeadlineTick = _clock.CurrentTick + ((ulong)table.FloorSeconds * _tickRate);
        run.MonstersLeft = ordinal;
        run.SentSecondsLeft = -1;
        this.PushTowerStatusLocked(run);
    }

    private void SpawnTowerMonsterLocked(int arena, int ordinal, string monsterId, int level, MonsterRank rank, float healthScale = 1f)
    {
        (int x, int y) = TowerArenaLayout.GetSpawnTile(arena, ordinal);
        _grounds.SpawnMonster(monsterId, level, rank, new Vector2((x + 0.5f) * _tileSize, (y + 0.5f) * _tileSize), healthScale);
    }

    private void RecordTowerBestLocked(Guid characterId, int floor)
    {
        _unsavedTowerBest[characterId] = Math.Max(floor, _unsavedTowerBest.GetValueOrDefault(characterId));
        _grounds.RequestProgressSave();
        _deeds.ReachCounter(characterId, AchievementCounter.TowerFloor, (uint)Math.Max(0, floor));
    }

    public async Task SaveTowerBestAsync(CancellationToken ct)
    {
        if (_towerStore is not { } store)
        {
            return;
        }

        KeyValuePair<Guid, int>[] rows;
        lock (_gate)
        {
            if (_unsavedTowerBest.Count == 0)
            {
                return;
            }

            rows = [.. _unsavedTowerBest];
        }

        foreach ((Guid characterId, int floor) in rows)
        {
            try
            {
                await store.SaveHighestFloorAsync(characterId, floor, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Kept in memory; the next flush tries again.
                if (_logger.IsEnabled(LogLevel.Warning))
                {
                    _logger.LogWarning(ex, "Tower progress was not saved.");
                }

                continue;
            }

            lock (_gate)
            {
                if (_unsavedTowerBest.GetValueOrDefault(characterId) == floor)
                {
                    _ = _unsavedTowerBest.Remove(characterId);
                }
            }
        }
    }

    /// <summary>Loads the character's progress, including a floor cleared here that is not stored yet.</summary>
    public async Task<TowerProgressRecord> LoadTowerProgressAsync(Guid characterId, int unsavedBest)
    {
        TowerProgressRecord row = await _towerStore!.LoadAsync(characterId).ConfigureAwait(false);
        return row with { HighestFloor = Math.Max(row.HighestFloor, unsavedBest) };
    }

    public int GetUnsavedTowerBest(Guid characterId)
    {
        lock (_gate)
        {
            return _unsavedTowerBest.GetValueOrDefault(characterId);
        }
    }

    /// <summary>Checks that the player is alive and next to the Tower Keeper of this world.</summary>
    public TowerError ValidateTowerKeeper(ulong connectionId, ulong npcNetworkId, out Guid characterId)
    {
        lock (_gate)
        {
            TowerError error = this.ValidateTowerKeeperLocked(connectionId, npcNetworkId, out PlayerState? state);
            characterId = state?.SourceCharacter.Id ?? Guid.Empty;
            return error;
        }
    }

    private TowerError ValidateTowerKeeperLocked(ulong connectionId, ulong npcNetworkId, out PlayerState? state)
    {
        if (_towerStore is null || _economy()?.Tower is null ||
            !_players.TryGetByConnection(connectionId, out state) ||
            state.IsDead ||
            !_simulation.Entities.HasTransform(state.Entity) ||
            !_actorsByNetworkId.TryGetValue(npcNetworkId, out NpcActorProfile npc) ||
            npc.Kind != EntityKind.Npc ||
            (_npcs.GetSpec(npc.ArchetypeId).Capabilities & NpcCapabilities.Tower) == 0 ||
            !_simulation.TryGetEntityByNetworkId(npcNetworkId, out Entity entity) ||
            !_simulation.Entities.HasTransform(entity))
        {
            state = null;
            return TowerError.InvalidRequest;
        }

        float distance = Vector2.DistanceSquared(_simulation.Entities.GetTransform(state.Entity).Position, _simulation.Entities.GetTransform(entity).Position);
        return distance > EconomyService.VendorRangeSq ? TowerError.OutOfRange : TowerError.None;
    }

    /// <summary>The progress and weekly rewards shown in the tower window.</summary>
    public async Task<TowerStatusSnapshot> QueryTowerAsync(Guid characterId, int unsavedBest)
    {
        TowerTable? table;
        lock (_gate)
        {
            table = _economy()?.Tower;
        }

        if (table is null || _towerStore is null)
        {
            return TowerStatusSnapshot.Refused(OpStatus.NotFound, TowerError.Unavailable);
        }

        TowerProgressRecord row;
        try
        {
            row = await this.LoadTowerProgressAsync(characterId, unsavedBest).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.StoreFailed(ex, "Tower progress");
            return TowerStatusSnapshot.Refused(OpStatus.Conflict, TowerError.Unavailable);
        }

        return this.TowerProgressReply(table, row.HighestFloor, row.ClaimedIn(TowerRules.WeekOf(_time.GetUtcNow())));
    }

    private TowerStatusSnapshot TowerProgressReply(TowerTable table, int highestFloor, int claimedMask)
    {
        int[] golds = new int[TowerRules.MilestoneCount];
        ushort[] ids = new ushort[TowerRules.MilestoneCount * 2];
        ushort[] counts = new ushort[TowerRules.MilestoneCount * 2];
        for (int i = 0; i < golds.Length; i++)
        {
            TowerBand band = table.Bands[i];
            golds[i] = (int)Math.Min(band.Gold, int.MaxValue);
            for (int r = 0; r < band.Items.Count; r++)
            {
                ids[(i * 2) + r] = (ushort)band.Items[r].ItemId;
                counts[(i * 2) + r] = (ushort)band.Items[r].Count;
            }
        }

        return new TowerStatusSnapshot(
            OpStatus.Ok,
            TowerError.None,
            IsReply: true,
            TowerPhase.None,
            TowerEndReason.None,
            0,
            0,
            0,
            (byte)highestFloor,
            (byte)claimedMask,
            golds,
            ids,
            counts);
    }

    /// <summary>
    /// Pays this week's reward of one milestone. The claim is marked in the store first, so two requests cannot both be paid;
    /// a reward that then cannot be paid takes the mark back.
    /// </summary>
    public async Task<TowerStatusSnapshot> ClaimTowerRewardAsync(ulong connectionId, ulong npcNetworkId, byte floor, int unsavedBest)
    {
        if (floor == 0 || floor > TowerRules.FloorCount || !TowerRules.IsBossFloor(floor))
        {
            return TowerStatusSnapshot.Refused(OpStatus.Invalid, TowerError.InvalidRequest);
        }

        int index = (floor / TowerRules.MilestoneFloors) - 1;
        Guid characterId;
        TowerTable table;
        TowerBand band;
        lock (_gate)
        {
            TowerError error = this.ValidateTowerKeeperLocked(connectionId, npcNetworkId, out PlayerState? state);
            if (error != TowerError.None)
            {
                return Refuse(error);
            }

            characterId = state!.SourceCharacter.Id;
            table = _economy()!.Tower!;
            band = table.Bands[index];
            error = this.PayTowerRewardLocked(connectionId, state, band, commit: false);
            if (error != TowerError.None)
            {
                return Refuse(error);
            }
        }

        int week = TowerRules.WeekOf(_time.GetUtcNow());
        TowerProgressRecord row;
        try
        {
            row = await this.LoadTowerProgressAsync(characterId, unsavedBest).ConfigureAwait(false);
            if (row.HighestFloor < floor)
            {
                return Refuse(TowerError.NotReached);
            }

            if (!await _towerStore!.TryClaimAsync(characterId, week, 1 << index).ConfigureAwait(false))
            {
                return Refuse(TowerError.AlreadyClaimed);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.StoreFailed(ex, "Tower progress");
            return Refuse(TowerError.Unavailable);
        }

        // ADR-017: the wallet and the bag change on the tick.
        PendingTowerPayment payment = new(connectionId, npcNetworkId, characterId, band);
        _towerPayments.Enqueue(payment);
        TowerError paid = await payment.Completion.Task.ConfigureAwait(false);
        if (paid != TowerError.None)
        {
            try
            {
                await _towerStore.ReleaseClaimAsync(characterId, week, 1 << index).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.StoreFailed(ex, "Tower progress");
            }

            return Refuse(paid);
        }

        TowerStatusSnapshot progress = await this.QueryTowerAsync(characterId, unsavedBest).ConfigureAwait(false);

        // The reward is in the bag: a progress read that fails now must not answer that nothing happened.
        return progress.Status == OpStatus.Ok
            ? progress
            : this.TowerProgressReply(table, row.HighestFloor, row.ClaimedIn(week) | (1 << index));

        static TowerStatusSnapshot Refuse(TowerError error)
        {
            OpStatus status = OpStatus.Conflict;
            if (error == TowerError.OutOfRange)
            {
                status = OpStatus.OutOfRange;
            }
            else if (error == TowerError.InventoryFull)
            {
                status = OpStatus.InventoryFull;
            }
            else if (error == TowerError.BagFrozen)
            {
                status = OpStatus.Forbidden;
            }

            return TowerStatusSnapshot.Refused(status, error);
        }
    }

    private void DrainTowerPaymentsLocked()
    {
        while (_towerPayments.TryDequeue(out PendingTowerPayment? payment))
        {
            TowerError error = this.ValidateTowerKeeperLocked(payment.ConnectionId, payment.NpcNetworkId, out PlayerState? state);
            if (error == TowerError.None)
            {
                error = state!.SourceCharacter.Id == payment.CharacterId
                    ? this.PayTowerRewardLocked(payment.ConnectionId, state, payment.Band, commit: true)
                    : TowerError.InvalidRequest;
            }

            _ = payment.Completion.TrySetResult(error);
        }
    }

    public void FailPendingTowerPayments()
    {
        while (_towerPayments.TryDequeue(out PendingTowerPayment? payment))
        {
            _ = payment.Completion.TrySetResult(TowerError.Unavailable);
        }
    }

    private TowerError PayTowerRewardLocked(ulong connectionId, PlayerState state, TowerBand band, bool commit)
    {
        if (_bags.IsBagLocked(connectionId))
        {
            return TowerError.BagFrozen;
        }

        if (band.Gold > 0L && !state.Wallet.CanReceive(CurrencyKind.Gold, band.Gold))
        {
            return TowerError.WalletCapReached;
        }

        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        Span<ItemSlot> buffer = stackalloc ItemSlot[bagLimit];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, buffer, bagLimit);
        for (int i = 0; i < band.Items.Count; i++)
        {
            TowerReward reward = band.Items[i];
            float durability = _itemRules().Items.TryGet(reward.ItemId, out ItemArchetype? def) ? def.MaxDurability : 0f;
            ItemSlot prize = new(reward.ItemId, reward.Count, Durability: durability);
            if (draft.Add(in prize, _itemRules().GetMaxStackSize(reward.ItemId)) > 0)
            {
                return TowerError.InventoryFull;
            }
        }

        if (!commit)
        {
            return TowerError.None;
        }

        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);
        draft.CommitTo(state.Inventory);
        _changedSlots.Clear();
        InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _changedSlots);
        _characters.MarkDirty(state, inventoryChanged: _changedSlots.Count > 0);
        if (_changedSlots.Count > 0)
        {
            _outbound.StageSlotChanges(connectionId, _changedSlots);
        }

        if (band.Gold > 0L)
        {
            _ = state.Wallet.TryCredit(CurrencyKind.Gold, band.Gold, CurrencyReason.Tower, _clock.CurrentTick);
            state.IsPersistenceDirty = true;
            _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
        }

        return TowerError.None;
    }

    private sealed class PendingTowerPayment(ulong connectionId, ulong npcNetworkId, Guid characterId, TowerBand band)
    {
        public ulong ConnectionId { get; } = connectionId;

        public ulong NpcNetworkId { get; } = npcNetworkId;

        public Guid CharacterId { get; } = characterId;

        public TowerBand Band { get; } = band;

        public TaskCompletionSource<TowerError> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
