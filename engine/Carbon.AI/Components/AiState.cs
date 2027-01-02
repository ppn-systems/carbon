// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.AI.Components;

/// <summary>
/// Finite-state machine states for autonomous NPC / creature behavior.
/// </summary>
public enum AiState : byte
{
    /// <summary>Standing idle near home position scanning for targets.</summary>
    Idle = 0,

    /// <summary>Patrolling around home anchor.</summary>
    Patrol = 1,

    /// <summary>Pursuing an active target.</summary>
    Chase = 2,

    /// <summary>In melee/attack range executing cooldown-gated attacks.</summary>
    Attack = 3,

    /// <summary>Leashed back to home anchor after leaving tether radius or losing target.</summary>
    ReturnHome = 4,

    /// <summary>Running away from the current target at low health (see <see cref="AiTacticsComponent.FleeHealthFraction"/>).</summary>
    Flee = 5,

    /// <summary>Just born in sight (ADR-134): stands, takes note of who strikes or calls it and starts no attack.</summary>
    Arriving = 6,

    /// <summary>
    /// Lies hidden where it was born (ADR-227 D10) until someone comes near or strikes it, then shows itself for
    /// <see cref="AiTacticsComponent.EmergeTicks"/> ticks before it does anything else.
    /// </summary>
    Hidden = 7,

    /// <summary>
    /// Follows one player from beyond the light and waits (ADR-231). A <see cref="StalkComponent"/> says how near it may
    /// come; who gets a follower, and when it strikes, is decided outside the mind.
    /// </summary>
    Stalk = 8
}
