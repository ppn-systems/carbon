// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Modes;

/// <summary>What a change of the cheat lock or a requested mode does to a world.</summary>
public enum CreativeChangeKind : byte
{
    /// <summary>The request is against the lock: nothing changes.</summary>
    Forbidden = 0,

    /// <summary>There is nothing to change.</summary>
    Unchanged = 1,

    /// <summary>Every player is switched.</summary>
    Apply = 2,
}
