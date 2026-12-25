// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>Ore mined from veins.</summary>
/// <param name="Ore">Ore item code.</param>
/// <param name="MinLevel">Level from which the player mines it.</param>
/// <param name="PerGatherHour">Ore units per hour of mining.</param>
internal sealed record VeinRate(string Ore, int MinLevel, double PerGatherHour);
