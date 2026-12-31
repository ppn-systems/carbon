// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Animation.Compiled;

/// <summary>What a phased boss looks like right now.</summary>
public enum RigPhase : byte
{
    /// <summary>The rig as drawn.</summary>
    Calm = 0,

    /// <summary>The second phase: the <c>phase2</c> palette and tags.</summary>
    Second = 1,

    /// <summary>Enraged: the <c>rage</c> palette, the <c>phase2</c> and <c>rage</c> tags.</summary>
    Rage = 2,
}
