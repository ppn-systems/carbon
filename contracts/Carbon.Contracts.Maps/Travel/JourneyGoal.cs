// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Travel;

/// <summary>Where a journey leads, for the words on the cast bar.</summary>
public enum JourneyGoal : byte
{
    /// <summary>Home by the scroll: the bed, a waystone or Skyhaven, chosen when the journey starts.</summary>
    Home = 0,

    /// <summary>A waystone, named by its destination id.</summary>
    Waystone = 1,

    /// <summary>The home bed.</summary>
    HomeBed = 2,

    /// <summary>Skyhaven.</summary>
    Skyhaven = 3,

    /// <summary>The land below, by the balloon of Skyhaven.</summary>
    Overworld = 4,
}
