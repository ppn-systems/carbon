// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;

namespace Carbon.Abstractions.World.Snapshots.Environment;

/// <summary>The state of a player's own cast, as <c>FishingChangedEvent</c> tells it (ADR-083).</summary>
/// <param name="Phase">Where the cast stands.</param>
/// <param name="TileX">Tile the line lies in.</param>
/// <param name="TileY">Tile the line lies in.</param>
/// <param name="ItemId">The caught fish; set only for a catch.</param>
/// <param name="IsPerfect">Whether the catch was a perfect one.</param>
/// <param name="Grams">The catch's weight.</param>
/// <param name="Size">The catch's size class.</param>
/// <param name="IsRecord">Whether the catch is the player's record.</param>
/// <param name="BaitId">The bait on the line.</param>
public readonly record struct FishingStatusSnapshot(
    FishingPhase Phase,
    int TileX,
    int TileY,
    uint ItemId,
    bool IsPerfect,
    uint Grams,
    FishSize Size,
    bool IsRecord,
    uint BaitId);
