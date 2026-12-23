// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;

namespace Carbon.Desktop.Abstractions.World.Farming;

/// <summary>A farm plot as the client shows it now (ADR-103).</summary>
/// <param name="TileX">World tile X.</param>
/// <param name="TileY">World tile Y.</param>
/// <param name="Crop">The crop, or none.</param>
/// <param name="Stage">Drawing stage: 0 to 2 while growing, 3 when ripe.</param>
/// <param name="Watered">Whether the soil is still watered.</param>
public readonly record struct FarmPlotView(int TileX, int TileY, CropKind Crop, int Stage, bool Watered);
