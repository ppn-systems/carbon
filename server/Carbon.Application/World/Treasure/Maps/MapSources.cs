// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;
using Carbon.Application.World.Treasure.Rewards;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Economy.Loot;
using Carbon.Economy.Treasure;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Treasure.Maps;

/// <summary>Where maps come from (ADR-088 D7): a kill, a landed fish, a crypt chest. Call under the world lock.</summary>
internal sealed class MapSources(
    WorldTables tables,
    TreasureRolls rolls,
    PartyShare partyShare,
    CreatureSystems creatures,
    TreasureLoot loot,
    HuntingGround ground)
{
    public void TryDropKillMapLocked(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position)
    {
        if (tables.Treasure is not { } table || !TreasureTable.CanCarryMap(meta.Rank))
        {
            return;
        }

        DeterministicRandom random = rolls.NextLocked(rolls.Key, monsterNetworkId);
        if (!table.RollKillMap(meta.Rank, ref random) ||
            !ItemDropKeep.Draw(tables.ItemDropLevelPenalty, meta.Level, attackerStage, meta.Rank == MonsterRank.Boss, ref random))
        {
            return;
        }

        PlayerState owner = partyShare.NextLootOwner(attacker);
        loot.DropKillMapLocked(table.MapForLevel(meta.Level).ItemId, position, owner.SourceCharacter.Id, owner.Session.PlayerNetworkId);
    }

    public void TryFishUpMapLocked(PlayerState state, Vector2 position)
    {
        if (tables.Treasure is not { } table)
        {
            return;
        }

        DeterministicRandom random = rolls.NextLocked(rolls.Key, state.Session.PlayerNetworkId);
        if (table.RollFishingMap(ref random))
        {
            loot.DropMapLocked(
                table.MapForLevel(creatures.Spawner.GetAreaLevel(position)).ItemId, position,
                state.SourceCharacter.Id, state.Session.PlayerNetworkId);
        }
    }

    /// <summary>The map in a chest filled now, or <c>0</c>.</summary>
    public uint RollCryptChestMapLocked(int tileX, int tileY, long filledAtUnixMs)
    {
        if (tables.Treasure is not { } table)
        {
            return 0U;
        }

        DeterministicRandom random = TreasureRolls.ForChest(rolls.Key, tileX, tileY, filledAtUnixMs);
        return table.RollCryptChestMap(ref random)
            ? table.MapForLevel(creatures.Spawner.GetAreaLevel(ground.CentreOf(tileX, tileY))).ItemId
            : 0U;
    }
}
