// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Compiled.Rigs;

namespace Carbon.Desktop.VectorArt.Animation;

/// <summary>What a rig's bones are posed from, for one draw of it.</summary>
/// <param name="Clip">The base clip; a rig without it plays <c>idle</c>.</param>
/// <param name="Time">Seconds, or normalized progress when <paramref name="IsNormalized"/>.</param>
/// <param name="IsNormalized">Whether the time is normalized.</param>
/// <param name="View">The way the rig is seen.</param>
/// <param name="Mirrored">Whether it is drawn mirrored, facing west.</param>
internal readonly record struct PoseMoment(string Clip, float Time, bool IsNormalized, RigView View, bool Mirrored)
{
    /// <summary>Gets the layers over the base clip.</summary>
    public RigPoseLayers Layers { get; init; }

    /// <summary>Gets the jump the rig is in.</summary>
    public JumpVisualState Jump { get; init; }

    /// <summary>Gets how far down, in design units, one art pixel of sinking is.</summary>
    public float PixelDesignUnits { get; init; }

    /// <summary>Gets the tilt of the whole rig about its foot, in radians.</summary>
    public float Tilt { get; init; }
}
