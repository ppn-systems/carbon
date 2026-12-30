// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio.Tracking;

/// <summary>What the hero has won.</summary>
/// <param name="Gold">Gold balance.</param>
/// <param name="Diamonds">Diamond balance.</param>
/// <param name="BagItems">Items in the bag, stacks counted in full.</param>
/// <param name="Level">Hero level (0 until the world is ready).</param>
public readonly record struct HeroPurse(long Gold, long Diamonds, int BagItems, int Level);
