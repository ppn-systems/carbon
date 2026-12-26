// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Creatures;
using Carbon.Creatures.Scaling;

namespace Carbon.Application.World.Combat;

/// <summary>What falls where a monster dies: its table, the bonus rolls, a worn piece and the spoils. Call under the world lock.</summary>
internal sealed class KillLoot(
    EconomyService commerce,
    CharacterProgressionService progression,
    WorldEnvironmentState environment,
    CreatureSystems creatures,
    WornPieceDrop wornPiece,
    KillSpoils spoils)
{
    /// <summary>Drops what <paramref name="killer"/> and the others of <paramref name="share"/> earned by this death.</summary>
    public void DropLocked(PlayerState killer, PartyShare share, ulong monsterNetworkId, in NpcActorProfile meta, Vector2 position)
    {
        string? table = meta.LootTableId ?? EconomyService.ResolveLootTableId(meta.ArchetypeId);
        int killerStage = progression.Config.StagePower.GetEquivalentStage(killer.Power);
        if (commerce.TryRollLoot(killer, table, meta.Level, monsterNetworkId, position, killerStage, share))
        {
            // ADR-048 / ADR-068: Elite, Champion, Mythic, and Blood Moon monsters grant bonus loot table rolls.
            int bonusRolls = MonsterRankPolicy.GetBonusLootRolls(creatures.Spawner.Ranks, meta.Rank);
            if (environment.IsBloodMoon)
            {
                bonusRolls += creatures.Spawner.BloodMoon.BonusLootRolls;
            }

            for (int r = 0; r < bonusRolls; r++)
            {
                _ = commerce.TryRollLoot(killer, table, meta.Level, monsterNetworkId, position, killerStage, share, bonusRoll: r + 1);
            }
        }

        wornPiece.TryDropLocked(killer, killerStage, share, monsterNetworkId, in meta, position);
        spoils.TryDropTreasureMap(killer, killerStage, in meta, monsterNetworkId, position);
        spoils.TryDropSeasonToken(killer, killerStage, in meta, monsterNetworkId, position);
    }
}
