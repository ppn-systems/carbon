// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Economy.Treasure;

/// <summary>The pools of one band of strength.</summary>
public sealed record MineLootBand(int MinTier, int MinTiles, MineLootPool Crypt, MineLootPool Cache);
