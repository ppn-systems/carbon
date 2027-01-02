// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Rendering.World.Props;

/// <summary>How a prop that is gone leaves.</summary>
internal enum PropFallKind : byte
{
    /// <summary>A grown tree topples.</summary>
    Tree = 0,

    /// <summary>A young tree topples sooner.</summary>
    YoungTree = 1,

    /// <summary>A bush, cactus or mushroom is pressed flat.</summary>
    Pressed = 2,

    /// <summary>A rock or ore stands for a moment and breaks.</summary>
    Rock = 3,

    /// <summary>A great rock stands for a moment and comes apart in slabs (<see cref="GreatRockShatter"/>).</summary>
    Shatter = 4,
}
