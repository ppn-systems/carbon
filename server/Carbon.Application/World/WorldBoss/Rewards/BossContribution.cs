// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.WorldBoss.Rewards;

/// <summary>What one character did against the boss of this turn (ADR-102 D5).</summary>
internal struct BossContribution
{
    public float Damage;
    public int Hits;
    public int NearSeconds;
    public long Gold;
    public int Items;
}
