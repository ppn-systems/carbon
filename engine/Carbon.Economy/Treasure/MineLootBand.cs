// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Chests;

namespace Carbon.Economy.Treasure;

/// <summary>The pools of one band of strength.</summary>
public sealed record MineLootBand(int MinTier, int MinTiles, ChestLootPool Crypt, ChestLootPool Cache);
