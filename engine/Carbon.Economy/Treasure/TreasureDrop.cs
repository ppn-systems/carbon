// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Treasure;

/// <summary>One item stack of a rolled treasure.</summary>
public readonly record struct TreasureDrop(uint ItemId, int Quantity);
