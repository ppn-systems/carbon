// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Combat;
using Carbon.Application.World.Death;
using Carbon.Application.World.Deeds;
using Carbon.Application.Persistence;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Commerce;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Economy.Currency;
using Carbon.Economy.Rift;
using Carbon.Items.Rift;
using Carbon.Progression.Achievements;
using Carbon.Maps.Rift;
using Carbon.Simulation.World;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Microsoft.Extensions.Logging;
using Carbon.Application.World.WorldChat;

namespace Carbon.Application.World.Rift;

/// <summary>
/// Party rifts (ADR-106). The rift world runs the zones: rooms, the clock, the fallen, the two rules of each run and the
/// reward. Offers are made and answered in the world directory. A run's members are fixed when it starts.
/// </summary>
internal sealed class RiftService
{
    private readonly RiftRun?[] _riftRuns = new RiftRun?[RiftArenaLayout.ZoneCount];
    private readonly RiftPayouts _payouts;
    private readonly RiftItemRewards _rewards;
    private readonly PlayerDeeds _deeds;
    private ulong _riftRollOrdinal;
    private ulong _riftWaveOrdinal;
    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly NpcCatalog _npcs;
    private readonly StatusEffectService _statusEffects;
    private readonly WorldTables _tables;
    private readonly GameplayEntropy _entropy;
    private readonly OutboundTickBuffer _outbound;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly PartyShare _partyShare;
    private readonly bool _isRiftWorld;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly ArenaGrounds _grounds;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _characters;
    private readonly BagLocks _bags;
    private readonly PlayerRevival _revival;
    private readonly MonsterAggro _aggro;
    private readonly WorldChatService _notices;

