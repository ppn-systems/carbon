// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Loot;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Host.Tests;

/// <summary>The ground loot of a bare simulation, wired as the world wires it.</summary>
internal sealed class GroundLootRig
{
    public GroundLootRig(
        WorldSimulation simulation, WorldTables tables, NetworkIds ids, IWorldClock clock, ChunkWorld2D? ground = null, Action<ulong>? onStackChanged = null)
    {
        this.Book = new GroundLootBook(simulation, clock, onStackChanged ?? (static _ => { }));
        this.Walkover = new GroundLootWalkover(this.Book, clock);
        this.Drops = new GroundLootService(
            simulation, tables, ids, clock, this.Book, this.Walkover, ground ?? new ChunkWorld2D(new ProceduralWorldGenerator(42UL), tileSize: 32f));
    }

    public GroundLootBook Book { get; }

    public GroundLootWalkover Walkover { get; }

    public GroundLootService Drops { get; }
}
