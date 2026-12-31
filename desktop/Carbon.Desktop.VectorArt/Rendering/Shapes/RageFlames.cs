// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Compiled.Rigs;

namespace Carbon.Desktop.VectorArt.Rendering.Shapes;

/// <summary>Layout of the flames at the feet of an enraged rig: three clusters of tongues, in three frames.</summary>
internal static class RageFlames
{
    internal const int Count = 10;
    internal const int Frames = 3;
    internal const float FrameSeconds = 0.09f;

    /// <summary>Gets whether flames burn: in a rage, not on the Low preset and not on a corpse.</summary>
    internal static bool Burns(RigOverlay overlays, bool lowDetail) =>
        !lowDetail && (overlays & (RigOverlay.Rage | RigOverlay.Fallen)) == RigOverlay.Rage;

    /// <summary>Gets the frame shown at <paramref name="time"/>; held on the first when still.</summary>
    internal static int FrameAt(float time, bool still) => still ? 0 : (int)(time / FrameSeconds) % Frames;

    /// <summary>Gets tongue <paramref name="index"/> (0 to <see cref="Count"/> - 1) of <paramref name="frame"/>.</summary>
    internal static FlameTongue Tongue(int index, int frame)
    {
        // Four tongues on each side and two in the middle, the taller ones inside their cluster.
        (int cluster, int offset, int width, int height) = index switch
        {
            0 => (-1, -6, 3, 3),
            1 => (-1, -4, 4, 5),
            2 => (-1, -1, 4, 6),
            3 => (-1, 2, 3, 3),
            4 => (0, -3, 3, 4),
            5 => (0, 0, 4, 3),
            6 => (1, -5, 3, 3),
            7 => (1, -3, 4, 6),
            8 => (1, 0, 4, 5),
            _ => (1, 3, 3, 3),
        };
        int flicker = (((index * 2) + frame) % Frames) - 1;
        return new FlameTongue(cluster, offset, width, Math.Clamp(height + flicker, 2, 6));
    }

    /// <summary>Gets the width of the row <paramref name="row"/> above the ground: wide at the foot, 1 at the tip.</summary>
    internal static int RowWidth(in FlameTongue tongue, int row) =>
        row >= tongue.Height - 1 ? 1 : Math.Max(1, tongue.Width - (row * tongue.Width / tongue.Height));
}
