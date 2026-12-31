// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Items.Harvesting;

/// <summary>The tables that say what a broken prop gives.</summary>
/// <param name="Harvest">The harvest table.</param>
/// <param name="Trees">The growth stages of trees.</param>
public readonly record struct HarvestTables(PropHarvestTable Harvest, TreeGrowthRules Trees);
