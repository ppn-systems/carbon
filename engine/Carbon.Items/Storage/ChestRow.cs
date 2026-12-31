// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Storage;

namespace Carbon.Items.Storage;

/// <summary>A chest as one row of slots: the first half, then the second half of a double chest.</summary>
/// <param name="Primary">The first half.</param>
/// <param name="Secondary">The second half of a double chest.</param>
/// <param name="Capacity">Slots of the chest, both halves together.</param>
public readonly record struct ChestRow(ChestState Primary, ChestState? Secondary, int Capacity);
