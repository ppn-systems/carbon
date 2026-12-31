// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

/// <summary>
/// How dark the yard is seen from inside a house: one dim tone, never black, taken at once from the walls. The half tile
/// next to the house is a touch lighter, too little to show as a frame.
/// </summary>
internal static class YardShade
{
    /// <summary>UI: the steps from the walls to the full tone.</summary>
    internal const int Steps = 2;

    /// <summary>UI: the alpha of the yard.</summary>
    internal const byte Alpha = 150;

    /// <summary>UI: the alpha of the half tile next to the walls, under a tenth lighter than the yard.</summary>
    internal const byte NearAlpha = 142;

    /// <summary>The alpha of a cell <paramref name="step"/> steps from the walls: 0 on the house itself.</summary>
    internal static byte AlphaAt(int step) => step <= 0 ? (byte)0 : step < Steps ? NearAlpha : Alpha;
}
