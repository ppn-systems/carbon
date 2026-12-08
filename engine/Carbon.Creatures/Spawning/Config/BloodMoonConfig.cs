// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Spawning.Config;

/// <summary>
/// Overworld Blood Moon event scheduling and empowerment settings (ADR-068).
/// </summary>
public sealed class BloodMoonConfig
{
    /// <summary>Gets or sets the minimum calendar day number before natural Blood Moons can occur.</summary>
    public int MinDayNumber { get; set; } = 3;

    /// <summary>Gets or sets the minimum lunar days between natural Blood Moons.</summary>
    public int CooldownDays { get; set; } = 3;

    /// <summary>Gets or sets the maximum lunar days since the last Blood Moon before pity forces one.</summary>
    public int PityMaxDays { get; set; } = 12;

    /// <summary>Gets or sets the Blood Moon roll chance on bright moon phases (Full Moon and gibbous phases).</summary>
    public float FullMoonChance { get; set; } = 0.35f;

    /// <summary>Gets or sets the Blood Moon roll chance on darker moon phases.</summary>
    public float OtherMoonChance { get; set; } = 0.05f;

    /// <summary>Gets or sets the health, damage, and armor multiplier during an active Blood Moon.</summary>
    public float StatMultiplier { get; set; } = 1.45f;

    /// <summary>Gets or sets the monster movement speed multiplier during an active Blood Moon.</summary>
    public float MoveSpeedMultiplier { get; set; } = 1.08f;

    /// <summary>Gets or sets the spawn cap and rate multiplier during an active Blood Moon.</summary>
    public float DensityMultiplier { get; set; } = 2.0f;

    /// <summary>Gets or sets the elite variant upgrade chance during an active Blood Moon.</summary>
    public float EliteChance { get; set; } = 0.25f;

    /// <summary>Gets or sets the additional aggro and leash multiplier applied on top of night tactics.</summary>
    public float AggroMultiplierBonus { get; set; } = 1.2f;

    /// <summary>Gets or sets the kill experience multiplier replacing the normal night XP multiplier during Blood Moon.</summary>
    public float ExperienceMultiplier { get; set; } = 1.75f;

    /// <summary>Gets or sets the extra loot rolls granted per Blood Moon kill.</summary>
    public int BonusLootRolls { get; set; } = 1;
}
