// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Progression.Config;

/// <summary>Hard caps applied after base, level, attribute and gear contributions are summed.</summary>
public sealed class StatCapsConfig
{
    /// <summary>Gets the total critical chance cap (weapon included).</summary>
    [JsonInclude]
    public float CritChance { get; internal set; } = 0.5f;

    /// <summary>Gets the critical damage multiplier cap.</summary>
    [JsonInclude]
    public float CritDamage { get; internal set; } = 2.5f;

    /// <summary>Gets the attack speed multiplier cap.</summary>
    [JsonInclude]
    public float AttackSpeed { get; internal set; } = 1.5f;

    /// <summary>Gets the movement speed multiplier cap.</summary>
    [JsonInclude]
    public float MoveSpeed { get; internal set; } = 1.25f;
}
