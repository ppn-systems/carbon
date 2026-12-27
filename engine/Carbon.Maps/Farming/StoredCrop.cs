// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Farming;

namespace Carbon.Maps.Farming;

/// <summary>What the store holds of a plot's soil and crop. Times are UTC unix seconds.</summary>
/// <param name="Kind">What stands in the plot.</param>
/// <param name="PlantedAt">When it was planted.</param>
/// <param name="GrownSeconds">The growth counted at <paramref name="SettledAt"/>.</param>
/// <param name="SettledAt">When the growth was counted.</param>
/// <param name="WateredUntil">When the latest watering dries.</param>
public readonly record struct StoredCrop(CropKind Kind, long PlantedAt, long GrownSeconds, long SettledAt, long WateredUntil);
