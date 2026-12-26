// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.BalanceSim;

/// <summary>What an hour at one kind of vein gives.</summary>
/// <param name="Ore">Item code gathered.</param>
/// <param name="MinLevel">Level from which the player works it.</param>
/// <param name="PerHour">Units per hour of gathering.</param>
/// <param name="IsMineral">Whether it is an ore vein, not a bush or a tree.</param>
internal sealed record Vein(string Ore, int MinLevel, double PerHour, bool IsMineral);
