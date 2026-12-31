// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Config;

/// <summary>One hit as it landed on a monster.</summary>
/// <param name="EffectiveDamage">Actual health removed by it (never overkill).</param>
/// <param name="IsKilled">Whether it killed the monster.</param>
public readonly record struct LandedHit(float EffectiveDamage, bool IsKilled);
