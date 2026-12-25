// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Entities;

namespace Carbon.Abstractions.World.Sinks;

/// <summary>
/// Outbound sink for combat hits, skill cast VFX, and monster attack phases.
/// </summary>
public interface ICombatEventSink
{
    /// <summary>Broadcasts a combat damage event to connections observing the combatants.</summary>
    void SendCombatHit(ReadOnlySpan<ulong> recipientConnectionIds, ulong attackerNetworkId, ulong defenderNetworkId, float damage, float remainingHealth, bool isCritical, bool isKilled);

    /// <summary>
    /// Broadcasts a combat hit caused by a status effect pulse (ADR-029 D9); <paramref name="statusEffectId"/> is 0 for a
    /// direct hit, and <paramref name="statusEffectLevel"/> is the pulsing effect's level (ADR-036; 0 for a direct hit). Sinks that do not tint damage numbers fall back to <see cref="SendCombatHit(ReadOnlySpan{ulong}, ulong, ulong, float, float, bool, bool)"/>.
    /// </summary>
    void SendCombatHit(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong attackerNetworkId,
        ulong defenderNetworkId,
        float damage,
        float remainingHealth,
        bool isCritical,
        bool isKilled,
        ushort statusEffectId,
        byte statusEffectLevel) =>
        this.SendCombatHit(recipientConnectionIds, attackerNetworkId, defenderNetworkId, damage, remainingHealth, isCritical, isKilled);

    /// <summary>Broadcasts active ability cast VFX coordinates to AoI observers.</summary>
    void SendSkillCastBroadcast(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong casterNetworkId,
        byte abilitySlot,
        float aimX,
        float aimY);

    /// <summary>Broadcasts active ability cast VFX coordinates and rank tier (ADR-048) to AoI observers.</summary>
    void SendSkillCastBroadcast(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong casterNetworkId,
        byte abilitySlot,
        float aimX,
        float aimY,
        byte skillRank) =>
        this.SendSkillCastBroadcast(recipientConnectionIds, casterNetworkId, abilitySlot, aimX, aimY);

    /// <summary>Tells the connections that know a player what that player does (ADR-135).</summary>
    void SendPlayerActed(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong networkId,
        PlayerAct act,
        ushort itemId,
        float aimX,
        float aimY);

    /// <summary>Broadcasts the start of a monster attack phase to AoI observers.</summary>
    void SendEntityAttackPhase(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot);
}
