// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Combat;

namespace Carbon.Application.World.Players.Activities;

/// <summary>A prayer in progress (ADR-126 D10).</summary>
/// <param name="TileX">Shrine tile X.</param>
/// <param name="TileY">Shrine tile Y.</param>
/// <param name="EndTick">Tick at which the blessing is given.</param>
/// <param name="Quiet">How the player was when they knelt, and at the last step.</param>
internal readonly record struct ShrinePrayer(int TileX, int TileY, ulong EndTick, Quiet Quiet);
