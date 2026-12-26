// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Creatures.Scaling;

/// <summary>
/// Per-stat level scaling curves.
/// </summary>
public sealed record StatCurvesConfig
{
    /// <summary>Gets the health curve.</summary>
    [JsonInclude]
    public StatCurve Hp { get; internal set; } = new();

    /// <summary>Gets the damage curve.</summary>
    [JsonInclude]
    public StatCurve Damage { get; internal set; } = new();

    /// <summary>Gets the armor curve.</summary>
    [JsonInclude]
    public StatCurve Armor { get; internal set; } = new();

    /// <summary>Gets the movement speed curve.</summary>
    [JsonInclude]
    public StatCurve Speed { get; internal set; } = new();
}
