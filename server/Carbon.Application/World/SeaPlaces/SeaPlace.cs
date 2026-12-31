// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.SeaPlaces;

/// <summary>What the world remembers of a wreck or a temple while it runs: how many guards are left and who is out.</summary>
internal sealed class SeaPlace(SeaSites sites, PlaceSite site, Vector2 centre)
{
    public SeaSites Sites { get; } = sites;

    public PlaceSite Site { get; } = site;

    public Vector2 Centre { get; } = centre;

    /// <summary>Gets or sets the guards still to beat; 0 when no watch is set.</summary>
    public int Left { get; set; }

    /// <summary>Gets or sets whether the champion is one of them.</summary>
    public bool ChampionLeft { get; set; }

    /// <summary>Gets the guards out in the world.</summary>
    public List<Entity> Guards { get; } = new(SeaPlacePlan.Posts);

    public Entity Champion { get; set; } = Entity.Null;
}
