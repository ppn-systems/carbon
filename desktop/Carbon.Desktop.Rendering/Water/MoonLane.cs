// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>
/// The broken lane of the moon on the sea: runs of light three tiles wide, from the viewer towards the moon in the upper
/// left. A pure function of the step along it and the time.
/// </summary>
internal static class MoonLane
{
    public const float WidthTiles = 3f;

    /// <summary>World units between two rows of the lane.</summary>
    public const float Step = 7f;

    private const float Seconds = 1.4f;
    private static readonly Vector2 s_toMoon = Vector2.Normalize(new Vector2(-0.34f, -1f));

    /// <summary>Gets the run of row <paramref name="index"/> of a viewer's lane.</summary>
    /// <param name="viewer">Where the lane starts.</param>
    /// <param name="index">The row, counted from the viewer.</param>
    /// <param name="tileSize">World tile size.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="still">Reduced motion: the runs stand still at half strength.</param>
    public static (Vector2 At, int Length, float Strength) Run(Vector2 viewer, int index, float tileSize, float time, bool still)
    {
        // Rows are fixed in the world, so the lane slides over them as the viewer walks.
        int row = (int)MathF.Floor(viewer.Y / Step) - index;
        uint seed = WildGrid.Seed(row, 0, 0x4C414Eu);
        float y = row * Step;
        float along = (viewer.Y - y) / -s_toMoon.Y;
        float turn = still ? 0f : (time / Seconds) + AmbientAnimator.Hash01(seed, 1);
        int pass = (int)MathF.Floor(turn);
        uint passSeed = seed + ((uint)pass * 2654435761u);

        // More runs lie near the middle of the lane than at its sides.
        float side = AmbientAnimator.Hash01(passSeed, 2) + AmbientAnimator.Hash01(passSeed, 3) - 1f;
        float x = viewer.X + (s_toMoon.X * along) + (side * WidthTiles * 0.5f * tileSize);
        int length = 2 + (int)(AmbientAnimator.Hash01(passSeed, 4) * 4.999f);
        float strength = still ? 0.5f : MathF.Sin((turn - pass) * MathF.PI);
        return (new Vector2(x, y), length, AmbientAnimator.Hash01(passSeed, 5) < 0.3f ? 0f : strength);
    }
}
