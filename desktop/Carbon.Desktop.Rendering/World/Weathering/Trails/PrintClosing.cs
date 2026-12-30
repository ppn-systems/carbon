// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Weathering.Trails;

/// <summary>How long each ground takes to close a print.</summary>
internal static class PrintClosing
{
    private const float Snow = 25f;
    private const float Snowing = 8f;
    private const float Sand = 20f;
    private const float WetSand = 40f;
    private const float Mud = 40f;

    // Rain washes sand and mud smooth.
    private const float Washed = 10f;

    /// <summary>Gets the whole life of a print in <paramref name="soil"/>, in seconds.</summary>
    /// <param name="soil">The ground it lies in.</param>
    /// <param name="falling">Whether it rains, or snows where the snow lies.</param>
    /// <param name="wetSand">Whether the sand is still wet, and holds a print longer.</param>
    public static float Seconds(Soil soil, bool falling, bool wetSand) => soil switch
    {
        Soil.Sand => falling ? Washed : (wetSand ? WetSand : Sand),
        Soil.Mud => falling ? Washed : Mud,
        Soil.None or Soil.Snow or _ => falling ? Snowing : Snow,
    };
}
