// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Compiled.Rigs;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// The line where a hull meets the water: the near edge of the hull's outline in each view, one column of art pixels at a
/// time, a dark row with a row of foam under it, both broken. A pure function of the view, the column and the time.
/// </summary>
internal static class HullWaterline
{
    private const float DriftCells = 5f;

    // Where the hull's side turns into its near end, as a share of the half beam.
    private const float Shoulder = 0.72f;

    /// <summary>
    /// Gets how far below the hull's point the line lies at <paramref name="x"/> from the middle, in world units: a
    /// round belly seen from the side, the V of a bow coming on and the flat of a stern going away.
    /// </summary>
    /// <param name="view">The view of the hull.</param>
    /// <param name="x">The distance from the middle of the hull.</param>
    /// <param name="across">Half the width of the line.</param>
    /// <param name="along">The half depth of the belly seen from the side; the length of the hull seen from an end.</param>
    public static float Height(RigView view, float x, float across, float along)
    {
        float t = MathF.Min(1f, MathF.Abs(x) / across);
        if (view == RigView.Side)
        {
            return along * MathF.Sqrt(MathF.Max(0f, 1f - (t * t * t * t)));
        }

        float shoulder = MathF.Max(0f, t - Shoulder) / (1f - Shoulder);
        return view == RigView.Front
            ? along * (0.42f - (0.21f * MathF.Min(t, Shoulder) / Shoulder) - (0.23f * shoulder))
            : along * (0.40f - (0.36f * shoulder));
    }

    /// <summary>Gets whether the dark row has a cell in this column.</summary>
    public static bool Shaded(int column) => Scramble(column / 6) % 7 != 0;

    /// <summary>Gets whether the foam row has a cell in this column; its gaps creep along the hull.</summary>
    public static bool Foams(int column, float time, bool still) =>
        Scramble((column + (still ? 0 : (int)(time * DriftCells))) / 3) % 5 < 3;

    private static uint Scramble(int value) => ((uint)value * 2654435761u) >> 24;
}
