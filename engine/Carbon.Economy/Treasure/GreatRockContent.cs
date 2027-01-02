// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Treasure;

/// <summary>What one great rock holds besides its stone (ADR-228 D3).</summary>
/// <param name="Weight">Its share of the band's rocks.</param>
/// <param name="ItemId">The item; 0 for none.</param>
/// <param name="Quantity">How many of it.</param>
/// <param name="IsMonster">Whether a monster comes out.</param>
public readonly record struct GreatRockContent(int Weight, uint ItemId, int Quantity, bool IsMonster);
