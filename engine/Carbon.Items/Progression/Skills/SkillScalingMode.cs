// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Progression.Skills;

/// <summary>Stat scaling source determining base ability potency.</summary>
public enum SkillScalingMode : byte
{
    /// <summary>Scales from active melee weapon strike + Power multiplier.</summary>
    PhysicalWeapon = 0,

    /// <summary>Scales from caster Wisdom &amp; spell focus without requiring a heavy melee weapon.</summary>
    ArcaneSpell = 1,

    /// <summary>Scales from caster maximum health &amp; stamina.</summary>
    VitalMaxHealth = 2,
}
