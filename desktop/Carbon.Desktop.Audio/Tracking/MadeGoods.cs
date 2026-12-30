// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio.Tracking;

/// <summary>What the hero has had made.</summary>
/// <param name="CraftsDone">Crafts asked for whose goods have reached the bag, counted up.</param>
/// <param name="Furnace">The open furnace, or <see langword="null"/> when no furnace window is open.</param>
public readonly record struct MadeGoods(uint CraftsDone, FurnaceOutput? Furnace);
