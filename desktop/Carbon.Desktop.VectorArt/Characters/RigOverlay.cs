// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// Presentational overlays drawn on a monster rig by <see cref="VectorRigRenderer.DrawEntityRig"/>. They are painted
/// geometry on the rig only; they never add scene lights.
/// </summary>
[Flags]
public enum RigOverlay : byte
{
    /// <summary>No overlay.</summary>
    None = 0,

    /// <summary>Night empowerment: glowing eyes and a faint body aura.</summary>
    NightGlow = 1,

    /// <summary>Elite variant: a gold crown pip above the head.</summary>
    EliteCrown = 2,

    /// <summary>Enraged boss (<see cref="Carbon.Contracts.Entities.BossEnrage"/>): a pulsing crimson aura with flame tongues and rising embers.</summary>
    EnrageAura = 4,

    /// <summary>Boss phase 1 (above 70% health): a cold violet aura.</summary>
    BossPhaseOne = 8,

    /// <summary>Boss phase 2 (70% down to the enrage threshold): an amber aura.</summary>
    BossPhaseTwo = 16,

    /// <summary>Hostile monster: glowing eyes at any hour (the night overlay already adds them after dark).</summary>
    HostileEyes = 32,
}
