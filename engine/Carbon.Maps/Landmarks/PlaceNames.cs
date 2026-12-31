// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Maps.Landmarks;

/// <summary>The places <c>/locate</c> finds: the points of interest, the lone places, the biomes and the cave portals.</summary>
public static class PlaceNames
{
    /// <summary>The way into a cavern.</summary>
    public const string CaveEntrance = nameof(StructureKind.CaveEntrance);

    /// <summary>The way out of a cavern.</summary>
    public const string CaveExit = nameof(StructureKind.CaveExit);

    /// <summary>Gets every name, sorted.</summary>
    public static IReadOnlyList<string> All { get; } = Build();

    private static string[] Build()
    {
        List<string> names = [CaveEntrance, CaveExit];
        foreach (PointOfInterestKind kind in Enum.GetValues<PointOfInterestKind>())
        {
            if (kind != PointOfInterestKind.None)
            {
                names.Add(kind.ToString());
            }
        }

        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            names.Add(biome.ToString());
        }

        foreach (PlaceKind kind in Enum.GetValues<PlaceKind>())
        {
            names.Add(kind.ToString());
        }

        names.Sort(StringComparer.OrdinalIgnoreCase);
        return [.. names];
    }
}
