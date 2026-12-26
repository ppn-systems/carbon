// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Creatures.Definitions;

/// <summary>
/// Optional per-species rare proc trait rolled when spawning an individual monster instance
/// (e.g. a few random slimes carry sticky goo that roots victims in place on hit).
/// </summary>
public sealed class MonsterRareProcDefinition
{
    /// <summary>Gets the spawn probability in (0, 1] for an individual spawn to carry this trait.</summary>
    public float SpawnChance { get; init; }

    /// <summary>Gets the status effect key from <c>status_effects.json</c> applied on hit.</summary>
    [JsonInclude]
    public string EffectKey { get; internal set; } = string.Empty;

    /// <summary>Gets the per-hit proc probability in (0, 1] when a carrying monster lands a hit.</summary>
    [JsonInclude]
    public float HitChance { get; internal set; } = 0.5f;

    /// <summary>Gets the base effect level applied on proc.</summary>
    [JsonInclude]
    public byte Level { get; internal set; } = 1;
}
