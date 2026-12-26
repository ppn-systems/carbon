// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>
/// A world boss and its lairs (ADR-032 D15, ADR-048), <c>spawning.json → bossLairs / landBossLairs</c>.
/// Durations are in simulation ticks and distances in world units (32 per tile).
/// </summary>
public sealed record BossLairConfig
{
    /// <summary>Gets the boss monster id (a <c>monsters.json</c> entry with <c>isBoss</c>).</summary>
    [JsonInclude]
    public string Monster { get; internal set; } = string.Empty;

    /// <summary>Gets optional biome names where land boss lairs may anchor (empty for abyss sea lairs).</summary>
    [JsonInclude]
    public IReadOnlyList<string> Biomes { get; internal set; } = [];

    /// <summary>Gets the chance, 0..1, that a lair cell with open abyss holds a lair.</summary>
    public float LairChance { get; init; }

    /// <summary>Gets how close to its lair a player must come for the boss to rise.</summary>
    public float ActivationRadius { get; init; }

    /// <summary>Gets the ticks between the boss's death and its next rise.</summary>
    public uint RespawnTicks { get; init; }

    /// <summary>Gets the ticks with no player within <see cref="ActivationRadius"/> after which the boss sinks back (full health).</summary>
    public uint IdleDespawnTicks { get; init; }

    /// <summary>Gets the ticks a fight keeps the boss from sinking back, counted from its last blow or wound.</summary>
    public uint CombatGraceTicks { get; init; }
}
