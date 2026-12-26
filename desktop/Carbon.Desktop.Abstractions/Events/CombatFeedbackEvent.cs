// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Abstractions.Events;

/// <summary>
/// Ephemeral floating combat or resource-gain feedback emitted by a client world session for HUD/VFX rendering.
/// </summary>
/// <param name="WorldPosition">Anchor position in world coordinates.</param>
/// <param name="Amount">Numeric magnitude (damage, healing, or loot count).</param>
/// <param name="IsCritical">Whether the combat hit was critical.</param>
/// <param name="IsHeal">Whether this event represents a heal or helpful status gain.</param>
/// <param name="Label">Optional preformatted override label (e.g., <c>+3 Wood Log</c>).</param>
/// <param name="StatusEffectId">Status effect whose pulse dealt the damage (ADR-029), 0 for a direct hit; tints the number.</param>
/// <param name="IsLocalVictim">Whether the local player took this damage.</param>
/// <param name="StatusEffectLevel">Level of the pulsing effect (ADR-036 D4), 0 for a direct hit; level II and up adds its numeral.</param>
/// <param name="IsExperience">Whether this feedback represents an experience gain popup.</param>
/// <param name="TargetNetworkId">Who was hit, so quick hits on one target add up; 0 when unknown.</param>
/// <param name="AttackerNetworkId">Who struck; 0 when nobody did or it is unknown.</param>
/// <param name="IsLocalAttacker">Whether the local player dealt this damage.</param>
public readonly record struct CombatFeedbackEvent(
    Vector2 WorldPosition,
    float Amount,
    bool IsCritical,
    bool IsHeal,
    string? Label = null,
    ushort StatusEffectId = 0,
    bool IsLocalVictim = false,
    byte StatusEffectLevel = 0,
    bool IsExperience = false,
    ulong TargetNetworkId = 0UL,
    ulong AttackerNetworkId = 0UL,
    bool IsLocalAttacker = false);
