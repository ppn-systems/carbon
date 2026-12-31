// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Chests;

/// <summary>A village and how many of its chests are stocked already, which its limit counts.</summary>
/// <param name="Site">The site of the village.</param>
/// <param name="SeededChests">Chests already stocked there.</param>
public readonly record struct VillageSiteStock((int X, int Y) Site, int SeededChests);
