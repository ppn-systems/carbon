// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Progression.Skills;

/// <summary>School/branch grouping for race skill books and UI filtering (ADR-048).</summary>
public enum SkillSchool : byte
{
    /// <summary>Close-quarters melee cleaves, slams, and dashes.</summary>
    Melee = 0,

    /// <summary>Bow and ranged projectile volleys.</summary>
    Ranged = 1,

    /// <summary>Arcane, fire, and lightning spellcraft.</summary>
    Magic = 2,

    /// <summary>Self-restoration, cleansing, and defensive/haste auras.</summary>
    Survival = 3,
}
