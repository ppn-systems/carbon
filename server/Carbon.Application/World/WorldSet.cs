// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Maps.Worlds;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World;

/// <summary>The worlds of one server, built from the catalogue, with the one state they share.</summary>
internal sealed class WorldSet
{
    private WorldSet(List<AuthoritativeWorld> all, WorldTemplateCatalog catalog, AuthoritativeWorldDependencies first)
    {
        this.All = all;
        this.DefaultWorldId = catalog.StarterDefault.WorldId;
        this.Shared = first.Shared;
        this.Logger = first.Logger;
        this.Doors = first.Doors ?? new ShutdownDoors();
        this.ById = new(all.Count, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < all.Count; i++)
        {
            this.ById[all[i].WorldId] = all[i];
        }

        this.Portals = new(catalog.All.Count, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < catalog.All.Count; i++)
        {
            this.Portals[catalog.All[i].WorldId] = catalog.All[i].Portals;
        }
    }

    /// <summary>Gets every world, in the order of the catalogue.</summary>
    public List<AuthoritativeWorld> All { get; }

    public Dictionary<string, AuthoritativeWorld> ById { get; }

    public Dictionary<string, IReadOnlyList<WorldPortalLink>> Portals { get; }

    /// <summary>Gets the starter default world's id.</summary>
    public string DefaultWorldId { get; }

    public AuthoritativeWorld Default => this.ById[this.DefaultWorldId];

    public SharedWorldState Shared { get; }

    public ILogger? Logger { get; }

    public ShutdownDoors Doors { get; }

    /// <summary>Builds the worlds: the ground before the caverns under it, which take its cave entrances.</summary>
    public static WorldSet Build(WorldTemplateCatalog catalog, Func<WorldTemplate, AuthoritativeWorldDependencies> dependencyFactory)
    {
        AuthoritativeWorldDependencies[] dependencies = new AuthoritativeWorldDependencies[catalog.All.Count];
        AuthoritativeWorldDependencies? first = null;
        for (int i = 0; i < catalog.All.Count; i++)
        {
            WorldTemplate template = catalog.All[i];
            AuthoritativeWorldDependencies own = dependencyFactory(template) with
            {
                WorldId = template.WorldId,
                WorldKind = template.WorldKind,
                GeneratorKind = template.GeneratorKind,
                TileSize = template.TileSize,
                Frequency = template.Frequency,
            };
            dependencies[i] = first is null ? own : own with { Shared = first.Shared };
            first ??= dependencies[i];
        }

        if (first is null)
        {
            throw new ArgumentException("A directory needs at least one world.", nameof(catalog));
        }

        AuthoritativeWorld?[] worlds = new AuthoritativeWorld?[catalog.All.Count];
        for (int i = 0; i < catalog.All.Count; i++)
        {
            if (WorldTraits.GrowsCaverns(catalog.All[i].GeneratorKind))
            {
                continue;
            }

            AuthoritativeWorld world = new(dependencies[i]);
            worlds[i] = world;
            if (world.CaveResolver is { } resolver)
            {
                first.Shared.CaveEntrances.Offer(world.WorldSeed, world.Frequency, world.TileSize, resolver);
            }
        }

        List<AuthoritativeWorld> all = new(catalog.All.Count);
        for (int i = 0; i < catalog.All.Count; i++)
        {
            all.Add(worlds[i] ?? new AuthoritativeWorld(dependencies[i]));
        }

        return new WorldSet(all, catalog, first);
    }

    /// <summary>Gets one service of each world that <paramref name="takes"/> accepts, by world id.</summary>
    public Dictionary<string, TService> ByWorldId<TService>(Predicate<AuthoritativeWorld> takes, Func<AuthoritativeWorld, TService> service)
    {
        Dictionary<string, TService> services = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < this.All.Count; i++)
        {
            if (takes(this.All[i]))
            {
                services.Add(this.All[i].WorldId, service(this.All[i]));
            }
        }

        return services;
    }
}
