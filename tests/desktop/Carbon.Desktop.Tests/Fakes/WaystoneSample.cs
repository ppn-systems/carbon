// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>A waystone list of any length, for the stone at tile 12, 12.</summary>
internal static class WaystoneSample
{
    public static ListWaystonesReply List(int count) => new()
    {
        Status = OpStatus.Ok,
        TileX = 12,
        TileY = 12,
        Destinations =
        [
            .. Enumerable.Range(1, count).Select(i => new WaystoneWire
            {
                Id = (ulong)i,
                Name = $"Stone {i}",
                Kind = WaystoneDestinationKind.Waystone,
                WorldId = "overworld",
                TileX = i * 12,
                TileY = 12,
                Biome = (byte)BiomeKind.LushPlains,
            }),
        ],
    };
}
