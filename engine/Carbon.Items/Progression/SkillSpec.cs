// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Progression;

/// <summary>
/// Rank-evaluated combat/resource specification for an active player skill.
/// </summary>
public readonly record struct SkillSpec(
    ushort SkillId,
    string DisplayName,
    float ManaCost,
    float StaminaCost,
    float CooldownSeconds,
    float Radius,
    float HalfAngleRad,
    float DamageMultiplier,
    float SelfHealRatio,
    float StaminaRestore);
