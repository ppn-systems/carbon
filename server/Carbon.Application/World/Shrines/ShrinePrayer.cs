// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Shrines;

/// <summary>A prayer in progress (ADR-126 D10).</summary>
/// <param name="TileX">Shrine tile X.</param>
/// <param name="TileY">Shrine tile Y.</param>
/// <param name="EndTick">Tick at which the blessing is given.</param>
/// <param name="Origin">Where the player knelt; moving from it interrupts.</param>
/// <param name="Health">Health at the last step; losing any since then interrupts.</param>
internal readonly record struct ShrinePrayer(int TileX, int TileY, ulong EndTick, Vector2 Origin, float Health);
