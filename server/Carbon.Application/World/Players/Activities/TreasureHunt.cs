// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players.Activities;

/// <summary>A running hunt of an online character: the saved row, plus the dig and guards that are never saved.</summary>
internal sealed class TreasureHunt(TreasureHuntRecord record)
{
    public TreasureHuntRecord Record { get; } = record;

    /// <summary>Tick the running dig ends at; <c>0</c> when not digging.</summary>
    public ulong DigEndTick { get; set; }

    /// <summary>Where the running dig began and the digger's health: moving or losing it breaks the dig.</summary>
    public StandingStill Still;

    /// <summary>Living guards. Empty with <see cref="IsGuarded"/> set means they were all killed.</summary>
    public List<Entity> Guards { get; } = new(4);

    public bool IsGuarded { get; set; }

    /// <summary>Guarded and no guard left: the treasure is the hunter's.</summary>
    public bool IsWon => this.IsGuarded && this.Guards.Count == 0;

    /// <summary>What a hunter who is shown this hunt is told: its guards stand, a dig runs, or else its circle.</summary>
    public TreasureEvent Standing =>
        this.IsGuarded ? TreasureEvent.Guarded : this.DigEndTick != 0UL ? TreasureEvent.Digging : TreasureEvent.Circle;

    /// <summary>Tick the digger went beyond the leash; <c>0</c> while near.</summary>
    public ulong AwaySinceTick { get; set; }
}
