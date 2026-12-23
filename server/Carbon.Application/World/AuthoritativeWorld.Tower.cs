// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.AI.Components;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Tower;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy.Currency;
using Carbon.Economy.Tower;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Tower;
using Carbon.Maps.Generators;
using Carbon.Maps.Tower;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Microsoft.Extensions.Logging;
using Carbon.Progression.Achievements;

namespace Carbon.Application.World;

/// <summary>
/// The challenge tower (ADR-095). In the tower world this runs the arenas: waves, timers and the end of runs. In every
/// world it answers the Tower Keeper's progress queries and pays the weekly milestones.
/// </summary>
public sealed partial class AuthoritativeWorld
{
    private readonly TowerRun?[] _towerRuns = new TowerRun?[TowerArenaLayout.ArenaCount];
    private readonly Dictionary<Guid, int> _unsavedTowerBest = new();
    private readonly HashSet<ulong> _towerReturning = new();
    private List<ulong> _pendingTowerReturns = new(4);
    private List<ulong> _dispatchTowerReturns = new(4);
    private bool _pendingTowerSave;
    private bool _dispatchTowerSave;
    private ulong _towerRunOrdinal;
    private readonly ITowerStore? _towerStore;
    private Func<ulong, Task>? _towerReturnCallback;
    private readonly List<ulong> _towerScratch = new(16);
    private readonly ConcurrentQueue<PendingTowerPayment> _towerPayments = new();

    /// <summary>Gets whether this world is the challenge tower.</summary>
    public bool IsTowerWorld => string.Equals(this.GeneratorKind, WorldGeneratorFactory.TowerKind, StringComparison.OrdinalIgnoreCase);

    /// <summary>ADR-095: arenas are bare; nothing is built, planted or harvested there.</summary>
    private bool IsBuildingForbidden => this.IsSafeZoneWorld || this.IsArenaWorld;

    internal void SetTowerReturnCallback(Func<ulong, Task> callback) => _towerReturnCallback = callback;

    /// <summary>Gets whether the character has a run here, connected or not.</summary>
    internal bool HasTowerRun(Guid characterId)
    {
        lock (_gate)
        {
            return this.FindTowerRunLocked(characterId) is not null;
        }
    }

    /// <summary>Whether <see cref="IsBagLocked"/> keeps the player from starting a run.</summary>
    internal bool IsTowerEntryLocked(ulong connectionId)
    {
        lock (_gate)
        {
            return this.IsBagLocked(connectionId);
        }
    }

