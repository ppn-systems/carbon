// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Abstractions.World.Exploration;

/// <summary>A sign of the underworld: something heard or seen that is not there (prompt 477).</summary>
public enum SignKind : byte
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Steps that go on a moment after the hero stops.</summary>
    Steps,

    /// <summary>A stone that falls behind.</summary>
    Stone,

    /// <summary>Something heavy that drags far off.</summary>
    Drag,

    /// <summary>A breath.</summary>
    Breath,

    /// <summary>A knock from inside the rock.</summary>
    Knock,

    /// <summary>A whisper without words.</summary>
    Whisper,

    /// <summary>Every bed and all music stop for some seconds.</summary>
    Hush,

    /// <summary>A pair of eyes at the edge of the light.</summary>
    Eyes,

    /// <summary>A shape that passes behind the edge of the light.</summary>
    Shape,

    /// <summary>The carried light sinks low for a breath.</summary>
    LanternSinks,

    /// <summary>Glowcap Forest: the glowing caps go dark one after another.</summary>
    GlowcapsDark,

    /// <summary>Sunless Shore: a ring spreads on still water.</summary>
    Ripple,

    /// <summary>Crystal Forest: the reflection in a crystal turns a moment too late.</summary>
    LateReflection,

    /// <summary>Sea of Fire: a groan under the crust.</summary>
    Groan,
}
