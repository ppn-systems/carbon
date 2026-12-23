// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Sets;

/// <summary>The stat a set bonus raises (ADR-087 D2), in percent. The names are the <c>item_sets.json</c> <c>stat</c> values.</summary>
public enum ItemSetStat : byte
{
    /// <summary>Invalid.</summary>
    None = 0,

    /// <summary>Faster stamina regeneration.</summary>
    StaminaRegenPercent,

    /// <summary>Faster movement.</summary>
    MoveSpeedPercent,

    /// <summary>More armor from the worn armor and accessories.</summary>
    ArmorPercent,

    /// <summary>More max health.</summary>
    MaxHealthPercent,

    /// <summary>More max mana.</summary>
    MaxManaPercent,

    /// <summary>Critical chance, in percent points.</summary>
    CritChancePercent,

    /// <summary>Share of a melee hit reflected to the attacker.</summary>
    ThornsPercent,

    /// <summary>More weapon and skill damage.</summary>
    DamagePercent,

    /// <summary>Faster attacks.</summary>
    AttackSpeedPercent,
}
