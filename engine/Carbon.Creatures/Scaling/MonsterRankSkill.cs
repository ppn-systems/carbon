// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Creatures.Scaling;

/// <summary>How well a monster of one rank fights: the one table of what a rank is worth beyond its numbers.</summary>
/// <param name="Accuracy">Share of the right lead on a moving target it takes (<c>AttackOrder.Accuracy</c>).</param>
/// <param name="Agility">How much faster it circles its target.</param>
/// <param name="ThreatMarginBonus">How much more a rival must lead on threat before it turns to them.</param>
internal readonly record struct MonsterRankSkill(float Accuracy, float Agility, float ThreatMarginBonus)
{
    /// <summary>Gets the skill of <paramref name="rank"/>.</summary>
    public static MonsterRankSkill Of(MonsterRank rank) => rank switch
    {
        MonsterRank.Veteran => new(0.72f, 1.10f, 0f),
        MonsterRank.Elite => new(0.85f, 1.20f, 0.10f),
        MonsterRank.Champion => new(0.92f, 1.30f, 0.18f),
        MonsterRank.Mythic or MonsterRank.Boss => new(0.98f, 1.40f, 0.25f),
        MonsterRank.Normal or _ => new(0.55f, 1f, 0f),
    };
}
