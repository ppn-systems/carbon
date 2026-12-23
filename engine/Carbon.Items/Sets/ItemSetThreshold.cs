// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Sets;

/// <summary>One bonus of a set: <paramref name="Value"/> percent of <paramref name="Stat"/> from <paramref name="Pieces"/> worn pieces on.</summary>
/// <param name="Pieces">Worn pieces needed.</param>
/// <param name="Stat">Stat raised.</param>
/// <param name="Value">Percent.</param>
public readonly record struct ItemSetThreshold(int Pieces, ItemSetStat Stat, float Value);
