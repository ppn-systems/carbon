// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.World;

/// <summary>
/// Outbound sink for combat hits, status effects, skill cast VFX, and monster attack phases.
/// </summary>
public interface ICombatAndStatusSink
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

    /// <summary>
    /// Sends the owner's full list of active status effects (ADR-029 D9). Sent only when the list changed, never per tick.
    /// </summary>
    void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries);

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

    /// <summary>Broadcasts the start of a monster attack phase to AoI observers.</summary>
    void SendEntityAttackPhase(ReadOnlySpan<ulong> recipientConnectionIds, in AttackPhaseSnapshot snapshot);
}
