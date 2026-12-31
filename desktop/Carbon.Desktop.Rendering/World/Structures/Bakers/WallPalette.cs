// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Structures.Bakers;

/// <summary>The colours of one wall material.</summary>
internal readonly record struct WallPalette(
    ColorRgba Top,
    ColorRgba TopAlt,
    ColorRgba Front,
    ColorRgba FrontDark,
    ColorRgba Trim,
    ColorRgba Hi)
{
    /// <summary>Gets the palette of a wall; wood for every other kind.</summary>
    public static WallPalette For(StructureKind type)
    {
        if (type == StructureKind.StoneWall)
        {
            return new WallPalette(
                new ColorRgba(138, 144, 153, 255),
                new ColorRgba(158, 165, 177, 255),
                new ColorRgba(92, 97, 107, 255),
                new ColorRgba(63, 68, 78, 255),
                new ColorRgba(52, 56, 65, 255),
                new ColorRgba(255, 255, 255, 92));
        }

        if (type == StructureKind.SandstoneWall)
        {
            return new WallPalette(
                new ColorRgba(216, 180, 126, 255),
                new ColorRgba(232, 201, 149, 255),
                new ColorRgba(184, 136, 80, 255),
                new ColorRgba(140, 100, 54, 255),
                new ColorRgba(134, 98, 56, 255),
                new ColorRgba(255, 246, 224, 96));
        }

        if (type == StructureKind.MetalWall)
        {
            return new WallPalette(
                new ColorRgba(106, 114, 128, 255),
                new ColorRgba(126, 136, 150, 255),
                new ColorRgba(55, 65, 81, 255),
                new ColorRgba(31, 41, 55, 255),
                new ColorRgba(38, 46, 58, 255),
                new ColorRgba(218, 226, 238, 185));
        }

        return new WallPalette(
            new ColorRgba(155, 115, 73, 255),
            new ColorRgba(126, 91, 54, 255),
            new ColorRgba(95, 70, 45, 255),
            new ColorRgba(68, 48, 29, 255),
            new ColorRgba(76, 54, 32, 255),
            new ColorRgba(255, 238, 210, 88));
    }
}
