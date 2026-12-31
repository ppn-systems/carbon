// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Abstractions.World.Sinks.Combat;

/// <summary>
/// Outbound sink for combat hits, skill cast VFX, and monster attack phases.
/// </summary>
public interface ICombatEventSink
{
    /// <summary>
    /// Broadcasts a combat hit to connections observing the combatants. A hit of a status effect pulse (ADR-029 D9) names
    /// the effect; <paramref name="statusEffectId"/> is 0 for a direct hit, and <paramref name="statusEffectLevel"/> is the
    /// pulsing effect's level (ADR-036; 0 for a direct hit).
    /// </summary>
    void SendCombatHitEvent(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong attackerNetworkId,
        ulong defenderNetworkId,
        float damage,
        float remainingHealth,
        bool isCritical,
        bool isKilled,
        ushort statusEffectId,
        byte statusEffectLevel);

    /// <summary>Broadcasts active ability cast VFX coordinates and rank tier (ADR-048) to AoI observers.</summary>
    void SendSkillCastEvent(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong casterNetworkId,
        byte abilitySlot,
        float aimX,
        float aimY,
        byte skillRank);

    /// <summary>Tells the connections that know a player what that player does (ADR-135).</summary>
    void SendPlayerActedEvent(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ulong networkId,
        PlayerAct act,
        ushort itemId,
        float aimX,
        float aimY);

    /// <summary>Broadcasts the start of a monster attack phase to AoI observers.</summary>
    void SendEntityAttackPhaseEvent(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot);
}
