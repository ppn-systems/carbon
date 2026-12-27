// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Snapshots;

/// <summary>One farm plot as a player sees it (ADR-103 D8).</summary>
/// <param name="TileX">World tile X.</param>
/// <param name="TileY">World tile Y.</param>
/// <param name="Crop">The <c>CropKind</c>.</param>
/// <param name="Flags">The <c>FarmPlotsChangedEvent</c> flags.</param>
/// <param name="GrownSeconds">Seconds of growth so far.</param>
/// <param name="WateredSeconds">Seconds the soil stays watered.</param>
public readonly record struct FarmPlotSnapshot(int TileX, int TileY, byte Crop, byte Flags, int GrownSeconds, int WateredSeconds);
