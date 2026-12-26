// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>
/// Overworld Blood Moon event scheduling and empowerment settings (ADR-068).
/// </summary>
public sealed record BloodMoonConfig
{
    /// <summary>Gets the minimum calendar day number before natural Blood Moons can occur.</summary>
    [JsonInclude]
    public int MinDayNumber { get; internal set; } = 3;

    /// <summary>Gets the minimum lunar days between natural Blood Moons.</summary>
    [JsonInclude]
    public int CooldownDays { get; internal set; } = 3;

    /// <summary>Gets the maximum lunar days since the last Blood Moon before pity forces one.</summary>
    [JsonInclude]
    public int PityMaxDays { get; internal set; } = 12;

    /// <summary>Gets the Blood Moon roll chance on bright moon phases (Full Moon and gibbous phases).</summary>
    [JsonInclude]
    public float FullMoonChance { get; internal set; } = 0.35f;

    /// <summary>Gets the Blood Moon roll chance on darker moon phases.</summary>
    [JsonInclude]
    public float OtherMoonChance { get; internal set; } = 0.05f;

    /// <summary>Gets the health, damage, and armor multiplier during an active Blood Moon.</summary>
    [JsonInclude]
    public float StatMultiplier { get; internal set; } = 1.45f;

    /// <summary>Gets the monster movement speed multiplier during an active Blood Moon.</summary>
    [JsonInclude]
    public float MoveSpeedMultiplier { get; internal set; } = 1.08f;

    /// <summary>Gets the spawn cap and rate multiplier during an active Blood Moon.</summary>
    [JsonInclude]
    public float DensityMultiplier { get; internal set; } = 2.0f;

    /// <summary>Gets the elite variant upgrade chance during an active Blood Moon.</summary>
    [JsonInclude]
    public float EliteChance { get; internal set; } = 0.25f;

    /// <summary>Gets the additional aggro and leash multiplier applied on top of night tactics.</summary>
    [JsonInclude]
    public float AggroMultiplierBonus { get; internal set; } = 1.2f;

    /// <summary>Gets the kill experience multiplier replacing the normal night XP multiplier during Blood Moon.</summary>
    [JsonInclude]
    public float ExperienceMultiplier { get; internal set; } = 1.75f;

    /// <summary>Gets the extra loot rolls granted per Blood Moon kill.</summary>
    [JsonInclude]
    public int BonusLootRolls { get; internal set; } = 1;
}
