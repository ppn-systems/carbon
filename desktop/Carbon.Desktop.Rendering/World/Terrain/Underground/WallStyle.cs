// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Caverns.Kinds;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>How the face of a wall is built and what it is made of.</summary>
/// <param name="Cut">Courses of cut stone; otherwise large broken blocks.</param>
/// <param name="Crest">The lit crest.</param>
/// <param name="CrestShade">The cell under the crest.</param>
/// <param name="Block">One stone of the face.</param>
/// <param name="BlockDeep">The other.</param>
/// <param name="BlockLit">The lit upper edge of a stone.</param>
/// <param name="Seam">Between the stones.</param>
/// <param name="Foot">The dark foot.</param>
internal readonly record struct WallStyle(
    bool Cut, ColorRgba Crest, ColorRgba CrestShade, ColorRgba Block, ColorRgba BlockDeep, ColorRgba BlockLit, ColorRgba Seam,
    ColorRgba Foot)
{
    /// <summary>Gets the rough rock of a cave of a kind of mine.</summary>
    public static WallStyle Rough(MineKind mine) => MineLooks.Of(mine).Wall;

    /// <summary>Gets the cut stone of an arena and of the crypt, which takes a shade of its mine.</summary>
    public static WallStyle Ashlar(MineKind mine) => MineStones.Tint(
        new WallStyle(
            true, new(0xA9, 0xAE, 0xC6), new(0x7A, 0x7F, 0x9A), new(0x5A, 0x5E, 0x75), new(0x52, 0x55, 0x6B),
            new(0x72, 0x77, 0x90), new(0x2C, 0x2E, 0x42), new(0x1C, 0x1D, 0x2D)),
        mine);
}
