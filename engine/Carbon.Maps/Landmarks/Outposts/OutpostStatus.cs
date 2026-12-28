// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>Whether a place is held (ADR-205 D8).</summary>
public enum OutpostStatus : byte
{
    /// <summary>Its leader lives; the banner cannot be harmed.</summary>
    Held = 0,

    /// <summary>Its leader is dead; the banner can be brought down.</summary>
    Leaderless = 1,

    /// <summary>Its banner has fallen. Nothing changes it again.</summary>
    Freed = 2,
}
