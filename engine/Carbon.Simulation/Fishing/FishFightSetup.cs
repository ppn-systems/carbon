// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Simulation.Fishing;

/// <summary>
/// The start of one contest (ADR-208): everything <see cref="FishFightRule"/> reads. The server builds it and sends it
/// whole, so it says nothing of which fish is on the line. Lengths are in <see cref="FishFightRule.Track"/> units, the
/// gauge in <see cref="FishFightRule.Full"/> units and every rate is per step.
/// </summary>
public sealed record FishFightSetup
{
    /// <summary>Gets the height of the zone the player drives.</summary>
    public required int ZoneSize { get; init; }

    /// <summary>Gets where the mark starts; inside the zone, which starts at the bottom.</summary>
    public required int MarkStart { get; init; }

    /// <summary>Gets what the gauge starts with.</summary>
    public required int GaugeStart { get; init; }

    /// <summary>Gets what the gauge gains in a step in which the zone covers the mark.</summary>
    public required int Fill { get; init; }

    /// <summary>Gets what the gauge loses in a step in which it does not.</summary>
    public required int Drain { get; init; }

    /// <summary>Gets the first steps, in which the gauge does not drain.</summary>
    public required int GraceSteps { get; init; }

    /// <summary>Gets the step at which a contest still undecided is lost.</summary>
    public required int MaxSteps { get; init; }

    /// <summary>Gets what a held step adds to the zone's speed.</summary>
    public required int Rise { get; init; }

    /// <summary>Gets what a step let go takes from the zone's speed.</summary>
    public required int Fall { get; init; }

    /// <summary>Gets the fastest the zone moves, either way.</summary>
    public required int TopSpeed { get; init; }

    /// <summary>Gets the share of its speed, in thousandths, the zone keeps when it bounces off the bottom.</summary>
    public required int Bounce { get; init; }

    /// <summary>Gets the mark's moves in order; after the last the mark stays.</summary>
    public required ReadOnlyMemory<FishMove> Moves { get; init; }
}
