// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Items.Harvesting;

/// <summary>A prop as it stood when the last strike broke it.</summary>
/// <param name="Type">What it was.</param>
/// <param name="Stage">The stage a tree was at (mature for every other prop).</param>
/// <param name="TileX">World tile X.</param>
/// <param name="TileY">World tile Y.</param>
public readonly record struct BrokenProp(MapPropKind Type, TreeGrowthStage Stage, int TileX, int TileY);
