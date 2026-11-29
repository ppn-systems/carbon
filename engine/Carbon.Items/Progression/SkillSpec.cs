// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;

namespace Carbon.Items.Progression;

/// <summary>
/// Rank-evaluated combat/resource/visual specification for an active player skill (ADR-048).
/// Higher ranks boost damage/healing, expand AoE radius or projectile count, and advance <see cref="VisualTier"/> (<c>1..3</c>).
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
    float StaminaRestore,
    byte VisualTier = 1,
    byte ProjectileCount = 0,
    float CastRange = 0f,
    byte ProcLevel = 1,
    VfxClipId PrimaryVfx = VfxClipId.None,
    VfxClipId AccentVfx = VfxClipId.None);
