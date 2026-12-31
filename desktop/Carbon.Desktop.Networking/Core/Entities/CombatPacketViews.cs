// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.StatusEffects;

namespace Carbon.Desktop.Networking.Core.Entities;

/// <summary>Turns combat packets into the client-side events and entries the session hands to the presentation.</summary>
internal static class CombatPacketViews
{
    /// <summary>
    /// Gets whether the session flashes a hit's defender as soon as the hit arrives. The local player's own hits are left
    /// to the impact presentation, which flashes the target when the swing makes contact (docs/art/combat-animation.md §3.1).
    /// </summary>
    internal static bool FlashesDefenderOnArrival(ulong attackerNetworkId, ulong localNetworkId) => attackerNetworkId != localNetworkId;

    /// <summary>Gets the impact-presentation event for a <c>CombatHitEvent</c>, or <see langword="null"/> when it dealt no damage (a dodge or a heal).</summary>
    internal static StrikeImpactEvent? ToStrikeImpact(
        ulong attackerNetworkId,
        ulong defenderNetworkId,
        ulong localNetworkId,
        Vector2 worldPosition,
        float damage,
        float defenderMaxHealth,
        bool isCritical,
        bool isKilled) =>
        damage > 0f
            ? new StrikeImpactEvent(
                attackerNetworkId,
                defenderNetworkId,
                worldPosition,
                damage,
                defenderMaxHealth,
                isCritical,
                isKilled,
                attackerNetworkId == localNetworkId,
                defenderNetworkId == localNetworkId)
            : null;

    /// <summary>
    /// Converts a <c>StatusEffectsChangedEvent</c> into local entries (ADR-029 D9). A missing or zero level reads as I (ADR-036 D4).
    /// </summary>
    internal static LocalStatusEffect[] ToLocalStatusEffects(StatusEffectsChangedEvent pkt)
    {
        ReadOnlySpan<StatusEffectWire> rows = pkt.Effects.Span;
        LocalStatusEffect[] effects = new LocalStatusEffect[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            StatusEffectWire row = rows[i];
            effects[i] = new LocalStatusEffect(
                row.EffectId,
                row.Stacks,
                row.RemainingMs / 1000f,
                row.DurationMs / 1000f,
                row.Magnitude,
                row.SourceKind,
                row.SourceId,
                row.Level > 0 ? row.Level : (byte)1);
        }

        return effects;
    }
}
