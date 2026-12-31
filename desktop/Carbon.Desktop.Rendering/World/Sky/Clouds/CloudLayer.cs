// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>One depth of clouds below the islands.</summary>
/// <param name="Depth">0 far, 1 middle, 2 near.</param>
/// <param name="Width">Width of the grid one bank may stand in, in world units.</param>
/// <param name="Height">Height of that grid.</param>
/// <param name="Chance">How many grid cells in a hundred hold a bank; the rest is open sky.</param>
/// <param name="Parallax">How much of the camera's movement the layer follows: more is farther.</param>
/// <param name="Speed">How far the wind carries it a second, in world units.</param>
internal readonly record struct CloudLayer(int Depth, int Width, int Height, int Chance, float Parallax, float Speed)
{
    public static CloudLayer Far { get; } = new(0, 210, 150, 62, 0.90f, 2.2f);

    public static CloudLayer Middle { get; } = new(1, 430, 290, 56, 0.76f, 5.0f);

    public static CloudLayer Near { get; } = new(2, 760, 470, 52, 0.55f, 9.5f);
}
