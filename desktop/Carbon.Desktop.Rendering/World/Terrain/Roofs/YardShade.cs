// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// How dark the yard is seen from inside a house: it falls away from the walls in steps of half a tile to one dim tone,
/// never to black.
/// </summary>
internal static class YardShade
{
    /// <summary>UI: the steps from the walls to the full tone.</summary>
    internal const int Steps = 3;

    /// <summary>UI: the alpha of each step's share, and so of the yard further out three times as much.</summary>
    internal const byte StepAlpha = 50;

    /// <summary>The alpha of a cell <paramref name="step"/> steps from the walls: 0 on the house itself.</summary>
    internal static byte AlphaAt(int step) => (byte)(StepAlpha * System.Math.Clamp(step, 0, Steps));
}