    public RiftService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        NpcCatalog npcs,
        StatusEffectService statusEffects,
        WorldTables tables,
        GameplayEntropy entropy,
        OutboundTickBuffer outbound,
        TimeProvider time,
        ILogger logger,
        RiftLedger? ledger,
        PartyShare partyShare,
        bool isRiftWorld,
        float tileSize,
        ushort tickRate,
        ArenaGrounds grounds,
        IWorldClock clock,
        ICharacterChanges characters,
        BagLocks bags,
        PlayerRevival revival,
        MonsterAggro aggro,
        WorldChatService notices,
        RiftPayouts payouts,
        RiftItemRewards rewards,
        PlayerDeeds deeds)
    {
        this.RiftLedger = ledger;
        _deeds = deeds;
        _rewards = rewards;
        _payouts = payouts;
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _npcs = npcs;
        _statusEffects = statusEffects;
        _tables = tables;
        _entropy = entropy;
        _outbound = outbound;
        _time = time;
        _logger = logger;
        _partyShare = partyShare;
        _isRiftWorld = isRiftWorld;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _grounds = grounds;
        _clock = clock;
        _characters = characters;
        _bags = bags;
        _revival = revival;
        _aggro = aggro;
        _notices = notices;
    }

    /// <summary>Gets the progress of the characters; always there in the rift world.</summary>
    public RiftLedger? RiftLedger { get; }

    public RiftTable? RiftTable
    {
        get
        {
            lock (_gate)
            {
                return _tables.Economy?.Rift;
            }
        }
    }

    public DateTimeOffset RiftNow => _time.GetUtcNow();

    /// <summary>Two different rules from the server's secret key (ADR-106 D5).</summary>
    public (RiftModifier First, RiftModifier Second) RollRiftModifiers()
    {
        lock (_gate)
        {
            DeterministicRandom random = _entropy.KeyAt(_clock.CurrentTick).CreateRandom(GameplayDomain.Rift, _clock.CurrentTick, ++_riftRollOrdinal);
            const int Count = (int)RiftModifier.Swarming;
            int first = random.NextInt(0, Count);
            int second = (first + 1 + random.NextInt(0, Count - 1)) % Count;
            return ((RiftModifier)(first + 1), (RiftModifier)(second + 1));
        }
    }

    /// <summary>Checks that the player is alive and next to the Rift Keeper of this world.</summary>
    public RiftError ValidateRiftKeeper(ulong connectionId, ulong npcNetworkId)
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
    public bool TryReadRiftPlayer(ulong connectionId, out Guid characterId, out string name, out bool ready)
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
            ready = !state.IsDead && state.Bout is null && !_bags.IsBagLocked(connectionId);
            return true;
        }
    }

    /// <summary>Takes a free zone for a run whose members are still on the way.</summary>
    /// <returns>The zone, or -1 when all are in use.</returns>
    public int TryReserveRift(long partyId, int tier, RiftModifier first, RiftModifier second, IReadOnlyList<(Guid Id, string Name)> members)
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
    public void BeginRift(int zone, long partyId, IReadOnlyList<Guid> arrived)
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

            if (run.ActiveCount < RiftRules.MinMembers || _tables.Economy?.Rift is not { } table)
            {
                this.ReadRiftConnectionsLocked(run);
                this.EndRiftLocked(run, RiftEndReason.Cancelled);
                return;
            }

            run.Begin(_clock.CurrentTick, table.RunSeconds, _tickRate);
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
    public bool HasRiftMember(Guid characterId)
    {
        lock (_gate)
        {
            return this.FindRiftMemberLocked(characterId, out _) is not null;
        }
    }

    /// <summary>Gives up the player's place; the rift step removes them on the next tick.</summary>
    public bool TryLeaveRift(ulong connectionId)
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
    public void AbandonRiftLocked(Guid characterId)
    {
        if (this.FindRiftMemberLocked(characterId, out RiftRun? run) is not { } member)
        {
            return;
        }

        member.IsGone = true;
        member.GoneReason = run!.Stage == RiftStage.Farewell ? RiftEndReason.Completed : RiftEndReason.Left;
        this.QueueRiftEndLocked(run, member, member.GoneReason, member.Reward);
        if (run!.ActiveCount == 0)
        {
            this.FreeRiftZoneLocked(run);
        }
    }

    // ADR-106 D3: a fallen member loses nothing but time, and stands up where the party fights.
    public void DieInRiftLocked(PlayerState victim)
    {
        RiftMember? member = this.FindRiftMemberLocked(victim.SourceCharacter.Id, out RiftRun? run);
        if (member is null || !run!.IsStarted || run.Stage == RiftStage.Farewell || member.IsLeaving || _tables.Economy?.Rift is not { } table)
        {
            HealthComponent hp = _simulation.Entities.GetHealth(victim.Entity);
            _simulation.Entities.SetHealth(victim.Entity, new HealthComponent(hp.Max, hp.Max));
            _simulation.MarkDirty(victim.Entity, EntityDirtyMask.Health);
            _statusEffects.Clear(victim.Entity);
            return;
        }

        member.RespawnTick = _clock.CurrentTick + ((ulong)table.RespawnSeconds * _tickRate);
        run.Penalize((ulong)table.DeathPenaltySeconds * _tickRate, _clock.CurrentTick);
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
        _aggro.Drop(victim.Entity, _simulation.Entities.GetTransform(victim.Entity).Position);
        _statusEffects.Clear(victim.Entity);
        victim.IsStatsDirty = true;
    }

    // A member leaves the rift standing, whole and clean.
    private void RestoreFromRiftLocked(PlayerState state)
    {
        if (state.IsDead)
        {
            _revival.Revive(state, teleportToSanctuary: false);
        }

        HealthComponent hp = _simulation.Entities.GetHealth(state.Entity);
        _simulation.Entities.SetHealth(state.Entity, new HealthComponent(hp.Max, hp.Max));
        _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        _statusEffects.Clear(state.Entity);
        state.IsStatsDirty = true;
    }

    public void StepRiftLocked()
    {
        if (!_isRiftWorld)
        {
            return;
        }

        // Whoever stands here without a place (restart, admin move, ended run) goes back to Skyhaven.
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            if (this.FindRiftMemberLocked(kvp.Value.SourceCharacter.Id, out _) is null && _grounds.SendOut(kvp.Key))
            {
                this.RestoreFromRiftLocked(kvp.Value);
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

        bool second = (_clock.CurrentTick % _tickRate) == 0UL;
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
    public byte DebugRiftClearRooms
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
        if (_tables.Economy?.Rift is not { } table)
        {
            return;
        }

        this.ReadRiftConnectionsLocked(run);
        bool won = run.Stage == RiftStage.Farewell;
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
                member.AbsentSinceTick = _clock.CurrentTick;
                member.LastSent = default;
                member.LastHealth = -1f;
            }

            if (member.IsLeaving)
            {
                this.RemoveRiftMemberLocked(run, member, won ? RiftEndReason.Completed : RiftEndReason.Left, member.Reward);
            }
            else if (!won && member.ConnectionId == 0UL && _clock.CurrentTick - member.AbsentSinceTick > (ulong)table.ReconnectSeconds * _tickRate)
            {
                this.RemoveRiftMemberLocked(run, member, RiftEndReason.Disconnected);
            }
        }

        if (!won && !run.OutlivedParty && _partyShare.Roster is { } roster && !roster.Exists(run.PartyId))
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

        if (run.IsTimedOut(_clock.CurrentTick))
        {
            this.EndRiftLocked(run, RiftEndReason.TimedOut);
            return;
        }

        bool anyPresent = false;
        foreach (RiftMember member in run.Members)
        {
            anyPresent |= !member.IsGone && _players.ContainsConnection(member.ConnectionId);
        }

        // Ahead of the members: on the tick the boss falls, its blast and the floor already hurt nobody.
        switch (run.Advance(_clock.CurrentTick, anyPresent))
        {
            case RiftDue.OpenRoom:
                this.StartRiftRoomLocked(run, table);
                break;
            case RiftDue.Settle:
                this.CompleteRiftLocked(run, table);
                break;
            case RiftDue.SendHome:
                this.EndRiftLocked(run, RiftEndReason.Completed);
                return;
            case RiftDue.Nothing:
            default:
                break;
        }

        foreach (RiftMember member in run.Members)
        {
            if (!member.IsGone && member.ConnectionId != 0UL && _players.TryGetByConnection(member.ConnectionId, out PlayerState? state))
            {
                this.StepRiftMemberLocked(run, member, state, second);
            }
        }

        run.BlastCount = 0;

        // CARBON_DEBUG_RIFT_CLEAR (screenshot tool): the room empties itself after a few seconds.
        if (run.Room < _debugRiftClearRooms && run.MonstersLeft > 0 && _clock.CurrentTick % (ulong)(_tickRate * 3) == 0UL)
        {
            this.ClearRiftZoneLocked(run.Zone);
        }

        this.PushRiftStatusLocked(run);
    }

    private void StepRiftMemberLocked(RiftRun run, RiftMember member, PlayerState state, bool second)
    {
        bool won = run.Stage == RiftStage.Farewell;
        if (won && (state.IsDead || member.RespawnTick != 0UL))
        {
            member.RespawnTick = 0UL;
            member.LastHealth = -1f;
            if (state.IsDead)
            {
                _revival.Revive(state, teleportToSanctuary: false);
            }
        }
        else if (member.RespawnTick != 0UL)
        {
            if (_clock.CurrentTick >= member.RespawnTick)
            {
                member.RespawnTick = 0UL;
                member.LastHealth = -1f;
                if (state.IsDead)
                {
                    _revival.Revive(state, teleportToSanctuary: false);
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
            _simulation.EnqueueCommand(SimulationCommand.Teleport(state.Entity, new Vector2((x + 0.5f) * _tileSize, (y + 0.5f) * _tileSize)));
            return;
        }

        if (state.IsDead || won)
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
            float reach = RiftRules.ExplosionTiles * _tileSize;
            if (Vector2.DistanceSquared(position, run.Blasts[i]) <= reach * reach)
            {
                this.HurtInRiftLocked(state, RiftRules.ExplosionShare);
            }
        }

        if (second && !state.IsDead && run.Has(RiftModifier.ToxicFloor) && this.IsInRiftPool(run, position))
        {
            this.HurtInRiftLocked(state, RiftRules.PoolShare);
        }

        member.LastHealth = _simulation.Entities.GetHealth(state.Entity).Current;
    }

    private bool IsInRiftPool(RiftRun run, Vector2 position)
    {
        (int originX, int originY) = RiftArenaLayout.GetOrigin(run.Zone, run.Room);
        float reach = RiftArenaLayout.PoolRadiusTiles * _tileSize;
        for (int i = 0; i < RiftArenaLayout.PoolCount; i++)
        {
            (float x, float y) = RiftArenaLayout.GetPoolOffset(i);
            if (Vector2.DistanceSquared(position, new Vector2((originX + x) * _tileSize, (originY + y) * _tileSize)) <= reach * reach)
            {
                return true;
            }
        }

        return false;
    }

    private void HurtInRiftLocked(PlayerState victim, float share)
    {
        if (victim.IsGodMode || victim.IsCreative)
        {
            return;
        }

        // A blow like any other: without this the out-of-combat regeneration would undo a pool as it hurts.
        victim.LastCombatDamageTick = _clock.CurrentTick;
        HealthComponent hp = _simulation.Entities.GetHealth(victim.Entity);
        float left = hp.Current - (hp.Max * share);
        if (left <= 0f)
        {
            // The rift's own pool: the member is laid down as a death in the rift is.
            if (!victim.IsDead)
            {
                this.DieInRiftLocked(victim);
            }

            return;
        }

        _simulation.Entities.SetHealth(victim.Entity, new HealthComponent(left, hp.Max));
        _simulation.MarkDirty(victim.Entity, EntityDirtyMask.Health);
    }

    // ADR-106 D5 volatile: noted here, applied by the step, never in the middle of the attack that killed it.
    public void OnRiftMonsterKilledLocked(Vector2 position)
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
    public void OnRiftMonsterHit(Entity attacker, float dealt)
    {
        if (!_isRiftWorld || dealt <= 0f ||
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
        RiftArenaLayout.TryGetRoom((int)MathF.Floor(position.X / _tileSize), (int)MathF.Floor(position.Y / _tileSize), out zone, out room);

    private void ClearRiftZoneLocked(int zone)
    {
        for (int room = 0; room < RiftArenaLayout.RoomsPerZone; room++)
        {
            (int x, int y) = RiftArenaLayout.GetOrigin(zone, room);
            _grounds.ClearSquare(x, y, RiftArenaLayout.RoomSize);
        }
    }

    private void StartRiftRoomLocked(RiftRun run, RiftTable table)
    {
        this.ClearRiftZoneLocked(run.Zone);
        RiftBandEntry band = table.GetBand(run.Tier);
        int level = RiftRules.LevelOf(run.Tier);
        bool boss = run.Room + 1 >= RiftRules.Rooms;
        DeterministicRandom random = _entropy.KeyAt(_clock.CurrentTick).CreateRandom(GameplayDomain.Rift, _clock.CurrentTick, ++_riftWaveOrdinal);
        int members = run.ActiveCount;

        int ordinal = 0;
        if (boss)
        {
            this.SpawnRiftMonsterLocked(run, ordinal++, band.Boss, level, MonsterRank.Boss, members, band.HealthScale);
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

        _grounds.BindSpawned();
        run.MonstersLeft = ordinal;
    }

    private void SpawnRiftMonsterLocked(RiftRun run, int ordinal, string monsterId, int level, MonsterRank rank, int members, float bandHealth = 1f)
    {
        (int x, int y) = RiftArenaLayout.GetSpawnTile(run.Zone, run.Room, ordinal);
        _grounds.SpawnMonster(
            monsterId,
            level,
            rank,
            new Vector2((x + 0.5f) * _tileSize, (y + 0.5f) * _tileSize),
            healthScale: bandHealth * RiftRules.HealthFor(members) * (run.Has(RiftModifier.Fortified) ? RiftRules.FortifiedHealth : 1f),
            damageScale: run.Has(RiftModifier.Frenzied) ? RiftRules.FrenziedDamage : 1f,
            speedScale: run.Has(RiftModifier.Swift) ? RiftRules.SwiftSpeed : 1f);
    }

    // ADR-106 D6: each member still in the run when the boss falls is paid, at most the day's limit. Those who are here
    // stay seated until the farewell is over.
    private void CompleteRiftLocked(RiftRun run, RiftTable table)
    {
        int secondsLeft = (int)(run.TicksLeft(_clock.CurrentTick) / _tickRate);
        long gold = table.GetGold(run.Tier, secondsLeft);
        int day = RiftRules.DayOf(_time.GetUtcNow());
        RiftLedger ledger = this.RiftLedger!;
        foreach (RiftMember member in run.Members)
        {
            if (member.IsGone)
            {
                continue;
            }

            if (member.ConnectionId == 0UL || !_players.TryGetByConnection(member.ConnectionId, out PlayerState? state))
            {
                // Inside the time to come back: the tier and the day's reward now, the gold when they are here again.
                ledger.Release(member.CharacterId);
                _grounds.RequestProgressSave();
                RiftClear away = ledger.RecordClear(member.CharacterId, run.Tier, day, table.DailyRewards);
                if (away.Paid)
                {
                    _payouts.Owe(member.CharacterId, gold);
                }

                _ = this.GiveItemsLocked(run, member, state: null, away);
                this.RemoveRiftMemberLocked(run, member, RiftEndReason.Completed);
                continue;
            }

            ledger.Release(member.CharacterId);
            _grounds.RequestProgressSave();
            _deeds.RecordQuestDeed(state, PlayerDeed.RiftTier, 0U, run.Tier);
            long paid = 0L;
            RiftClear clear = ledger.RecordClear(member.CharacterId, run.Tier, day, table.DailyRewards);
            if (!clear.Paid)
            {
                _notices.QueueSystemNoticeLocked(member.ConnectionId, Carbon.Contracts.Social.SystemNoticeKind.RiftRewardSpent, []);
            }
            else if (!WalletRoom.Fits(state, gold, 0L))
            {
                // ADR-120: with no room the gold waits, like that of an absent member.
                _payouts.Owe(member.CharacterId, gold);
            }
            else
            {
                _ = state.Wallet.TryCredit(CurrencyKind.Gold, gold, CurrencyReason.Rift, _clock.CurrentTick);
                paid = gold;
                _characters.MarkDirty(state, inventoryChanged: true);
                _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(member.ConnectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
            }

            (int shards, int scrolls, bool mailed) = this.GiveItemsLocked(run, member, state, clear);
            member.Reward = new RiftReward((int)Math.Min(paid, int.MaxValue), shards, scrolls, mailed);
        }
    }

    // ADR-120 D1, D2: the paid clear's shards, and the first clear's on top, the day's limit or not.
    private (int Shards, int Scrolls, bool Mailed) GiveItemsLocked(RiftRun run, RiftMember member, PlayerState? state, RiftClear clear)
    {
        if (clear.First)
        {
            _deeds.ReachCounter(member.CharacterId, AchievementCounter.RiftTier, (uint)run.Tier);
        }

        int shards = (clear.Paid ? RiftRules.ShardsFor(run.Tier) : 0) + (clear.First ? RiftRules.FirstClearShards : 0);
        int scrolls = clear.First ? RiftRules.FirstClearScrolls(run.Tier) : 0;
        bool mailed = _rewards.GiveLocked(state, member.ConnectionId, member.CharacterId, member.Name, shards, scrolls);
        return (shards, scrolls, mailed);
    }

    private void RemoveRiftMemberLocked(RiftRun run, RiftMember member, RiftEndReason reason, RiftReward reward = default)
    {
        member.IsGone = true;
        member.GoneReason = reason;
        this.QueueRiftEndLocked(run, member, reason, reward);
        if (member.ConnectionId != 0UL && _players.TryGetByConnection(member.ConnectionId, out PlayerState? state))
        {
            this.RestoreFromRiftLocked(state);
            _ = _grounds.SendOut(member.ConnectionId);
        }
    }

    private void EndRiftLocked(RiftRun run, RiftEndReason reason)
    {
        foreach (RiftMember member in run.Members)
        {
            if (!member.IsGone)
            {
                this.RemoveRiftMemberLocked(run, member, reason, member.Reward);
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
        ulong left = run.TicksLeft(_clock.CurrentTick);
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
            Room = (byte)(run.NamedRoom + 1),
            MonstersLeft = (byte)Math.Min(run.MonstersLeft, byte.MaxValue),
            SecondsLeft = (ushort)Math.Min((left + _tickRate - 1UL) / _tickRate, ushort.MaxValue),
            SelfIndex = (byte)self,
            MemberCount = (byte)run.Members.Length,
            DownMask = (byte)down,
            AwayMask = (byte)away,
            RespawnSeconds = respawn > _clock.CurrentTick ? (byte)Math.Min((respawn - _clock.CurrentTick + _tickRate - 1UL) / _tickRate, byte.MaxValue) : (byte)0,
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

    private void QueueRiftEndLocked(RiftRun run, RiftMember member, RiftEndReason reason, RiftReward reward)
    {
        if (member.ConnectionId != 0UL)
        {
            _outbound.Pending.RiftStatuses.Add((member.ConnectionId, this.RiftRunStatusLocked(run, Array.IndexOf(run.Members, member)) with
            {
                Phase = RiftPhase.Ended,
                EndReason = reason,
                Gold = reward.Gold,
                Shards = (byte)Math.Min(reward.Shards, byte.MaxValue),
                Scrolls = (byte)reward.Scrolls,
                ItemsMailed = reward.Mailed,
                RespawnSeconds = 0,
            }));
        }
    }

    public ISystemMail? Mail
    {
        get => _rewards.Mail;
        set => _rewards.Mail = value;
    }

    public void SaveRiftProgress() => _ = this.SaveRiftProgressAsync(System.Threading.CancellationToken.None);

    // The day's count and the best tier are stored before the wallet and the bag they paid into (the flush and the move
    // home both await this first), and before a reward letter is sent: a crash between the two loses that one reward,
    // never pays it twice.
    public async Task SaveRiftProgressAsync(System.Threading.CancellationToken ct)
    {
        if (this.RiftLedger is not { } ledger)
        {
            return;
        }

        if (ledger.HasUnsaved)
        {
            await ledger.SaveAsync(this.LogRiftStoreFailure, ct).ConfigureAwait(false);
        }

        await _rewards.SendAsync(ledger, this.LogRiftMailFailure, ct).ConfigureAwait(false);
    }

    private void LogRiftMailFailure(Exception ex) => _logger.StoreFailed(ex, "Rift reward mail");

    public void LogRiftStoreFailure(Exception ex) => _logger.StoreFailed(ex, "Rift progress");
}
