// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// The local player's own line in the water (ADR-083), exactly as the server last reported it. The client keeps no timer
/// of its own: a bite shows because the server said so, and the line goes when the server ends the cast.
/// </summary>
/// <param name="Phase"><see cref="FishingPhase.Waiting"/> or <see cref="FishingPhase.Bite"/> while a line is out.</param>
/// <param name="TileX">Water tile X of the float.</param>
/// <param name="TileY">Water tile Y of the float.</param>
public readonly record struct FishingView(FishingPhase Phase, int TileX, int TileY)
{
    /// <summary>Gets whether a line is out.</summary>
    public bool IsActive => this.Phase is FishingPhase.Waiting or FishingPhase.Bite;
}
