// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>The simulated character's fight figures at an equivalent stage.</summary>
/// <param name="Level">Equivalent monster stage.</param>
/// <param name="Band">Gear tier band.</param>
/// <param name="Gear">Equipped tiers.</param>
/// <param name="MaxHealth">Max health.</param>
/// <param name="EffectiveHealth">Max health over physical damage taken from a same-stage attacker.</param>
/// <param name="RawDps">Damage per second against no armor.</param>
/// <param name="Power">Against same-stage content.</param>
internal sealed record CombatRow(int Level, int Band, string Gear, double MaxHealth, double EffectiveHealth, double RawDps, Power Power);
