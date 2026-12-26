// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Hosting;

namespace Carbon.Host.Composition;

/// <summary>The feature ports of the worlds, one each: what a handler class takes instead of the worlds.</summary>
internal sealed class WorldPorts(WorldDirectory worlds)
{
    public IConnectionPort<IWorldFishingService> Fishing { get; } = Port<IWorldFishingService>(worlds, static world => world.FishingRequests);

    public IConnectionPort<IWorldTreasureService> Treasure { get; } = Port<IWorldTreasureService>(worlds, static world => world.TreasureRequests);

    private static ConnectionPort<TPort> Port<TPort>(WorldDirectory worlds, Func<WorldFeatures, TPort> select)
        where TPort : class => new(worlds.Sessions, select);
}