    /// <summary>Takes a free arena for a climber who has not arrived yet.</summary>
    internal TowerError TryReserveTowerArena(Guid characterId, int floor, out Vector2 entry)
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
                    entry = new Vector2((x + 0.5f) * this.TileSize, (y + 0.5f) * this.TileSize);
                    return TowerError.None;
                }
            }

            return TowerError.Full;
        }
    }

    /// <summary>Starts the run once the climber is in the arena; the next tick spawns the first floor.</summary>
    internal bool StartTowerRun(Guid characterId, ulong connectionId)
    {
        lock (_gate)
        {
            TowerRun? run = this.FindTowerRunLocked(characterId);
            if (run is null || _economy?.Tower is null || !_players.TryGetByConnection(connectionId, out _))
            {
                this.ReleaseTowerRunLocked(characterId);
                return false;
            }

            _ = _towerReturning.Remove(connectionId);
            run.ConnectionId = connectionId;

            // A rest that is already over: the tick spawns the chosen floor.
            run.Floor--;
            run.Phase = TowerPhase.Break;
            run.DeadlineTick = _currentTick;
            return true;
        }
    }

    /// <summary>Frees the arena of a run without a result: a failed entry, or a climber moved out of the tower.</summary>
    internal void ReleaseTowerRun(Guid characterId)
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
    private void AbandonTowerRunLocked(Guid characterId)
    {
        if (this.FindTowerRunLocked(characterId) is { ConnectionId: not 0UL } run)
        {
            _outbound.Pending.TowerStatuses.Add((run.ConnectionId, new TowerStatusSnapshot(
                OpStatus.Ok, TowerError.None, IsReply: false, TowerPhase.Ended, TowerEndReason.Left, (byte)run.Floor, 0, 0)));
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
    internal bool TryLeaveTower(ulong connectionId)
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
                run.PendingEnd = TowerEndReason.Left;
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
    private void DieInTowerLocked(PlayerState victim)
    {
        HealthComponent hp = _simulation.Entities.GetHealth(victim.Entity);
        _simulation.Entities.SetHealth(victim.Entity, new HealthComponent(hp.Max, hp.Max));
        _simulation.MarkDirty(victim.Entity, EntityDirtyMask.Health);
        _statusEffects.Clear(victim.Entity);
        victim.HasPendingAttack = false;
        victim.IsStatsDirty = true;
        if (this.FindTowerRunLocked(victim.SourceCharacter.Id) is { PendingEnd: TowerEndReason.None } run)
        {
            run.PendingEnd = TowerEndReason.Died;
        }
    }

    /// <summary>Whether the climber's run is over and they only wait to be moved: nothing hurts them any more.</summary>
    private bool IsLeavingTowerLocked(PlayerState victim) =>
        this.IsTowerWorld &&
        (this.FindTowerRunLocked(victim.SourceCharacter.Id) is not { } run || run.PendingEnd != TowerEndReason.None);

    private void StepTowerLocked()
    {
        this.DrainTowerPaymentsLocked();
        if (!this.IsTowerWorld)
        {
            return;
        }

        TowerTable? table = _economy?.Tower;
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
            else if (_towerReturning.Add(kvp.Key))
            {
                _pendingTowerReturns.Add(kvp.Key);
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
            run.AbsentSinceTick = _currentTick;
        }

        if (run.PendingEnd != TowerEndReason.None)
        {
            this.EndTowerRunLocked(run, run.PendingEnd);
            return;
        }

        if (!present && _currentTick - run.AbsentSinceTick > (ulong)table.ReconnectSeconds * this.TickRate)
        {
            this.EndTowerRunLocked(run, TowerEndReason.Disconnected);
            return;
        }

        if (run.Phase == TowerPhase.Fighting)
        {
            if (run.MonstersLeft == 0 && present)
            {
                this.RecordTowerBestLocked(run.CharacterId, run.Floor);
                if (run.Floor >= TowerRules.FloorCount)
                {
                    this.EndTowerRunLocked(run, TowerEndReason.Completed);
                    return;
                }

                run.Phase = TowerPhase.Break;
                run.DeadlineTick = _currentTick + ((ulong)table.BreakSeconds * this.TickRate);
            }
            else if (_currentTick >= run.DeadlineTick)
            {
                this.EndTowerRunLocked(run, TowerEndReason.TimedOut);
                return;
            }
        }
        else if (_currentTick >= run.DeadlineTick && present)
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

        ulong left = run.DeadlineTick > _currentTick ? run.DeadlineTick - _currentTick : 0UL;
        int seconds = (int)((left + this.TickRate - 1UL) / this.TickRate);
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
        if (_towerReturning.Add(run.ConnectionId))
        {
            _pendingTowerReturns.Add(run.ConnectionId);
        }
    }

    private bool TryGetArenaAt(Vector2 position, out int arena) =>
        TowerArenaLayout.TryGetArena((int)MathF.Floor(position.X / this.TileSize), (int)MathF.Floor(position.Y / this.TileSize), out arena);

    private void ClearArenaLocked(int arena)
    {
        (int x, int y) = TowerArenaLayout.GetOrigin(arena);
        this.ClearSquareLocked(x, y, TowerArenaLayout.ArenaSize);
    }

    /// <summary>Removes every monster, projectile and loot stack of a square arena. Never called inside the simulation step.</summary>
    private void ClearSquareLocked(int originX, int originY, int size)
    {
        _towerScratch.Clear();
        foreach (KeyValuePair<ulong, NpcActorProfile> kvp in _actorsByNetworkId)
        {
            if (kvp.Value.Kind == EntityKind.Monster &&
                _simulation.TryGetEntityByNetworkId(kvp.Key, out Entity monster) &&
                _simulation.Entities.HasTransform(monster))
            {
                Vector2 at = _simulation.Entities.GetTransform(monster).Position;
                int tileX = (int)MathF.Floor(at.X / this.TileSize);
                int tileY = (int)MathF.Floor(at.Y / this.TileSize);
                if (tileX >= originX && tileX < originX + size && tileY >= originY && tileY < originY + size)
                {
                    _towerScratch.Add(kvp.Key);
                }
            }
        }

        foreach (ulong networkId in _towerScratch)
        {
            _ = _actorsByNetworkId.Remove(networkId);
            if (_simulation.TryGetEntityByNetworkId(networkId, out Entity monster))
            {
                _simulation.DespawnEntity(monster);
            }
        }

        Vector2 center = new((originX + (size / 2f)) * this.TileSize, (originY + (size / 2f)) * this.TileSize);
        _simulation.OverlapCircle(
            center,
            size * this.TileSize,
            _combatHitScratch,
            out int count,
            GroundLootService.LootLayer | World.Projectiles.ProjectileService.ProjectileLayer);
        for (int i = 0; i < count; i++)
        {
            _simulation.DespawnEntity(_combatHitScratch[i]);
        }
    }

    private void StartFloorLocked(TowerRun run, TowerTable table, int floor)
    {
        this.ClearArenaLocked(run.Arena);
        TowerBand band = table.GetBand(floor);
        int level = table.GetLevel(floor);
        bool hasBoss = TowerRules.IsBossFloor(floor);
        DeterministicRandom random = TowerWaveRoller.CreateRandom(_entropy.KeyAt(_currentTick), _currentTick, ++_towerRunOrdinal, (ulong)floor);

        int ordinal = 0;
        if (hasBoss)
        {
            this.SpawnTowerMonsterLocked(run.Arena, ordinal++, band.Boss, level, MonsterRank.Boss);
        }

        int count = hasBoss ? band.BossEscort : band.Count;
        for (int i = 0; i < count; i++)
        {
            string id = band.Monsters[random.NextInt(0, band.Monsters.Count)];
            this.SpawnTowerMonsterLocked(run.Arena, ordinal++, id, level, MonsterRank.Normal);
        }

        this.BindSpawnedMonstersLocked();
        run.Floor = floor;
        run.Phase = TowerPhase.Fighting;
        run.DeadlineTick = _currentTick + ((ulong)table.FloorSeconds * this.TickRate);
        run.MonstersLeft = ordinal;
        run.SentSecondsLeft = -1;
        this.PushTowerStatusLocked(run);
    }

    private void SpawnTowerMonsterLocked(int arena, int ordinal, string monsterId, int level, MonsterRank rank)
    {
        (int x, int y) = TowerArenaLayout.GetSpawnTile(arena, ordinal);
        this.SpawnArenaMonsterLocked(monsterId, level, rank, new Vector2((x + 0.5f) * this.TileSize, (y + 0.5f) * this.TileSize));
    }

    private void SpawnArenaMonsterLocked(
        string monsterId,
        int level,
        MonsterRank rank,
        Vector2 position,
        float healthScale = 1f,
        float damageScale = 1f,
        float speedScale = 1f)
    {
        if (!_creatureCatalog.TryGetIndex(monsterId, out ushort index))
        {
            return;
        }

        MonsterDefinition def = _creatureCatalog.GetDefinition(index);
        StatCurvesConfig curves = _creatures.Spawner.Scaling.Config.StatCurves;
        ScaledMonsterStats stats = new(
            level,
            BandIndex: 0,
            MaxHealth: def.Stats.Hp * curves.Hp.Evaluate(level) * healthScale,
            Damage: def.Stats.Damage * curves.Damage.Evaluate(level) * damageScale,
            Armor: def.Stats.Armor * curves.Armor.Evaluate(level),
            MoveSpeed: def.Stats.Speed * curves.Speed.Evaluate(level) * speedScale,
            IsNight: false);
        Entity monster = MonsterFactory.Spawn(_simulation, _creatureCatalog, index, position, in stats, MonsterLayer, PlayerLayer, rankOverride: rank);

        // The whole arena is in sight and nothing gives up: a wave cannot be waited out from a corner.
        ref AiBrainComponent brain = ref _simulation.Entities.GetComponent<AiBrainComponent>(monster);
        float reach = TowerArenaLayout.ArenaSize * this.TileSize * 1.5f;
        brain = brain with { AggroRadius = reach, LeashRadius = reach };
    }

    private void RecordTowerBestLocked(Guid characterId, int floor)
    {
        _unsavedTowerBest[characterId] = Math.Max(floor, _unsavedTowerBest.GetValueOrDefault(characterId));
        _pendingTowerSave = true;
        this.Achievements?.Reach(characterId, AchievementCounter.TowerFloor, (uint)Math.Max(0, floor));
    }

    private void DispatchTowerOutputs()
    {
        for (int i = 0; i < _dispatchTowerReturns.Count; i++)
        {
            _ = _towerReturnCallback?.Invoke(_dispatchTowerReturns[i]);
        }

        _dispatchTowerReturns.Clear();
        if (_dispatchTowerSave)
        {
            _dispatchTowerSave = false;
            _ = this.SaveTowerBestAsync(CancellationToken.None);
            this.SaveRiftProgress();
        }
    }

    private async Task SaveTowerBestAsync(CancellationToken ct)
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
    internal async Task<TowerProgressRecord> LoadTowerProgressAsync(Guid characterId, int unsavedBest)
    {
        TowerProgressRecord row = await _towerStore!.LoadAsync(characterId).ConfigureAwait(false);
        return row with { HighestFloor = Math.Max(row.HighestFloor, unsavedBest) };
    }

    internal int GetUnsavedTowerBest(Guid characterId)
    {
        lock (_gate)
        {
            return _unsavedTowerBest.GetValueOrDefault(characterId);
        }
    }

    /// <summary>Checks that the player is alive and next to the Tower Keeper of this world.</summary>
    internal TowerError ValidateTowerKeeper(ulong connectionId, ulong npcNetworkId, out Guid characterId)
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
        if (_towerStore is null || _economy?.Tower is null ||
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
    internal async Task<TowerStatusSnapshot> QueryTowerAsync(Guid characterId, int unsavedBest)
    {
        TowerTable? table;
        lock (_gate)
        {
            table = _economy?.Tower;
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
            this.LogTowerStoreFailure(ex);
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
    internal async Task<TowerStatusSnapshot> ClaimTowerRewardAsync(ulong connectionId, ulong npcNetworkId, byte floor, int unsavedBest)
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
            table = _economy!.Tower!;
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
            this.LogTowerStoreFailure(ex);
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
                this.LogTowerStoreFailure(ex);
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

    private void FailPendingTowerPayments()
    {
        while (_towerPayments.TryDequeue(out PendingTowerPayment? payment))
        {
            _ = payment.Completion.TrySetResult(TowerError.Unavailable);
        }
    }

    private TowerError PayTowerRewardLocked(ulong connectionId, PlayerState state, TowerBand band, bool commit)
    {
        if (this.IsBagLocked(connectionId))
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
            float durability = _itemRules.Items.TryGet(reward.ItemId, out ItemArchetype? def) ? def.MaxDurability : 0f;
            ItemSlot prize = new(reward.ItemId, reward.Count, Durability: durability);
            if (draft.Add(in prize, _itemRules.GetMaxStackSize(reward.ItemId)) > 0)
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
        _mutationSlotScratch.Clear();
        InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _mutationSlotScratch);
        this.MarkCharacterDirtyLocked(state, inventoryChanged: _mutationSlotScratch.Count > 0);
        if (_mutationSlotScratch.Count > 0)
        {
            this.StageMutationSlotsLocked(connectionId);
        }

        if (band.Gold > 0L)
        {
            _ = state.Wallet.TryCredit(CurrencyKind.Gold, band.Gold, CurrencyReason.Tower, _currentTick);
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

    private void LogTowerStoreFailure(Exception ex)
    {
        if (_logger.IsEnabled(LogLevel.Warning))
        {
            _logger.LogWarning(ex, "Tower progress store failed.");
        }
    }
}
