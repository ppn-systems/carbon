// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Progression.Config;

namespace Carbon.Items.Progression;

/// <summary>Summed stat bonuses of the equipped armor and the held weapon (enhancement already applied).</summary>
/// <param name="MaxHealth">Bonus max health.</param>
/// <param name="MaxMana">Bonus max mana.</param>
/// <param name="Defense">Armor defense (also feeds magic resist through <see cref="ProgressionConfig.ArmorMagicResistFraction"/>).</param>
/// <param name="CritChance">Held weapon critical chance.</param>
/// <param name="AttackSpeed">Held weapon attack speed bonus (<c>items.json</c> <c>attackSpeedBonus</c>) plus enchant lines.</param>
/// <param name="MoveSpeed">Move speed added by enchant lines (ADR-052), as a fraction.</param>
public readonly record struct GearStatBonus(float MaxHealth, float MaxMana, float Defense, float CritChance, float AttackSpeed = 0f, float MoveSpeed = 0f);
