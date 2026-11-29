// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>
/// Easing of the segment that leaves a keyframe (<c>"ease"</c> on a <c>.cvg.json</c> track; default
/// <see cref="InOut"/>, the original smoothstep). Attack clips leave the cocked pose with <see cref="Out"/> so the strike
/// starts at full speed (<c>docs/art/combat-animation.md</c> §3.2).
/// </summary>
public enum KeyframeEase : byte
{
    /// <summary>Smoothstep: slow out, slow in.</summary>
    InOut = 0,

    /// <summary>Constant speed.</summary>
    Linear = 1,

    /// <summary>Cubic ease-in: starts slow, arrives fast.</summary>
    In = 2,

    /// <summary>Cubic ease-out: leaves fast, settles into the next key.</summary>
    Out = 3,
}
