// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Props;

/// <summary>What the ground answers for a tree put into it, under the regrowth rules in force. Call under the world lock.</summary>
internal sealed class TreeGround(ChunkWorld2D chunkWorld, WorldTables tables, IWorldClock clock, ushort tickRate)
{
    /// <summary>Plants a sapling of the tile's tree when the ground takes one.</summary>
    public PlantOutcome TryPlant(int tileX, int tileY, out MapProp planted) =>
        chunkWorld.PropEdits.Trees.TryPlantTree(tileX, tileY, tables.PropRegrowth, clock.CurrentTick, tickRate, out planted);

    /// <summary>Puts the tree on the tile at a growth stage it does not grow on from by itself.</summary>
    public bool TryHoldAt(int tileX, int tileY, MapPropKind type, TreeGrowthStage stage) =>
        chunkWorld.PropEdits.Trees.TrySetTreeStageAt(tileX, tileY, stage, tables.PropRegrowth.Trees.StateOf(type, stage), 0UL, out _);
}
