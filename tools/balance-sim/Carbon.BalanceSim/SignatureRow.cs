// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>One boss signature item.</summary>
/// <param name="Boss">Loot table of its boss.</param>
/// <param name="Item">Item code.</param>
/// <param name="Tier">Item tier.</param>
/// <param name="DropKills">Expected kills by the direct drop alone.</param>
/// <param name="CraftKills">Expected kills by trophies alone.</param>
/// <param name="Kills">Expected kills with both routes.</param>
/// <param name="Crafted">The best crafted piece it is compared with.</param>
/// <param name="Strength">Its strength over that piece.</param>
internal sealed record SignatureRow(string Boss, string Item, int Tier, double DropKills, double CraftKills, double Kills, string Crafted, double Strength);
