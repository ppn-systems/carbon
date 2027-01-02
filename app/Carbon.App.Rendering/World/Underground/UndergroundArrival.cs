// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Common.Mines;

namespace Carbon.App.Rendering.World.Underground;

/// <summary>How long the hero has been where they are: it starts anew on coming under the ground, on climbing between
/// a cave and the underworld, and in every new rift room.</summary>
internal sealed class UndergroundArrival
{
    private int _where;

    /// <summary>Gets the place the hero stands in.</summary>
    public UndergroundSpot Spot { get; private set; }

    /// <summary>Gets the seconds since they came here.</summary>
    public float Age { get; private set; }

    /// <summary>Moves on by one frame.</summary>
    public void Advance(in UndergroundSpot spot, float dt)
    {
        int where = spot.Place switch
        {
            UndergroundPlace.None => 0,
            UndergroundPlace.RiftRoom => 1 + spot.Room,
            UndergroundPlace.Deep => -1,
            UndergroundPlace.Cave or UndergroundPlace.Crypt or UndergroundPlace.TowerArena or _ => 1,
        };
        this.Spot = spot;
        if (where != _where)
        {
            _where = where;
            this.Age = 0f;
        }
        else
        {
            this.Age += dt;
        }
    }
}
