// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Generators;
using Carbon.Maps.Underworld;

namespace Carbon.Maps.Tests;

/// <summary>The underworld of one seed, its shafts found in the real mines above it.</summary>
internal sealed class UnderworldRig
{
    public UnderworldRig(ulong seed)
    {
        ProceduralWorldGenerator surface = new(seed);
        this.Shafts = new DeepShaftResolver(
            surface.Caves, site => DeepShaftSurvey.Of(seed, in site, DeepShaftMine.TileSize, MineCatalog.Shipped));
        this.Cells = new UnderworldCellResolver(seed, this.Shafts);
        this.Lairs = new UnderworldLairs(seed, surface.Caves, this.Shafts, this.Cells);
        this.Ground = new UnderworldGround(seed, this.Cells, this.Lairs);
    }

    public DeepShaftResolver Shafts { get; }

    public UnderworldCellResolver Cells { get; }

    public UnderworldGround Ground { get; }

    public UnderworldLairs Lairs { get; }
}
