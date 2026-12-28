// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Days;

/// <summary>What surrounds a player of a singleplayer world who may want to sleep the night through (ADR-200 D5).</summary>
/// <param name="LiesInBed">Whether the player lies in an intact bed.</param>
/// <param name="Hour">The hour of the world.</param>
/// <param name="IsAlone">Whether nobody else is in the host.</param>
/// <param name="IsBloodMoon">Whether a blood moon is warned of or running.</param>
/// <param name="IsTimeFrozen">Whether the hour stands still.</param>
/// <param name="IsHunted">Whether a monster is after the player.</param>
public readonly record struct SleepCircumstances(
    bool LiesInBed, float Hour, bool IsAlone, bool IsBloodMoon, bool IsTimeFrozen, bool IsHunted);
