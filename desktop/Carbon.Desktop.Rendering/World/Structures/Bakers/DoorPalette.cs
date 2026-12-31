// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Structures.Bakers;

/// <summary>The colours of one door material.</summary>
internal readonly record struct DoorPalette(
    ColorRgba Jamb,
    ColorRgba JambHi,
    ColorRgba Panel,
    ColorRgba PanelDark,
    ColorRgba Strap,
    ColorRgba Handle,
    ColorRgba Sill)
{
    /// <summary>Gets the palette of a door; wood for every other kind.</summary>
    public static DoorPalette For(StructureKind type)
    {
        if (type == StructureKind.StoneDoor)
        {
            return new DoorPalette(
                new ColorRgba(62, 67, 77, 255),
                new ColorRgba(128, 136, 150, 255),
                new ColorRgba(109, 116, 128, 255),
                new ColorRgba(75, 81, 92, 255),
                new ColorRgba(51, 65, 85, 255),
                new ColorRgba(217, 119, 6, 255),
                new ColorRgba(110, 114, 122, 165));
        }

        if (type == StructureKind.MetalDoor)
        {
            return new DoorPalette(
                new ColorRgba(55, 65, 81, 255),
                new ColorRgba(156, 163, 175, 255),
                new ColorRgba(107, 114, 128, 255),
                new ColorRgba(68, 76, 90, 255),
                new ColorRgba(31, 41, 55, 255),
                new ColorRgba(251, 191, 36, 255),
                new ColorRgba(75, 85, 99, 170));
        }

        return new DoorPalette(
            new ColorRgba(74, 80, 88, 255),
            new ColorRgba(130, 138, 148, 255),
            new ColorRgba(138, 94, 59, 255),
            new ColorRgba(96, 62, 34, 255),
            new ColorRgba(55, 65, 81, 255),
            new ColorRgba(234, 179, 8, 255),
            new ColorRgba(120, 114, 102, 160));
    }
}
