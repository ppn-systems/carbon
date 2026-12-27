// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Pets;

/// <summary>The one small trick of a pet species (ADR-104 D4). None of them raises the owner's numbers.</summary>
public enum PetTrait : byte
{
    /// <summary>No trait.</summary>
    None = 0,

    /// <summary>Picks up the owner's own loot within four tiles.</summary>
    Fetch = 1,

    /// <summary>Points out a monster coming close.</summary>
    Warn = 2,

    /// <summary>Glows in the dark.</summary>
    Glow = 3,

    /// <summary>Its bites slow the target.</summary>
    Slow = 4,

    /// <summary>Draws the target's attention for a moment.</summary>
    Distract = 5,

    /// <summary>Points at the nearest ore.</summary>
    Prospect = 6,
}
