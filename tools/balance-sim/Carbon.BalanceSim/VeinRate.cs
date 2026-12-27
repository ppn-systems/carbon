// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;

namespace Carbon.BalanceSim;

/// <summary>A kind of vein, bush or tree the player works, and how many of them it finishes an hour.</summary>
/// <param name="Prop">The prop worked.</param>
/// <param name="MinLevel">Level from which the player works it.</param>
/// <param name="VeinsPerHour">Props finished per hour of gathering.</param>
internal sealed record VeinRate(MapPropKind Prop, int MinLevel, double VeinsPerHour);
