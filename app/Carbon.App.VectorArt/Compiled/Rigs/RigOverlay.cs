// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.VectorArt.Rendering;

namespace Carbon.App.VectorArt.Compiled.Rigs;

/// <summary>
/// Presentational overlays on a monster rig drawn by <see cref="VectorRigRenderer.DrawEntityRig"/>. They are painted
/// geometry and palette swaps on the rig only; they never add scene lights.
/// </summary>
[Flags]
public enum RigOverlay : ushort
{
    /// <summary>No overlay.</summary>
    None = 0,

    /// <summary>Night empowerment: glowing eyes and a faint body aura.</summary>
    NightGlow = 1,

    /// <summary>A gold crown above the head (elite ranks, elite rigs and bosses).</summary>
    EliteCrown = 2,

    /// <summary>Enraged (<see cref="Carbon.Contracts.Entities.Attacks.BossEnrage"/>): the rage palette and tags, and flames at the feet.</summary>
    Rage = 4,

    /// <summary>Boss phase 2 (70% down to the enrage threshold): the phase 2 palette and tags.</summary>
    BossPhaseTwo = 8,

    /// <summary>Hostile monster: glowing eyes at any hour (the night overlay already adds them after dark).</summary>
    HostileEyes = 16,

    /// <summary>Veteran rank: the outline takes the veteran colour.</summary>
    Veteran = 32,

    /// <summary>Elite rank: the outline takes the elite colour.</summary>
    Elite = 64,

    /// <summary>Champion rank: the outline colour and two horns.</summary>
    Champion = 128,

    /// <summary>Mythic rank: the outline colour and a ring of shards.</summary>
    Mythic = 256,

    /// <summary>Reduced motion or reduced flashes: flames, shards and the crown stand still.</summary>
    Still = 512,

    /// <summary>A corpse: it keeps its palette and shapes, and nothing burns.</summary>
    Fallen = 1024,

    /// <summary>After dark: a person's rig wears its night dress (a lantern taken in the hand).</summary>
    AfterDark = 2048,

    /// <summary>Struck a moment ago: the rig wears its <c>struck</c> palette, when it declares one.</summary>
    Struck = 4096,
}
