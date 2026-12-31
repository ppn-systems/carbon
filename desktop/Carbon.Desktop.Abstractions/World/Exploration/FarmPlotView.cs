// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Farming;

namespace Carbon.Desktop.Abstractions.World.Exploration;

/// <summary>A farm plot as the client shows it now (ADR-103).</summary>
/// <param name="TileX">World tile X.</param>
/// <param name="TileY">World tile Y.</param>
/// <param name="Crop">The crop, or none.</param>
/// <param name="Stage">Drawing stage: 0 to 2 while growing, 3 when ripe.</param>
/// <param name="Watered">Whether the soil is still watered.</param>
/// <param name="MinutesToHarvest">Watered minutes of growth still needed, rounded up; 0 when ripe or empty.</param>
/// <param name="WaterMinutes">Minutes of water left, rounded up.</param>
/// <param name="Rained">Whether rain is watering it now.</param>
/// <param name="RoofKeepsRainOff">Whether it rains and a roof keeps the water off.</param>
/// <param name="Sprinkled">Whether a sprinkler keeps it wet (ADR-125).</param>
/// <param name="StageShare">How much of its growing stage has passed, 0 to below 1; 0 when ripe or empty.</param>
public readonly record struct FarmPlotView(
    int TileX,
    int TileY,
    CropKind Crop,
    int Stage,
    bool Watered,
    int MinutesToHarvest = 0,
    int WaterMinutes = 0,
    bool Rained = false,
    bool RoofKeepsRainOff = false,
    bool Sprinkled = false,
    float StageShare = 0f)
{
    /// <summary>Gets whether only the last minute of its water is left, with nothing that would refill it.</summary>
    public bool RunsDry => this.Watered && !this.Rained && !this.Sprinkled && this.WaterMinutes <= 1;
}
