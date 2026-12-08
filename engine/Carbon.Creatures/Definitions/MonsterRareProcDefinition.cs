// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Definitions;

/// <summary>
/// Optional per-species rare proc trait rolled when spawning an individual monster instance
/// (e.g. a few random slimes carry sticky goo that roots victims in place on hit).
/// </summary>
public sealed class MonsterRareProcDefinition
{
    /// <summary>Gets or sets the spawn probability in (0, 1] for an individual spawn to carry this trait.</summary>
    public float SpawnChance { get; set; }

    /// <summary>Gets or sets the status effect key from <c>status_effects.json</c> applied on hit.</summary>
    public string EffectKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the per-hit proc probability in (0, 1] when a carrying monster lands a hit.</summary>
    public float HitChance { get; set; } = 0.5f;

    /// <summary>Gets or sets the base effect level applied on proc.</summary>
    public byte Level { get; set; } = 1;
}
