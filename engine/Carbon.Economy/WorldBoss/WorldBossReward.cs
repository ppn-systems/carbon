// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.WorldBoss;

/// <summary>One character's share of a defeated world boss.</summary>
/// <param name="Gold">Gold to credit.</param>
/// <param name="MaterialId">Material item, or 0.</param>
/// <param name="MaterialCount">Units of it.</param>
/// <param name="BossMaterialId">The species material when it was rolled, else 0.</param>
/// <param name="SignatureId">The species' signature piece when it was rolled, else 0.</param>
public readonly record struct WorldBossReward(long Gold, uint MaterialId, int MaterialCount, uint BossMaterialId, uint SignatureId);
