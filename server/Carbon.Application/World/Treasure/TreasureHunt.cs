// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Treasure;

/// <summary>A running hunt of an online character: the saved row, plus the dig and guards that are never saved.</summary>
internal sealed class TreasureHunt(TreasureHuntRecord record)
{
    public TreasureHuntRecord Record { get; } = record;

    /// <summary>Tick the running dig ends at; <c>0</c> when not digging.</summary>
    public ulong DigEndTick { get; set; }

    public Vector2 DigOrigin { get; set; }

    public float DigHealth { get; set; }

    /// <summary>Living guards. Empty with <see cref="IsGuarded"/> set means they were all killed.</summary>
    public List<Entity> Guards { get; } = new(4);

    public bool IsGuarded { get; set; }

    /// <summary>Tick the digger went beyond the leash; <c>0</c> while near.</summary>
    public ulong AwaySinceTick { get; set; }
}
