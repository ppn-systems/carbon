// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>Which moment of the story of a cast is showing.</summary>
internal enum CastMoment
{
    /// <summary>Nothing of a cast shows.</summary>
    None,

    /// <summary>The rod goes back, whips forward and the float flies.</summary>
    Throw,

    /// <summary>The float lies on the water.</summary>
    Wait,

    /// <summary>The float twitches: the client's own picture, no sign of a bite.</summary>
    Nibble,

    /// <summary>A fish has the hook.</summary>
    Bite,

    /// <summary>The contest (ADR-208): the fish runs on a taut line.</summary>
    Fight,

    /// <summary>The fish is drawn in and leaps out of the water.</summary>
    Lift,

    /// <summary>The catch is held up.</summary>
    Hold,

    /// <summary>Reeled too early: the line comes in with a bare hook.</summary>
    Empty,

    /// <summary>The fish got away: the line snaps.</summary>
    Snap,

    /// <summary>The cast was called off: the slack line is wound in.</summary>
    CalledOff,
}
