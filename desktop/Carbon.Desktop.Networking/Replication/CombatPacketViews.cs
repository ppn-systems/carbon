// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Contracts.Entities.Vitals.S2C;

namespace Carbon.Desktop.Networking.Replication;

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
        ReadOnlySpan<ushort> effectIds = pkt.EffectIds.Span;
        ReadOnlySpan<byte> stacks = pkt.Stacks.Span;
        ReadOnlySpan<uint> remainingMs = pkt.RemainingMs.Span;
        ReadOnlySpan<uint> durationMs = pkt.DurationMs.Span;
        ReadOnlySpan<float> magnitudes = pkt.Magnitudes.Span;
        ReadOnlySpan<byte> sourceKinds = pkt.SourceKinds.Span;
        ReadOnlySpan<ushort> sourceIds = pkt.SourceIds.Span;
        ReadOnlySpan<byte> levels = pkt.Levels.Span;

        int count = Math.Min(
            effectIds.Length,
            Math.Min(Math.Min(stacks.Length, remainingMs.Length), Math.Min(Math.Min(durationMs.Length, magnitudes.Length), Math.Min(sourceKinds.Length, sourceIds.Length))));
        LocalStatusEffect[] effects = new LocalStatusEffect[count];
        for (int i = 0; i < count; i++)
        {
            effects[i] = new LocalStatusEffect(
                effectIds[i],
                stacks[i],
                remainingMs[i] / 1000f,
                durationMs[i] / 1000f,
                magnitudes[i],
                sourceKinds[i],
                sourceIds[i],
                i < levels.Length && levels[i] > 0 ? levels[i] : (byte)1);
        }

        return effects;
    }
}
