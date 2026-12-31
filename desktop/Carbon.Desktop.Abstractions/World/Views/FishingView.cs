// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;

namespace Carbon.Desktop.Abstractions.World.Views;

/// <summary>
/// The local player's own line in the water (ADR-083), exactly as the server last reported it. The client keeps no timer
/// of its own: a bite shows because the server said so, and the line goes when the server ends the cast. How it ended
/// stays in the view until the next push, so that it can be shown.
/// </summary>
/// <param name="Phase">
/// <see cref="FishingPhase.Waiting"/>, <see cref="FishingPhase.Bite"/> or <see cref="FishingPhase.Fighting"/> while a line is
/// out, else how the last cast ended.
/// </param>
/// <param name="TileX">Water tile X of the float.</param>
/// <param name="TileY">Water tile Y of the float.</param>
/// <param name="ItemId">The fish or rubbish of a catch, as the server names it; 0 otherwise.</param>
/// <param name="IsPerfect">Whether a catch was won without the zone leaving the mark.</param>
/// <param name="Grams">The weight of a caught fish; 0 otherwise.</param>
/// <param name="Size">The size of a caught fish; <see cref="FishSize.None"/> otherwise.</param>
/// <param name="IsRecord">Whether a caught fish beat the heaviest of its species.</param>
/// <param name="BaitId">The bait the cast put on; 0 for a bare hook.</param>
public readonly record struct FishingView(
    FishingPhase Phase, int TileX, int TileY, uint ItemId = 0U, bool IsPerfect = false,
    uint Grams = 0U, FishSize Size = FishSize.None, bool IsRecord = false, uint BaitId = 0U)
{
    /// <summary>Gets whether a line is out.</summary>
    public bool IsActive => this.Phase is FishingPhase.Waiting or FishingPhase.Bite or FishingPhase.Fighting;
}
