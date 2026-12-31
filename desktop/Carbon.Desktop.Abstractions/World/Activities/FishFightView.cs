// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.Fishing;

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>
/// The contest on the local player's line as this client plays it (ADR-208 D3): the last two steps, so that a frame
/// between them can be drawn. It is the client's own play and no result: that is <see cref="Views.FishingView"/>'s, from the
/// server.
/// </summary>
/// <param name="Setup">The start the server sent; <see langword="null"/> while no contest runs.</param>
/// <param name="Previous">The contest one step ago.</param>
/// <param name="Current">The contest now.</param>
/// <param name="Blend">How far the frame is from <paramref name="Previous"/> to <paramref name="Current"/>, 0 to 1.</param>
public readonly record struct FishFightView(FishFightSetup? Setup, FishFightState Previous, FishFightState Current, float Blend)
{
    /// <summary>Gets whether a contest runs.</summary>
    public bool IsRunning => this.Setup is not null;

    /// <summary>Gets whether the zone covers the mark.</summary>
    public bool IsCovering => this.Setup is { } setup && FishFightRule.Covers(setup, this.Current);

    /// <summary>Gets the bottom of the zone to draw.</summary>
    public float Zone => float.Lerp(this.Previous.Zone, this.Current.Zone, this.Blend);

    /// <summary>Gets the mark to draw.</summary>
    public float Mark => float.Lerp(this.Previous.Mark, this.Current.Mark, this.Blend);

    /// <summary>Gets the gauge to draw.</summary>
    public float Gauge => float.Lerp(this.Previous.Gauge, this.Current.Gauge, this.Blend);
}
