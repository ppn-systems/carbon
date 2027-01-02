// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Monsters.Stalking;

/// <summary>What the one that follows is doing (ADR-231 D3 to D6).</summary>
internal enum HuntPhase : byte
{
    // Keeps beyond the edge of the light.
    Following = 0,

    // The carried light sinks, and it may come.
    Sinking = 1,

    // The sign and the leap.
    Leaping = 2,

    // It was struck and fights.
    Fighting = 3,

    // It runs to be gone.
    Leaving = 4,
}
