// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Treasure;

/// <summary>A compiled weighted material.</summary>
public readonly record struct TreasureMaterial(uint ItemId, int Weight, int Min, int Max);
