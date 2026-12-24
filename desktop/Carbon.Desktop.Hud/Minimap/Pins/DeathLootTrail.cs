// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>
/// The way back to the gold a death left behind (ADR-122 D2): tracked until the player is near or it is gone. It is
/// never saved, and it takes the place of a tracked pin only while it lasts.
/// </summary>
/// <param name="WorldId">The world of the death.</param>
/// <param name="TileX">Death spot, in tiles.</param>
/// <param name="TileY">Death spot, in tiles.</param>
/// <param name="Loot">How long the gold lasts.</param>
public sealed record DeathLootTrail(string WorldId, float TileX, float TileY, LootCountdown Loot);
