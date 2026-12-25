// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;

namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>Says which hits of somebody else are seen as a swing of theirs: a strike that nothing announced before.</summary>
public static class SwingRules
{
    /// <summary>Longest a shot that was seen to leave takes to land; no shipped bow, staff or volley flies longer.</summary>
    public const float ShotFlightSeconds = 1f;

    /// <summary>Tells whether a hit starts a swing of its attacker.</summary>
    /// <param name="attackerNetworkId">Who the hit names as attacker.</param>
    /// <param name="defenderNetworkId">Who the hit landed on.</param>
    /// <param name="statusEffectId">The effect that pulsed, or zero for a blow.</param>
    /// <param name="damage">Health taken.</param>
    /// <param name="isKilled">Whether the defender died.</param>
    /// <param name="attackerKind">What the attacker is; a monster announces every attack by its phases.</param>
    /// <param name="castLandingSeconds">Seconds in which hits of an announced cast of the attacker still land.</param>
    public static bool StartsSwing(
        ulong attackerNetworkId,
        ulong defenderNetworkId,
        ushort statusEffectId,
        float damage,
        bool isKilled,
        EntityKind attackerKind,
        float castLandingSeconds) =>
        statusEffectId == 0 &&
        attackerNetworkId != defenderNetworkId &&
        !(isKilled && damage <= 0f) && // the notice of a death, not a blow
        attackerKind != EntityKind.Monster &&
        castLandingSeconds <= 0f;
}
