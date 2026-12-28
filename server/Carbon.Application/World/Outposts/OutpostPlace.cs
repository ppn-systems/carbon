// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Outposts;

/// <summary>One place a player has come near: its state, the garrison that is out and who has fought there.</summary>
internal sealed class OutpostPlace(OutpostSite site, Vector2 centre, OutpostState state)
{
    public OutpostSite Site { get; } = site;

    /// <summary>Gets the banner's centre in world units.</summary>
    public Vector2 Centre { get; } = centre;

    public OutpostState State { get; } = state;

    public List<Entity> Guards { get; } = [];

    /// <summary>Gets or sets the leader, <see cref="Entity.Null"/> when none is out.</summary>
    public Entity Leader { get; set; } = Entity.Null;

    /// <summary>Gets or sets whether the leader has yet to be given its name.</summary>
    public bool LeaderIsUnnamed { get; set; }

    /// <summary>Gets or sets when the fleeing guards of a fallen place are taken away.</summary>
    public ulong GoneAtTick { get; set; }

    /// <summary>Gets the characters who fought here since the garrison was last whole.</summary>
    public HashSet<System.Guid> Fighters { get; } = [];
}
