// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Persistence.World;

/// <summary>One farm plot as saved (ADR-103 D9). Times are UTC unix seconds.</summary>
/// <param name="WorldId">World the plot stands in.</param>
/// <param name="TileX">World tile X.</param>
/// <param name="TileY">World tile Y.</param>
/// <param name="OwnerId">Structure owner id of the plot.</param>
/// <param name="Crop">The <c>CropKind</c>, <c>0</c> when empty.</param>
/// <param name="PlantedAt">When the crop was planted.</param>
/// <param name="GrownSeconds">Growth counted at <paramref name="SettledAt"/>.</param>
/// <param name="SettledAt">When the growth was counted.</param>
/// <param name="WateredUntil">When the last watering dries.</param>
public sealed record FarmPlotRecord(
    string WorldId,
    int TileX,
    int TileY,
    ulong OwnerId,
    byte Crop,
    long PlantedAt,
    long GrownSeconds,
    long SettledAt,
    long WateredUntil);
