// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Statuses.Config;

/// <summary>The <c>status_effects.json</c> document.</summary>
public sealed class StatusEffectsDocument
{
    /// <summary>Gets the schema version (1).</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Gets the heavy-hit rule, or <see langword="null"/> for none.</summary>
    public HeavyHitRule? HeavyHit { get; set; }

    /// <summary>Gets the wake-up buff rule, or <see langword="null"/> for none.</summary>
    public RestedOnWakeRule? RestedOnWake { get; set; }

    /// <summary>Gets the shrine rule.</summary>
    public ShrineRule Shrines { get; set; } = new();

    /// <summary>Gets the effect definitions.</summary>
    public StatusEffectDefinition[] Effects { get; set; } = [];

    /// <summary>Gets the monster procs.</summary>
    public MonsterStatusProc[] MonsterProcs { get; set; } = [];

    /// <summary>Gets the proc level scaling, or <see langword="null"/> for none.</summary>
    public ProcLevelScaling? ProcLevelScaling { get; set; }
}
