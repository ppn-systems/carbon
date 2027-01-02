// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Tower;

/// <summary>One thing a chest can hold: an item, or one gem out of a set.</summary>
/// <param name="Items">The item, or the gems of the set at one level; one of them is taken.</param>
/// <param name="Min">Smallest stack.</param>
/// <param name="Max">Largest stack.</param>
/// <param name="Weight">How often it is drawn against the other entries.</param>
public sealed record TowerLoot(IReadOnlyList<uint> Items, int Min, int Max, int Weight);
