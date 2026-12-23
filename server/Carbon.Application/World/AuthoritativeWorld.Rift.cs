// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Rift;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Economy.Currency;
using Carbon.Economy.Rift;
using Carbon.Items.Rift;
using Carbon.Maps.Generators;
using Carbon.Maps.Rift;
using Carbon.Simulation.World;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World;

/// <summary>
/// Party rifts (ADR-106). The rift world runs the zones: rooms, the clock, the fallen, the two rules of each run and the
/// reward. Offers are made and answered in <see cref="WorldDirectory"/>. A run's members are fixed when it starts.
/// </summary>
public sealed partial class AuthoritativeWorld
{
    private const int RiftBreakSeconds = 3;

    private readonly RiftRun?[] _riftRuns = new RiftRun?[RiftArenaLayout.ZoneCount];
    private readonly IRiftStore? _riftStore;
    private RiftLedger? _riftLedger;
    private ulong _riftRollOrdinal;
    private ulong _riftWaveOrdinal;

    /// <summary>Gets whether this world holds the party rifts.</summary>
    public bool IsRiftWorld => string.Equals(this.GeneratorKind, WorldGeneratorFactory.RiftKind, StringComparison.OrdinalIgnoreCase);

    /// <summary>A world of closed arenas: nothing there pays, drops or is built (ADR-095, ADR-106).</summary>
    private bool IsArenaWorld => this.IsTowerWorld || this.IsRiftWorld;

    internal RiftLedger? RiftLedger => _riftStore is null ? null : _riftLedger ??= new RiftLedger(_riftStore);

    internal RiftTable? RiftTable
    {
        get
        {
            lock (_gate)
            {
                return _economy?.Rift;
            }
        }
    }

    internal DateTimeOffset RiftNow => _time.GetUtcNow();

    /// <summary>Two different rules from the server's secret key (ADR-106 D5).</summary>
    internal (RiftModifier First, RiftModifier Second) RollRiftModifiers()
    {
        lock (_gate)
        {
            DeterministicRandom random = _entropy.KeyAt(_currentTick).CreateRandom(GameplayDomain.Rift, _currentTick, ++_riftRollOrdinal);
            const int Count = (int)RiftModifier.Swarming;
            int first = random.NextInt(0, Count);
            int second = (first + 1 + random.NextInt(0, Count - 1)) % Count;
            return ((RiftModifier)(first + 1), (RiftModifier)(second + 1));
        }
    }

