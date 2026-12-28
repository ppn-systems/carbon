// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Days;

/// <summary>Where a player stands with sleeping until dawn (ADR-200 D5, D7).</summary>
public enum NightSleepState : byte
{
    /// <summary>Nothing to say: not in a bed, by day, or in a world where nobody sleeps a night away.</summary>
    None = 0,

    /// <summary>The night can be slept through.</summary>
    Offered = 1,

    /// <summary>Not while somebody else is in the world.</summary>
    OthersHere = 2,

    /// <summary>Not under a blood moon or its warning.</summary>
    BloodMoon = 3,

    /// <summary>Not while time stands still.</summary>
    TimeFrozen = 4,

    /// <summary>Not while something hunts the player.</summary>
    Hunted = 5,

    /// <summary>Falling asleep: the screen darkens.</summary>
    Dozing = 6,

    /// <summary>The night passed: the screen brightens on the morning.</summary>
    Morning = 7,

    /// <summary>The sleep was broken and no time passed.</summary>
    Broken = 8,
}
