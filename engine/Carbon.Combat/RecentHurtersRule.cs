// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Components;

namespace Carbon.Combat;

/// <summary>How a monster remembers who hurt it.</summary>
public static class RecentHurtersRule
{
    /// <summary>
    /// The memory with <paramref name="hurter"/> as the latest. Each player is named once; a new one in a full memory
    /// pushes out the one who hurt the monster longest ago.
    /// </summary>
    public static RecentHurtersComponent Note(in RecentHurtersComponent hurters, Guid hurter) =>
        hurter == hurters.Latest ? hurters :
        hurter == hurters.Second ? new(hurter, hurters.Latest, hurters.Third, hurters.Fourth) :
        hurter == hurters.Third ? new(hurter, hurters.Latest, hurters.Second, hurters.Fourth) :
        new(hurter, hurters.Latest, hurters.Second, hurters.Third);
}
