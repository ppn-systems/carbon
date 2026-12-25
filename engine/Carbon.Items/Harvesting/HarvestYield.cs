// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Harvesting;

/// <summary>What breaking a prop gives, beside the stacks.</summary>
/// <param name="DropCount">How many of the stacks written are its drops.</param>
/// <param name="Experience">Harvest experience.</param>
public readonly record struct HarvestYield(int DropCount, uint Experience);
