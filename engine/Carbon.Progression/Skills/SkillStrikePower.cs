// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Progression.Characters;

namespace Carbon.Progression.Skills;

/// <summary>
/// The power of a skill's blow: what the hand or the mind behind it gives, times the rank of the spell, and the chance
/// of a critical hit that its visual tier adds.
/// </summary>
public static class SkillStrikePower
{
    /// <summary>Gets the damage of one blow or arrow of the skill, before a critical hit.</summary>
    /// <param name="skill">The skill.</param>
    /// <param name="spec">The skill at the rank held.</param>
    /// <param name="weaponDamage">What the item in the hand hits for.</param>
    /// <param name="stats">The caster's stats.</param>
    public static float Damage(SkillDefinition skill, in SkillSpec spec, float weaponDamage, in DerivedCharacterStats stats)
    {
        ArgumentNullException.ThrowIfNull(skill);

        // An arcane spell takes the larger of the weapon and what the caster's mana carries.
        float power = skill.ScalingMode == SkillScalingMode.ArcaneSpell
            ? MathF.Max(weaponDamage, (20f + (stats.MaxMana * 0.22f)) * (1f + stats.DamageBonus)) * stats.SpellPowerMultiplier
            : weaponDamage * stats.AttackMultiplier;
        return power * spec.DamageMultiplier;
    }

    /// <summary>Gets the chance of a critical hit that the visual tier adds, on top of the cap.</summary>
    /// <param name="spec">The skill at the rank held.</param>
    public static float CritBonus(in SkillSpec spec) => spec.VisualTier >= 3 ? 0.20f : (spec.VisualTier == 2 ? 0.10f : 0f);
}
