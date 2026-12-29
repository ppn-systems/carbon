// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Simulation.Fishing;

/// <summary>Where a contest stands after <see cref="Step"/> steps.</summary>
public record struct FishFightState
{
    /// <summary>Gets the steps taken.</summary>
    public int Step { get; set; }

    /// <summary>Gets the bottom of the zone.</summary>
    public int Zone { get; set; }

    /// <summary>Gets the zone's speed, upwards positive.</summary>
    public int Speed { get; set; }

    /// <summary>Gets where the mark is.</summary>
    public int Mark { get; set; }

    /// <summary>Gets the gauge.</summary>
    public int Gauge { get; set; }

    /// <summary>Gets the index of the running move.</summary>
    public int Move { get; set; }

    /// <summary>Gets the steps taken of the running move.</summary>
    public int MoveStep { get; set; }

    /// <summary>Gets where the mark stood when the running move began.</summary>
    public int MoveFrom { get; set; }

    /// <summary>Gets whether the zone has left the mark at least once.</summary>
    public bool HasSlipped { get; set; }

    /// <summary>Gets how the contest stands.</summary>
    public FishFightOutcome Outcome { get; set; }

    /// <summary>Gets whether the contest was won without the zone ever leaving the mark.</summary>
    public readonly bool IsPerfect => this.Outcome == FishFightOutcome.Landed && !this.HasSlipped;
}
