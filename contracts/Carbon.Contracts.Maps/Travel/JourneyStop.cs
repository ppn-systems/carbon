// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Travel;

/// <summary>Why a journey was broken or refused (ADR-187 D2, D3, D4).</summary>
public enum JourneyStop : byte
{
    /// <summary>Nothing stopped it.</summary>
    None = 0,

    /// <summary>The traveller fights.</summary>
    InCombat = 1,

    /// <summary>The wait between journeys by stone and scroll still runs.</summary>
    Weary = 2,

    /// <summary>The traveller moved.</summary>
    Moved = 3,

    /// <summary>A blow or damage reached the traveller.</summary>
    Struck = 4,

    /// <summary>The traveller attacked, cast, used an item or built.</summary>
    Acted = 5,

    /// <summary>The traveller got on a mount or a boat.</summary>
    Mounted = 6,

    /// <summary>A duel was accepted.</summary>
    Duel = 7,

    /// <summary>The traveller died.</summary>
    Died = 8,

    /// <summary>The stone, the balloon, the place or the scroll is gone.</summary>
    GoalGone = 9,

    /// <summary>A journey is already being prepared.</summary>
    Busy = 10,

    /// <summary>The traveller cannot set out now.</summary>
    Unavailable = 11,
}
