// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Arenas;

/// <summary>How a segment of a duel's ring looks in one frame.</summary>
internal enum RingGlow : byte
{
    /// <summary>Not drawn yet, or broken into dust.</summary>
    Gone,

    /// <summary>The calm line.</summary>
    Calm,

    /// <summary>A fighter is close to it.</summary>
    Near,

    /// <summary>A fighter is past it.</summary>
    Burning,
}
