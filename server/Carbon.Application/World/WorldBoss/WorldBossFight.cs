// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.WorldBoss.Rewards;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Primitives.Time;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.WorldBoss;

/// <summary>
/// The turn of the event boss a world holds (ADR-102): its phase, the boss and what each fighter did. A world that is not
/// the Overworld holds no turn and answers no to everything. Call under the world lock.
/// </summary>
internal sealed class WorldBossFight(WorldSimulation simulation, IWorldClock clock, ushort tickRate, bool isAlone)
{
    private readonly Dictionary<Guid, BossContribution> _fighters = new(64);
    private ulong _phaseEndTick;

    public WorldBossPhase Phase { get; private set; }

    /// <summary>Gets whether the world is a singleplayer one, where the boss is weaker (ADR-201).</summary>
    public bool IsAlone { get; } = isAlone;

    /// <summary>
    /// Gets the last turn announced or skipped: the second its boss appears, scheduled or called, so it only rises and no two
    /// turns share a claim.
    /// </summary>
    public long Turn { get; private set; } = long.MinValue;

    public string Monster { get; private set; } = string.Empty;

    public ushort Archetype { get; private set; }

    public Vector2 Spot { get; private set; }

    public Entity Entity { get; private set; }

    /// <summary>Gets the network id of the running boss, or 0.</summary>
    public ulong NetworkId { get; private set; }

    public int Level { get; private set; }

    public float LairHealth { get; private set; }

    /// <summary>Gets the maximum last applied to the boss: the shares are measured against it, also after it is gone.</summary>
    public float MaxHealth { get; private set; }

    /// <summary>Gets whether the fight or the result has lasted its time.</summary>
    public bool IsPhaseOver => clock.CurrentTick >= _phaseEndTick;

    /// <summary>Gets what is left of the phase, in milliseconds.</summary>
    public uint PhaseLeftMs => this.IsPhaseOver ? 0U : (uint)((_phaseEndTick - clock.CurrentTick) * 1000UL / tickRate);

    /// <summary>Gets how many fighters have landed a blow.</summary>
    public int Joined
    {
        get
        {
            int joined = 0;
            foreach (KeyValuePair<Guid, BossContribution> fighter in _fighters)
            {
                joined += fighter.Value.Hits > 0 ? 1 : 0;
            }

            return joined;
        }
    }

    /// <summary>Reads the fighters and what each has done; only the fight writes them.</summary>
    public Dictionary<Guid, BossContribution>.Enumerator GetEnumerator() => _fighters.GetEnumerator();

    public bool IsEventBoss(Entity monster) => this.Entity.IsValid && monster == this.Entity;

    public bool IsBoss(ulong monsterNetworkId) =>
        this.Entity.IsValid && simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity found) && found == this.Entity;

    /// <summary>What one character has dealt the running boss.</summary>
    public BossContribution ShareOf(Guid characterId) => _fighters.GetValueOrDefault(characterId);

    /// <summary>A second more for a fighter who is near the boss.</summary>
    public void CountNear(Guid characterId) =>
        CollectionsMarshal.GetValueRefOrAddDefault(_fighters, characterId, out _).NearSeconds++;

    /// <summary>Keeps what a share of <paramref name="turn"/> paid; a claim of an earlier turn leaves the fight alone.</summary>
    public void NotePayout(long turn, Guid characterId, long gold, int items)
    {
        if (turn != this.Turn)
        {
            return;
        }

        ref BossContribution fighter = ref CollectionsMarshal.GetValueRefOrAddDefault(_fighters, characterId, out _);
        fighter.Gold = gold;
        fighter.Items = items;
    }

    /// <summary>Announces the boss that appears at <paramref name="appearUnix"/>; the fighters of the last one are forgotten.</summary>
    public void Announce(string monster, ushort archetype, Vector2 spot, long appearUnix)
    {
        this.Turn = appearUnix;
        this.Monster = monster;
        this.Archetype = archetype;
        this.Spot = spot;
        _fighters.Clear();
        this.Phase = WorldBossPhase.Announced;
    }

    /// <summary>Marks the turn of <paramref name="turn"/> as handled without a boss.</summary>
    public void Skip(long turn) => this.Turn = turn;

    public void Raise(Entity boss, int level, float lairHealth, float maxHealth, int seconds)
    {
        this.Entity = boss;
        this.Level = level;
        this.LairHealth = lairHealth;
        this.MaxHealth = maxHealth;
        this.NetworkId = 0UL;
        this.Phase = WorldBossPhase.Active;
        this.HoldPhaseFor(seconds);
    }

    /// <summary>Takes the network id once the replication has given one.</summary>
    public void Identify(ulong networkId) => this.NetworkId = networkId;

    public void Grow(float maxHealth) => this.MaxHealth = maxHealth;

    public void End(WorldBossPhase outcome, int resultSeconds)
    {
        this.Entity = Entity.Null;
        this.NetworkId = 0UL;
        this.Phase = outcome;
        this.HoldPhaseFor(resultSeconds);
    }

    /// <summary>Drops the turn's phase; a turn is never run twice.</summary>
    public void Clear() => this.Phase = WorldBossPhase.None;

    /// <summary>Takes a blow the boss rules count; true when nothing else is paid for it: it grants no experience of its own.</summary>
    public bool TryRecordBlowLocked(PlayerState attacker, ulong monsterNetworkId, float damage)
    {
        if (this.Phase != WorldBossPhase.Active || !this.IsBoss(monsterNetworkId))
        {
            return false;
        }

        ref BossContribution fighter = ref CollectionsMarshal.GetValueRefOrAddDefault(_fighters, attacker.SourceCharacter.Id, out _);
        fighter.Damage += damage;

        // A pet's bite is its owner's damage, but no blow of the owner's own (ADR-104 D3).
        fighter.Hits += attacker.Companion.Aim.IsBiting ? 0 : 1;
        return true;
    }

    // A pulse of an effect adds its damage and is no blow: it never counts toward the blows or the health scaling.
    public bool TryRecordPulseLocked(PlayerState caster, ulong monsterNetworkId, float damage)
    {
        if (this.Phase != WorldBossPhase.Active || !this.IsBoss(monsterNetworkId))
        {
            return false;
        }

        CollectionsMarshal.GetValueRefOrAddDefault(_fighters, caster.SourceCharacter.Id, out _).Damage += damage;
        return true;
    }

    private void HoldPhaseFor(int seconds) => _phaseEndTick = clock.CurrentTick + SimulationTicks.Whole((ulong)seconds, tickRate);
}
