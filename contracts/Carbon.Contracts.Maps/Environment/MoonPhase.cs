// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Environment;

/// <summary>
/// Eight-day lunar cycle phases controlling nocturnal ambient illumination and Blood Moon cadence (ADR-068).
/// </summary>
public enum MoonPhase : byte
{
    /// <summary>Full moon (100% lunar illumination; brightest night).</summary>
    FullMoon = 0,

    /// <summary>Waning gibbous moon (75% lunar illumination).</summary>
    WaningGibbous = 1,

    /// <summary>Last quarter half-moon (50% lunar illumination).</summary>
    LastQuarter = 2,

    /// <summary>Waning crescent moon (25% lunar illumination).</summary>
    WaningCrescent = 3,

    /// <summary>New moon (0% lunar illumination; darkest night).</summary>
    NewMoon = 4,

    /// <summary>Waxing crescent moon (25% lunar illumination).</summary>
    WaxingCrescent = 5,

    /// <summary>First quarter half-moon (50% lunar illumination).</summary>
    FirstQuarter = 6,

    /// <summary>Waxing gibbous moon (75% lunar illumination).</summary>
    WaxingGibbous = 7,
}
