// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities;

namespace Carbon.Items.Progression.Skills;

/// <summary>
/// Rank-evaluated percentage combat/resource/visual specification for an active player skill (ADR-048).
/// Damage, healing, stamina recovery, and resource costs scale proportionally (%) with character power and max pools.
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
    VfxClipId AccentVfx = VfxClipId.None,
    float ManaCostPercent = 0f,
    float StaminaCostPercent = 0f,
    float StaminaRestoreRatio = 0f,
    float CastLockSeconds = 0.50f)
{
    /// <summary>Computes percentage-scaled mana cost against <paramref name="maxMana"/> (with minimum floor <see cref="ManaCost"/>).</summary>
    public float ComputeManaCost(float maxMana) =>
        this.ManaCostPercent > 0f ? MathF.Max(this.ManaCost, MathF.Round(maxMana * this.ManaCostPercent)) : this.ManaCost;

    /// <summary>Computes percentage-scaled stamina cost against <paramref name="maxStamina"/> (with minimum floor <see cref="StaminaCost"/>).</summary>
    public float ComputeStaminaCost(float maxStamina) =>
        this.StaminaCostPercent > 0f ? MathF.Max(this.StaminaCost, MathF.Round(maxStamina * this.StaminaCostPercent)) : this.StaminaCost;

    /// <summary>Computes percentage-scaled stamina restoration against <paramref name="maxStamina"/>.</summary>
    public float ComputeStaminaRestore(float maxStamina) =>
        this.StaminaRestoreRatio > 0f ? MathF.Max(this.StaminaRestore, maxStamina * this.StaminaRestoreRatio) : this.StaminaRestore;

    /// <summary>Gets whether the skill is off cooldown/action-lock and the player has enough mana and stamina.</summary>
    public bool IsReady(float cooldownRemaining, float gcdRemaining, float currentMana, float maxMana, float currentStamina, float maxStamina) =>
        cooldownRemaining <= 0.02f &&
        gcdRemaining <= 0.02f &&
        currentMana >= this.ComputeManaCost(maxMana) &&
        currentStamina >= this.ComputeStaminaCost(maxStamina);
}
