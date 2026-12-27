// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Config;

namespace Carbon.Progression.Characters;

/// <summary>Summed stat bonuses of the equipped armor and the held weapon (enhancement already applied).</summary>
/// <param name="MaxHealth">Bonus max health.</param>
/// <param name="MaxMana">Bonus max mana.</param>
/// <param name="Defense">Armor defense (also feeds magic resist through <see cref="ProgressionConfig.ArmorMagicResistFraction"/>).</param>
/// <param name="CritChance">Held weapon critical chance.</param>
/// <param name="AttackSpeed">Held weapon attack speed bonus (<c>items.json</c> <c>attackSpeedBonus</c>) plus enchant lines.</param>
/// <param name="MoveSpeed">Move speed added by enchant lines (ADR-052), as a fraction.</param>
public readonly record struct GearStatBonus(float MaxHealth, float MaxMana, float Defense, float CritChance, float AttackSpeed = 0f, float MoveSpeed = 0f)
{
    /// <summary>Gets the share of total max health added by set bonuses (ADR-087), as a fraction.</summary>
    public float MaxHealthBonus { get; init; }

    /// <summary>Gets the share of total max mana added by set bonuses, as a fraction.</summary>
    public float MaxManaBonus { get; init; }

    /// <summary>Gets the weapon and skill damage added by set bonuses, as a fraction.</summary>
    public float DamageBonus { get; init; }

    /// <summary>Gets the critical damage added by gems (ADR-198), as a fraction of a blow.</summary>
    public float CritDamage { get; init; }

    /// <summary>Gets the health regeneration added by gems (ADR-198), as a fraction.</summary>
    public float HealthRegenBonus { get; init; }
}
