// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;

namespace Carbon.Application.World.Commerce;

/// <summary>How many times over a kill rolls its loot table again (ADR-048, ADR-068). Call under the world lock.</summary>
internal sealed class BonusLootRolls(CreatureSystems creatures, WorldEnvironmentState environment)
{
    /// <summary>Elite, Champion, Mythic and Blood Moon monsters grant bonus rolls.</summary>
    public int For(MonsterRank rank)
    {
        int rolls = MonsterRankPolicy.GetBonusLootRolls(creatures.Spawner.Ranks, rank);
        return environment.IsBloodMoon ? rolls + creatures.Spawner.BloodMoon.BonusLootRolls : rolls;
    }
}
