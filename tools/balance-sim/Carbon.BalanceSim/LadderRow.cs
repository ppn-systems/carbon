// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>Tier N at +10 with its best enchants against tiers N+1 and N+2 at +0.</summary>
/// <param name="Tier">Tier N.</param>
/// <param name="Level">Stage compared at (tier N+2's reference stage).</param>
/// <param name="Maxed">Tier N maxed.</param>
/// <param name="Next">Tier N+1 at +0.</param>
/// <param name="TwoUp">Tier N+2 at +0.</param>
internal sealed record LadderRow(int Tier, int Level, Power Maxed, Power Next, Power TwoUp);
