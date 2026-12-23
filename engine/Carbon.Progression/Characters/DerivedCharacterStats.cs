// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Progression.Characters;

/// <summary>
/// Computed player combat and resource attributes combining character level progression with equipped gear.
/// </summary>
/// <param name="MaxHealth">Max health.</param>
/// <param name="MaxMana">Max mana.</param>
/// <param name="MaxStamina">Max stamina.</param>
/// <param name="Defense">Physical defense rating.</param>
/// <param name="AttackMultiplier">Physical attack multiplier.</param>
/// <param name="MoveSpeedMultiplier">Movement speed multiplier (capped).</param>
/// <param name="SpellPowerMultiplier">Magic attack multiplier.</param>
/// <param name="MagicResist">Magic resist rating.</param>
/// <param name="CritChance">Critical chance including the held weapon (capped).</param>
/// <param name="CritDamage">Critical damage multiplier (capped).</param>
/// <param name="AttackSpeedMultiplier">Attack speed multiplier (capped); divides the attack cooldown.</param>
/// <param name="Evasion">Evasion rating; the dodge chance depends on the attacker's level.</param>
/// <param name="HealthRegenPerSecond">Out-of-combat health regeneration per second.</param>
/// <param name="ManaRegenPerSecond">Mana regeneration per second.</param>
/// <param name="DamageBonus">Weapon and skill damage added by set bonuses (ADR-087), as a fraction; adds to the weapon's damage enchant.</param>
public readonly record struct DerivedCharacterStats(
    float MaxHealth,
    float MaxMana,
    float MaxStamina,
    float Defense,
    float AttackMultiplier,
    float MoveSpeedMultiplier,
    float SpellPowerMultiplier = 1f,
    float MagicResist = 0f,
    float CritChance = 0f,
    float CritDamage = 1.5f,
    float AttackSpeedMultiplier = 1f,
    float Evasion = 0f,
    float HealthRegenPerSecond = 3f,
    float ManaRegenPerSecond = 6f,
    float DamageBonus = 0f);
