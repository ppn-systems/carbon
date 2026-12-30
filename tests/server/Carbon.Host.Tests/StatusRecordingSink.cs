// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>Records status effect syncs, tinted combat hits and the owner's position (ADR-029 tests).</summary>
internal sealed class StatusRecordingSink : TestSinks
{
    public List<(ulong ConnectionId, GuildWarStatusSnapshot Status)> GuildWarStatuses { get; } = [];

    public override void SendGuildWarChangedEvent(ulong connectionId, in GuildWarStatusSnapshot status) =>
        this.GuildWarStatuses.Add((connectionId, status));

    public List<(ulong ConnectionId, StatusEffectEntry[] Entries)> StatusSyncs { get; } = [];

    public List<(ulong[] Recipients, ulong DefenderNetworkId, float Damage, float RemainingHealth, ushort StatusEffectId, byte StatusEffectLevel)> CombatHits { get; } = [];

    public Dictionary<ulong, Vector2> SelfPositions { get; } = [];

    public List<(ulong ConnectionId, PlayerOxygenSnapshot Oxygen)> OxygenSyncs { get; } = [];

    public List<(ulong ConnectionId, PlayerDeathSnapshot Death)> Deaths { get; } = [];

    public override void SendPlayerOxygen(ulong connectionId, in PlayerOxygenSnapshot oxygen) =>
        this.OxygenSyncs.Add((connectionId, oxygen));

    public override void SendPlayerDiedEvent(ulong connectionId, in PlayerDeathSnapshot death) =>
        this.Deaths.Add((connectionId, death));

    public override void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries) =>
        this.StatusSyncs.Add((connectionId, entries.ToArray()));

    public override void SendCombatHitEvent(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong attackerNetworkId,
        ulong defenderNetworkId,
        float damage,
        float remainingHealth,
        bool isCritical,
        bool isKilled,
        ushort statusEffectId,
        byte statusEffectLevel) =>
        this.CombatHits.Add((recipientConnectionIds.ToArray(), defenderNetworkId, damage, remainingHealth, statusEffectId, statusEffectLevel));

    public override void SendEntityDeltaBatchEvent(ulong connectionId, ulong serverTick, uint lastProcessedClientTick, float selfX, float selfY, ReadOnlySpan<EntityDeltaEntry> entries) =>
        this.SelfPositions[connectionId] = new Vector2(selfX, selfY);

    public Dictionary<ulong, PlayerStatsSnapshot> LastStats { get; } = [];

    public Dictionary<ulong, CooldownEntry[]> LastCooldowns { get; } = [];

    public override void SendPlayerStatsChangedEvent(ulong connectionId, in PlayerStatsSnapshot snapshot, ReadOnlySpan<CooldownEntry> cooldowns = default)
    {
        this.LastStats[connectionId] = snapshot;
        this.LastCooldowns[connectionId] = cooldowns.ToArray();
    }

    public List<(ulong ConnectionId, DefenceSnapshot Status)> DefenceStatuses { get; } = [];

    public override void SendDefenceChangedEvent(ulong connectionId, in DefenceSnapshot status) => this.DefenceStatuses.Add((connectionId, status));

    public Carbon.Abstractions.World.Codex.WorldCodexOutcome? LastCodexStatus { get; private set; }

    public override void SendCodexStatus(ulong connectionId, in Carbon.Abstractions.World.Codex.WorldCodexOutcome snapshot) =>
        this.LastCodexStatus = snapshot;
}
