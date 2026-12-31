// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;

namespace Carbon.Items.Harvesting;

/// <summary>A stage of a motherlode that broke, and what one share of it is worth.</summary>
/// <param name="Ore">The vein the lode is made of.</param>
/// <param name="Veins">How many veins' worth the share is.</param>
/// <param name="Lode">A number of the lode and of the stage that broke.</param>
public readonly record struct LodeBreak(MapPropKind Ore, int Veins, ulong Lode);
