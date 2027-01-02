// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Death;

/// <summary>
/// What killed a player (ADR-031), sent in <c>PlayerDiedEvent</c> so the client can name it from its own localization.
/// Wire values are stable: append new members, never renumber.
/// </summary>
public enum DeathCause : byte
{
    /// <summary>Unknown or unattributed.</summary>
    Unknown = 0,

    /// <summary>A monster; <c>KillerArchetypeId</c> names its <c>monsters.json</c> archetype.</summary>
    Monster = 1,

    /// <summary>Starvation or malnutrition (ADR-015).</summary>
    Starvation = 2,

    /// <summary>Drowning: out of oxygen under water (ADR-032).</summary>
    Drowning = 3,

    /// <summary>The blast of a charge they threw themself (ADR-228 D7).</summary>
    Explosion = 4,

    /// <summary>Lava of the underworld, or the fire it set (ADR-227 D8).</summary>
    Lava = 5,
}
