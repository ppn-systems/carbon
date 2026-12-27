// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>
/// Says which hits are seen as a swing of a pet, which nothing announces. A player's swing is announced by their act
/// (ADR-135) or cast, and a monster's by its attack phases.
/// </summary>
public static class PetSwingRules
{
    /// <summary>Tells whether a hit starts a swing of its attacker.</summary>
    /// <param name="attackerNetworkId">Who the hit names as attacker.</param>
    /// <param name="defenderNetworkId">Who the hit landed on.</param>
    /// <param name="statusEffectId">The effect that pulsed, or zero for a blow.</param>
    /// <param name="damage">Health taken.</param>
    /// <param name="isKilled">Whether the defender died.</param>
    /// <param name="attackerKind">What the attacker is.</param>
    public static bool StartsSwing(
        ulong attackerNetworkId,
        ulong defenderNetworkId,
        ushort statusEffectId,
        float damage,
        bool isKilled,
        EntityKind attackerKind) =>
        attackerKind == EntityKind.Pet &&
        statusEffectId == 0 &&
        attackerNetworkId != defenderNetworkId &&
        !(isKilled && damage <= 0f); // the notice of a death, not a blow
}
