// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Fighting;

/// <summary>Which way the attacks a fighter has ready ask it to move.</summary>
internal enum Footing : byte
{
    /// <summary>Nothing ready asks for a change of distance.</summary>
    Stay,

    /// <summary>A ready attack is out of reach.</summary>
    Closer,

    /// <summary>A ready attack needs more room, and none is out of reach.</summary>
    Farther,
}
