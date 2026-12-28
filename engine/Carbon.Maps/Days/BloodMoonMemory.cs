// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Environment;

namespace Carbon.Maps.Days;

/// <summary>What a world remembers of its blood moons and what of one is going on. A day is a lunar day index.</summary>
/// <param name="EvaluatedDay">The last lunar day the schedule was rolled for, or -1.</param>
/// <param name="ScheduledDay">The lunar day a blood moon is due, or -1.</param>
/// <param name="LastDay">The lunar day of the last blood moon, or -1.</param>
/// <param name="IsCalled">Whether an operator's warning holds until night.</param>
/// <param name="Event">The night event of this moment.</param>
/// <param name="Phase">How far that event is.</param>
public readonly record struct BloodMoonMemory(
    int EvaluatedDay, int ScheduledDay, int LastDay, bool IsCalled, NightEventKind Event, NightEventPhase Phase);