    /// <summary>Checks that the player is alive and next to the Rift Keeper of this world.</summary>
    internal RiftError ValidateRiftKeeper(ulong connectionId, ulong npcNetworkId)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_simulation.Entities.HasTransform(state.Entity) ||
                !_actorsByNetworkId.TryGetValue(npcNetworkId, out NpcActorProfile npc) ||
                npc.Kind != EntityKind.Npc ||
                (_npcs.GetSpec(npc.ArchetypeId).Capabilities & NpcCapabilities.Rift) == 0 ||
                !_simulation.TryGetEntityByNetworkId(npcNetworkId, out Entity keeper) ||
                !_simulation.Entities.HasTransform(keeper))
            {
                return RiftError.InvalidRequest;
            }

            float distance = Vector2.DistanceSquared(_simulation.Entities.GetTransform(state.Entity).Position, _simulation.Entities.GetTransform(keeper).Position);
            return distance > Commerce.EconomyService.VendorRangeSq ? RiftError.OutOfRange : RiftError.None;
        }
    }

    /// <summary>Who plays on a connection here, and whether they may be moved now.</summary>
    internal bool TryReadRiftPlayer(ulong connectionId, out Guid characterId, out string name, out bool ready)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                (characterId, name, ready) = (Guid.Empty, string.Empty, false);
                return false;
            }

            characterId = state.SourceCharacter.Id;
            name = state.SourceCharacter.Name;
            ready = !state.IsDead && state.Bout is null && !this.IsBagLocked(connectionId);
            return true;
        }
    }

    /// <summary>Takes a free zone for a run whose members are still on the way.</summary>
    /// <returns>The zone, or -1 when all are in use.</returns>
    internal int TryReserveRift(long partyId, int tier, RiftModifier first, RiftModifier second, IReadOnlyList<(Guid Id, string Name)> members)
    {
        lock (_gate)
        {
            for (int zone = 0; zone < _riftRuns.Length; zone++)
            {
                if (_riftRuns[zone] is null)
                {
                    RiftMember[] seats = new RiftMember[members.Count];
                    for (int i = 0; i < seats.Length; i++)
                    {
                        seats[i] = new RiftMember(members[i].Id, members[i].Name);
                    }

                    _riftRuns[zone] = new RiftRun(partyId, zone, tier, first, second, seats);
                    return zone;
                }
            }

            return -1;
        }
    }

    /// <summary>Starts the clock once the members have been brought in; fewer than two call the run off.</summary>
    internal void BeginRift(int zone, long partyId, IReadOnlyList<Guid> arrived)
    {
        lock (_gate)
        {
            // Everyone may have come and gone while the last one was being brought in: the zone is then free, or taken again.
            if (_riftRuns[zone] is not { IsStarted: false } run || run.PartyId != partyId)
            {
                return;
            }

            foreach (RiftMember member in run.Members)
            {
                bool here = false;
                for (int i = 0; i < arrived.Count; i++)
                {
                    here |= arrived[i] == member.CharacterId;
                }

                member.IsGone |= !here;
            }

            if (run.ActiveCount < RiftRules.MinMembers || _economy?.Rift is not { } table)
            {
                this.ReadRiftConnectionsLocked(run);
                this.EndRiftLocked(run, RiftEndReason.Cancelled);
                return;
            }

            run.IsStarted = true;
            run.DeadlineTick = _currentTick + ((ulong)table.RunSeconds * this.TickRate);
            run.NextRoomTick = _currentTick;
        }
    }

    /// <summary>Gets the zone and member the character still belongs to.</summary>
    private RiftMember? FindRiftMemberLocked(Guid characterId, out RiftRun? found)
    {
        for (int zone = 0; zone < _riftRuns.Length; zone++)
        {
            if (_riftRuns[zone] is not { } run)
            {
                continue;
            }

            foreach (RiftMember member in run.Members)
            {
                if (member.CharacterId == characterId && !member.IsGone)
                {
                    found = run;
                    return member;
                }
            }
        }

        found = null;
        return null;
    }

    /// <summary>Whether the character has a place in a run, connected or not.</summary>
    internal bool HasRiftMember(Guid characterId)
    {
        lock (_gate)
        {
            return this.FindRiftMemberLocked(characterId, out _) is not null;
        }
    }

    /// <summary>Gives up the player's place; the rift step removes them on the next tick.</summary>
    internal bool TryLeaveRift(ulong connectionId)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                this.FindRiftMemberLocked(state.SourceCharacter.Id, out _) is not { } member)
            {
                return false;
            }

            member.IsLeaving = true;
            return true;
        }
    }

    // Moved out by another route (home recall, an admin move): the place is given up and the client told.
    private void AbandonRiftLocked(Guid characterId)
    {
        if (this.FindRiftMemberLocked(characterId, out RiftRun? run) is not { } member)
        {
            return;
        }

        member.IsGone = true;
        member.GoneReason = RiftEndReason.Left;
        this.QueueRiftEndLocked(run!, member, RiftEndReason.Left, gold: 0);
        if (run!.ActiveCount == 0)
        {
            this.FreeRiftZoneLocked(run);
        }
    }

    // ADR-106 D3: a fallen member loses nothing but time, and stands up where the party fights.
    private void DieInRiftLocked(PlayerState victim)
    {
        RiftMember? member = this.FindRiftMemberLocked(victim.SourceCharacter.Id, out RiftRun? run);
        if (member is null || !run!.IsStarted || member.IsLeaving || _economy?.Rift is not { } table)
        {
            HealthComponent hp = _simulation.Entities.GetHealth(victim.Entity);
            _simulation.Entities.SetHealth(victim.Entity, new HealthComponent(hp.Max, hp.Max));
            _simulation.MarkDirty(victim.Entity, EntityDirtyMask.Health);
            _statusEffects.Clear(victim.Entity);
            return;
        }

        member.RespawnTick = _currentTick + ((ulong)table.RespawnSeconds * this.TickRate);
        ulong penalty = (ulong)table.DeathPenaltySeconds * this.TickRate;
        run.DeadlineTick = run.DeadlineTick > _currentTick + penalty ? run.DeadlineTick - penalty : _currentTick;
        this.LayDownLocked(victim);
    }

    private void LayDownLocked(PlayerState victim)
    {
        victim.IsDead = true;
        HealthComponent hp = _simulation.Entities.GetHealth(victim.Entity);
        _simulation.Entities.SetHealth(victim.Entity, new HealthComponent(0f, hp.Max));
        _simulation.MarkDirty(victim.Entity, EntityDirtyMask.Health);
        if (_simulation.Entities.HasVelocity(victim.Entity))
        {
            _simulation.Entities.SetVelocity(victim.Entity, new Velocity2D(0f, 0f, 5f));
        }

        if (_simulation.Entities.HasCollider(victim.Entity))
        {
            Collider2D collider = _simulation.Entities.GetCollider(victim.Entity);
            _simulation.Entities.SetCollider(victim.Entity, collider with { IsTrigger = true });
        }

        victim.HasPendingInput = false;
        victim.IsPendingJump = false;
        victim.HasPendingAttack = false;
        victim.PendingPickupLootId = 0UL;
        this.ClearAggroAgainstTargetLocked(victim.Entity, _simulation.Entities.GetTransform(victim.Entity).Position);
        _statusEffects.Clear(victim.Entity);
        victim.IsStatsDirty = true;
    }

    // A member leaves the rift standing, whole and clean.
    private void RestoreFromRiftLocked(PlayerState state)
    {
        if (state.IsDead)
        {
            this.RespawnLocked(state, teleportToSanctuary: false);
        }

        HealthComponent hp = _simulation.Entities.GetHealth(state.Entity);
        _simulation.Entities.SetHealth(state.Entity, new HealthComponent(hp.Max, hp.Max));
        _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        _statusEffects.Clear(state.Entity);
        state.IsStatsDirty = true;
    }

    private void StepRiftLocked()
    {
        if (!this.IsRiftWorld)
        {
            return;
        }

        // Whoever stands here without a place (restart, admin move, ended run) goes back to Skyhaven.
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            if (this.FindRiftMemberLocked(kvp.Value.SourceCharacter.Id, out _) is null && _towerReturning.Add(kvp.Key))
            {
                this.RestoreFromRiftLocked(kvp.Value);
                _pendingTowerReturns.Add(kvp.Key);
            }
        }

        bool anyRun = false;
        for (int zone = 0; zone < _riftRuns.Length; zone++)
        {
            if (_riftRuns[zone] is { } run)
            {
                anyRun = true;
                run.MonstersLeft = 0;
            }
        }

        if (!anyRun)
        {
            return;
        }

        bool second = (_currentTick % this.TickRate) == 0UL;
        foreach (KeyValuePair<ulong, NpcActorProfile> kvp in _actorsByNetworkId)
        {
            if (kvp.Value.Kind == EntityKind.Monster &&
                _simulation.TryGetEntityByNetworkId(kvp.Key, out Entity monster) &&
                _simulation.Entities.HasTransform(monster) &&
                this.TryGetRiftRoomAt(_simulation.Entities.GetTransform(monster).Position, out int at, out _) &&
                _riftRuns[at] is { } owner)
            {
                owner.MonstersLeft++;
                if (second && owner.Has(RiftModifier.Regenerating))
                {
                    this.RegenerateRiftMonsterLocked(monster, kvp.Value.Rank);
                }
            }
        }

        for (int zone = 0; zone < _riftRuns.Length; zone++)
        {
            if (_riftRuns[zone] is { IsStarted: true } run)
            {
                this.StepRiftRunLocked(run, second);
            }
        }
    }

    private void RegenerateRiftMonsterLocked(Entity monster, MonsterRank rank)
    {
        HealthComponent hp = _simulation.Entities.GetHealth(monster);
        if (hp.IsDead || hp.Current >= hp.Max)
        {
            return;
        }

        float share = rank == MonsterRank.Boss ? RiftRules.BossRegenShare : RiftRules.RegenShare;
        _simulation.Entities.SetHealth(monster, new HealthComponent(MathF.Min(hp.Max, hp.Current + (hp.Max * share)), hp.Max));
        _simulation.MarkDirty(monster, EntityDirtyMask.Health);
    }

    private void ReadRiftConnectionsLocked(RiftRun run)
    {
        foreach (RiftMember member in run.Members)
        {
            member.ConnectionId = 0UL;
        }

        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            foreach (RiftMember member in run.Members)
            {
                if (member.CharacterId == kvp.Value.SourceCharacter.Id)
                {
                    member.ConnectionId = kvp.Key;
                }
            }
        }
    }

    private byte _debugRiftClearRooms;

    /// <summary>Gets or sets how many rooms of a run empty themselves (<c>CARBON_DEBUG_RIFT_CLEAR</c>, screenshot tool).</summary>
    internal byte DebugRiftClearRooms
    {
        get => _debugRiftClearRooms;
        set
        {
            lock (_gate)
            {
                _debugRiftClearRooms = value;
            }
        }
    }

    private static bool WasDisconnectedOut(RiftRun run, Guid characterId)
    {
        foreach (RiftMember member in run.Members)
        {
            if (member.CharacterId == characterId)
            {
                return member.GoneReason == RiftEndReason.Disconnected;
            }
        }

        return false;
    }

    private void StepRiftRunLocked(RiftRun run, bool second)
    {
        if (_economy?.Rift is not { } table)
        {
            return;
        }

        this.ReadRiftConnectionsLocked(run);
        foreach (RiftMember member in run.Members)
        {
            if (member.IsGone)
            {
                continue;
            }

            if (member.ConnectionId != 0UL)
            {
                member.AbsentSinceTick = 0UL;
            }
            else if (member.AbsentSinceTick == 0UL)
            {
                member.AbsentSinceTick = _currentTick;
                member.LastSent = default;
                member.LastHealth = -1f;
            }

            if (member.IsLeaving)
            {
                this.RemoveRiftMemberLocked(run, member, RiftEndReason.Left);
            }
            else if (member.ConnectionId == 0UL && _currentTick - member.AbsentSinceTick > (ulong)table.ReconnectSeconds * this.TickRate)
            {
                this.RemoveRiftMemberLocked(run, member, RiftEndReason.Disconnected);
            }
        }

        if (!run.OutlivedParty && this.Parties is { } roster && !roster.Exists(run.PartyId))
        {
            if (!roster.TryGetLapse(run.PartyId, out Guid lapsed) || !WasDisconnectedOut(run, lapsed))
            {
                this.EndRiftLocked(run, RiftEndReason.PartyDisbanded);
                return;
            }

            run.OutlivedParty = true;
        }

        if (run.ActiveCount == 0)
        {
            this.FreeRiftZoneLocked(run);
            return;
        }

        if (_currentTick >= run.DeadlineTick)
        {
            this.EndRiftLocked(run, RiftEndReason.TimedOut);
            return;
        }

        bool anyPresent = false;
        foreach (RiftMember member in run.Members)
        {
            if (!member.IsGone && member.ConnectionId != 0UL && _players.TryGetByConnection(member.ConnectionId, out PlayerState? state))
            {
                anyPresent = true;
                this.StepRiftMemberLocked(run, member, state, second);
            }
        }

        run.BlastCount = 0;

        // CARBON_DEBUG_RIFT_CLEAR (screenshot tool): the room empties itself after a few seconds.
        if (run.Room < _debugRiftClearRooms && run.MonstersLeft > 0 && _currentTick % (ulong)(this.TickRate * 3) == 0UL)
        {
            this.ClearRiftZoneLocked(run.Zone);
        }

        if (run.NextRoomTick != 0UL)
        {
            if (_currentTick >= run.NextRoomTick && anyPresent)
            {
                this.StartRiftRoomLocked(run, table);
            }
        }
        else if (run.MonstersLeft == 0 && anyPresent)
        {
            if (run.Room + 1 >= RiftRules.Rooms)
            {
                this.CompleteRiftLocked(run, table);
                return;
            }

            run.Room++;
            run.NextRoomTick = _currentTick + ((ulong)RiftBreakSeconds * this.TickRate);
        }

        this.PushRiftStatusLocked(run);
    }

    private void StepRiftMemberLocked(RiftRun run, RiftMember member, PlayerState state, bool second)
    {
        if (member.RespawnTick != 0UL)
        {
            if (_currentTick >= member.RespawnTick)
            {
                member.RespawnTick = 0UL;
                member.LastHealth = -1f;
                if (state.IsDead)
                {
                    this.RespawnLocked(state, teleportToSanctuary: false);
                }
            }
            else if (!state.IsDead)
            {
                this.LayDownLocked(state); // Reconnecting does not shorten the wait.
            }
        }

        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        if (!this.TryGetRiftRoomAt(position, out int zone, out int room) || zone != run.Zone || room != run.Room)
        {
            (int x, int y) = RiftArenaLayout.GetEntryTile(run.Zone, run.Room, Array.IndexOf(run.Members, member));
            _simulation.EnqueueCommand(SimulationCommand.Teleport(state.Entity, new Vector2((x + 0.5f) * this.TileSize, (y + 0.5f) * this.TileSize)));
            return;
        }

        if (state.IsDead)
        {
            member.LastHealth = -1f;
            return;
        }

        if (run.Has(RiftModifier.Withering) && member.LastHealth >= 0f)
        {
            HealthComponent healed = _simulation.Entities.GetHealth(state.Entity);
            if (healed.Current > member.LastHealth)
            {
                float kept = member.LastHealth + ((healed.Current - member.LastHealth) * RiftRules.WitheredHealing);
                _simulation.Entities.SetHealth(state.Entity, new HealthComponent(kept, healed.Max));
                _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
            }
        }

        for (int i = 0; i < run.BlastCount && !state.IsDead; i++)
        {
            float reach = RiftRules.ExplosionTiles * this.TileSize;
            if (Vector2.DistanceSquared(position, run.Blasts[i]) <= reach * reach)
            {
                this.HurtInRiftLocked(state, RiftRules.ExplosionShare, position);
            }
        }

        if (second && !state.IsDead && run.Has(RiftModifier.ToxicFloor) && this.IsInRiftPool(run, position))
        {
            this.HurtInRiftLocked(state, RiftRules.PoolShare, position);
        }

        member.LastHealth = _simulation.Entities.GetHealth(state.Entity).Current;
    }

    private bool IsInRiftPool(RiftRun run, Vector2 position)
    {
        (int originX, int originY) = RiftArenaLayout.GetOrigin(run.Zone, run.Room);
        float reach = RiftArenaLayout.PoolRadiusTiles * this.TileSize;
        for (int i = 0; i < RiftArenaLayout.PoolCount; i++)
        {
            (float x, float y) = RiftArenaLayout.GetPoolOffset(i);
            if (Vector2.DistanceSquared(position, new Vector2((originX + x) * this.TileSize, (originY + y) * this.TileSize)) <= reach * reach)
            {
                return true;
            }
        }

        return false;
    }

    private void HurtInRiftLocked(PlayerState victim, float share, Vector2 position)
    {
        if (victim.IsGodMode || victim.IsCreative)
        {
            return;
        }

        // A blow like any other: without this the out-of-combat regeneration would undo a pool as it hurts.
        victim.LastCombatDamageTick = _currentTick;
        HealthComponent hp = _simulation.Entities.GetHealth(victim.Entity);
        float left = hp.Current - (hp.Max * share);
        if (left <= 0f)
        {
            this.KillPlayerLocked(victim, 0UL, position, DeathCause.Unknown);
            return;
        }

        _simulation.Entities.SetHealth(victim.Entity, new HealthComponent(left, hp.Max));
        _simulation.MarkDirty(victim.Entity, EntityDirtyMask.Health);
    }

    // ADR-106 D5 volatile: noted here, applied by the step, never in the middle of the attack that killed it.
    private void OnRiftMonsterKilledLocked(Vector2 position)
    {
        if (this.TryGetRiftRoomAt(position, out int zone, out _) &&
            _riftRuns[zone] is { } run &&
            run.Has(RiftModifier.Volatile) &&
            run.BlastCount < run.Blasts.Length)
        {
            run.Blasts[run.BlastCount++] = position;
        }
    }

    // ADR-106 D5 vampiric.
    private void OnRiftMonsterHit(Entity attacker, float dealt)
    {
        if (!this.IsRiftWorld || dealt <= 0f ||
            !_simulation.Entities.IsAlive(attacker) ||
            !_simulation.Entities.HasTransform(attacker) ||
            !_simulation.Entities.HasHealth(attacker) ||
            !this.TryGetRiftRoomAt(_simulation.Entities.GetTransform(attacker).Position, out int zone, out _) ||
            _riftRuns[zone] is not { } run ||
            !run.Has(RiftModifier.Vampiric))
        {
            return;
        }

        HealthComponent hp = _simulation.Entities.GetHealth(attacker);
        if (!hp.IsDead)
        {
            _simulation.Entities.SetHealth(attacker, new HealthComponent(MathF.Min(hp.Max, hp.Current + (dealt * RiftRules.VampiricShare)), hp.Max));
            _simulation.MarkDirty(attacker, EntityDirtyMask.Health);
        }
    }

    private bool TryGetRiftRoomAt(Vector2 position, out int zone, out int room) =>
        RiftArenaLayout.TryGetRoom((int)MathF.Floor(position.X / this.TileSize), (int)MathF.Floor(position.Y / this.TileSize), out zone, out room);

    private void ClearRiftZoneLocked(int zone)
    {
        for (int room = 0; room < RiftArenaLayout.RoomsPerZone; room++)
        {
            (int x, int y) = RiftArenaLayout.GetOrigin(zone, room);
            this.ClearSquareLocked(x, y, RiftArenaLayout.RoomSize);
        }
    }

    private void StartRiftRoomLocked(RiftRun run, RiftTable table)
    {
        this.ClearRiftZoneLocked(run.Zone);
        run.NextRoomTick = 0UL;
        RiftBandEntry band = table.GetBand(run.Tier);
        int level = RiftRules.LevelOf(run.Tier);
        bool boss = run.Room + 1 >= RiftRules.Rooms;
        DeterministicRandom random = _entropy.KeyAt(_currentTick).CreateRandom(GameplayDomain.Rift, _currentTick, ++_riftWaveOrdinal);
        int members = run.ActiveCount;

        int ordinal = 0;
        if (boss)
        {
            this.SpawnRiftMonsterLocked(run, ordinal++, band.Boss, level, MonsterRank.Boss, members);
            for (int i = 0; run.Has(RiftModifier.Bodyguards) && i < RiftRules.Bodyguards; i++)
            {
                this.SpawnRiftMonsterLocked(run, ordinal++, band.Monsters[random.NextInt(0, band.Monsters.Count)], level, MonsterRank.Elite, members);
            }
        }

        int count = boss ? band.BossEscort : band.Count;
        if (run.Has(RiftModifier.Swarming))
        {
            count = (int)MathF.Ceiling(count * RiftRules.SwarmingCount);
        }

        for (int i = 0; i < count; i++)
        {
            this.SpawnRiftMonsterLocked(run, ordinal++, band.Monsters[random.NextInt(0, band.Monsters.Count)], level, MonsterRank.Normal, members);
        }

        this.BindSpawnedMonstersLocked();
        run.MonstersLeft = ordinal;
    }

    private void SpawnRiftMonsterLocked(RiftRun run, int ordinal, string monsterId, int level, MonsterRank rank, int members)
    {
        (int x, int y) = RiftArenaLayout.GetSpawnTile(run.Zone, run.Room, ordinal);
        this.SpawnArenaMonsterLocked(
            monsterId,
            level,
            rank,
            new Vector2((x + 0.5f) * this.TileSize, (y + 0.5f) * this.TileSize),
            healthScale: RiftRules.HealthFor(members) * (run.Has(RiftModifier.Fortified) ? RiftRules.FortifiedHealth : 1f),
            damageScale: run.Has(RiftModifier.Frenzied) ? RiftRules.FrenziedDamage : 1f,
            speedScale: run.Has(RiftModifier.Swift) ? RiftRules.SwiftSpeed : 1f);
    }

    // ADR-106 D6: each member present when the boss falls is paid, at most the day's limit.
    private void CompleteRiftLocked(RiftRun run, RiftTable table)
    {
        int secondsLeft = (int)((run.DeadlineTick - _currentTick) / this.TickRate);
        long gold = table.GetGold(run.Tier, secondsLeft);
        int day = RiftRules.DayOf(_time.GetUtcNow());
        foreach (RiftMember member in run.Members)
        {
            if (member.IsGone || member.ConnectionId == 0UL ||
                this.RiftLedger is not { } ledger ||
                !_players.TryGetByConnection(member.ConnectionId, out PlayerState? state))
            {
                continue;
            }

            ledger.Release(member.CharacterId);
            _pendingTowerSave = true;
            long paid = 0L;
            if (!state.Wallet.CanReceive(CurrencyKind.Gold, gold))
            {
                _ = ledger.RecordClear(member.CharacterId, run.Tier, day, dailyLimit: 0);
            }
            else if (ledger.RecordClear(member.CharacterId, run.Tier, day, table.DailyRewards) &&
                     state.Wallet.TryCredit(CurrencyKind.Gold, gold, CurrencyReason.Rift, _currentTick).IsOk)
            {
                paid = gold;
                this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
                _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(member.ConnectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
            }
            else
            {
                this.QueueSystemNoticeLocked(member.ConnectionId, Carbon.Contracts.Social.SystemNoticeKind.RiftRewardSpent, []);
            }

            this.RemoveRiftMemberLocked(run, member, RiftEndReason.Completed, (int)Math.Min(paid, int.MaxValue));
        }

        this.EndRiftLocked(run, RiftEndReason.Disconnected);
    }

    private void RemoveRiftMemberLocked(RiftRun run, RiftMember member, RiftEndReason reason, int gold = 0)
    {
        member.IsGone = true;
        member.GoneReason = reason;
        this.QueueRiftEndLocked(run, member, reason, gold);
        if (member.ConnectionId != 0UL && _players.TryGetByConnection(member.ConnectionId, out PlayerState? state))
        {
            this.RestoreFromRiftLocked(state);
            if (_towerReturning.Add(member.ConnectionId))
            {
                _pendingTowerReturns.Add(member.ConnectionId);
            }
        }
    }

    private void EndRiftLocked(RiftRun run, RiftEndReason reason)
    {
        foreach (RiftMember member in run.Members)
        {
            if (!member.IsGone)
            {
                this.RemoveRiftMemberLocked(run, member, reason);
            }
        }

        this.FreeRiftZoneLocked(run);
    }

    private void FreeRiftZoneLocked(RiftRun run)
    {
        if (_riftRuns[run.Zone] == run)
        {
            this.ClearRiftZoneLocked(run.Zone);
            _riftRuns[run.Zone] = null;
        }
    }

    private RiftStatusSnapshot RiftRunStatusLocked(RiftRun run, int self)
    {
        ulong left = run.DeadlineTick > _currentTick ? run.DeadlineTick - _currentTick : 0UL;
        int down = 0;
        int away = 0;
        for (int i = 0; i < run.Members.Length; i++)
        {
            down |= run.Members[i].RespawnTick != 0UL && !run.Members[i].IsGone ? 1 << i : 0;
            away |= run.Members[i].IsGone || run.Members[i].ConnectionId == 0UL ? 1 << i : 0;
        }

        ulong respawn = run.Members[self].RespawnTick;
        return new RiftStatusSnapshot
        {
            Status = OpStatus.Ok,
            Phase = RiftPhase.Run,
            Tier = (byte)run.Tier,
            Level = (byte)RiftRules.LevelOf(run.Tier),
            FirstModifier = run.First,
            SecondModifier = run.Second,
            Room = (byte)(run.Room + 1),
            MonstersLeft = (byte)Math.Min(run.MonstersLeft, byte.MaxValue),
            SecondsLeft = (ushort)Math.Min((left + this.TickRate - 1UL) / this.TickRate, ushort.MaxValue),
            SelfIndex = (byte)self,
            MemberCount = (byte)run.Members.Length,
            DownMask = (byte)down,
            AwayMask = (byte)away,
            RespawnSeconds = respawn > _currentTick ? (byte)Math.Min((respawn - _currentTick + this.TickRate - 1UL) / this.TickRate, byte.MaxValue) : (byte)0,
            Member0 = run.Members[0].Name,
            Member1 = run.Members.Length > 1 ? run.Members[1].Name : null,
            Member2 = run.Members.Length > 2 ? run.Members[2].Name : null,
            Member3 = run.Members.Length > 3 ? run.Members[3].Name : null,
        };
    }

    private void PushRiftStatusLocked(RiftRun run)
    {
        for (int i = 0; i < run.Members.Length; i++)
        {
            RiftMember member = run.Members[i];
            if (member.IsGone || member.ConnectionId == 0UL)
            {
                continue;
            }

            RiftStatusSnapshot status = this.RiftRunStatusLocked(run, i);
            if (status != member.LastSent)
            {
                member.LastSent = status;
                _outbound.Pending.RiftStatuses.Add((member.ConnectionId, status));
            }
        }
    }

    private void QueueRiftEndLocked(RiftRun run, RiftMember member, RiftEndReason reason, int gold)
    {
        if (member.ConnectionId != 0UL)
        {
            _outbound.Pending.RiftStatuses.Add((member.ConnectionId, this.RiftRunStatusLocked(run, Array.IndexOf(run.Members, member)) with
            {
                Phase = RiftPhase.Ended,
                EndReason = reason,
                Gold = gold,
                RespawnSeconds = 0,
            }));
        }
    }

    private void SaveRiftProgress() => _ = this.SaveRiftProgressAsync(System.Threading.CancellationToken.None);

    // The day's count is stored before the wallet it paid into (the flush and the move home both await this first): a
    // crash between the two loses that one reward, never pays a sixth.
    private Task SaveRiftProgressAsync(System.Threading.CancellationToken ct) =>
        _riftLedger is { HasUnsaved: true } ledger ? ledger.SaveAsync(this.LogRiftStoreFailure, ct) : Task.CompletedTask;

    internal void LogRiftStoreFailure(Exception ex)
    {
        if (_logger.IsEnabled(LogLevel.Warning))
        {
            _logger.LogWarning(ex, "Rift progress store failed.");
        }
    }
}
