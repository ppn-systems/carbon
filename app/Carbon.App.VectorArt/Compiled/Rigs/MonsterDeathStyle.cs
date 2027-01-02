// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.App.VectorArt.Compiled.Rigs;

/// <summary>How a killed monster's body leaves the world (<c>deathStyle</c> in a monster rig; default <see cref="Collapse"/>).</summary>
public enum MonsterDeathStyle : byte
{
    /// <summary>Squashes down while tipping 25 degrees (the original death).</summary>
    Collapse = 0,

    /// <summary>Flattens and spreads into a puddle without tipping (oozes).</summary>
    Splat = 1,

    /// <summary>Thins and drifts upward while fading (spirits, jellies, moths).</summary>
    Dissolve = 2,

    /// <summary>Topples over onto its side, keeping its height (golems, giants, bosses).</summary>
    Topple = 3,

    /// <summary>Folds, lies flat and thin, and sinks into the ground as a shadow would; its eyes go out last (ADR-231).</summary>
    Shadow = 4,
}
