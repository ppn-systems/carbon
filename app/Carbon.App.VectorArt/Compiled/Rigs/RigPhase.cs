// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.App.VectorArt.Compiled.Rigs;

/// <summary>Which of its looks a rig wears right now.</summary>
public enum RigPhase : byte
{
    /// <summary>The rig as drawn.</summary>
    Calm = 0,

    /// <summary>The second phase: the <c>phase2</c> palette and tags.</summary>
    Second = 1,

    /// <summary>Enraged: the <c>rage</c> palette, the <c>phase2</c> and <c>rage</c> tags.</summary>
    Rage = 2,

    /// <summary>Dead: the <c>fallen</c> palette, so that what burned or glowed has gone out.</summary>
    Fallen = 3,

    /// <summary>Just struck, on a rig that is otherwise hard to see: the <c>struck</c> palette.</summary>
    Struck = 4,
}
