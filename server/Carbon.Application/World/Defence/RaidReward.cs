// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Grounds;
using Carbon.Application.World.Players;
using Carbon.Maps.Data;

namespace Carbon.Application.World.Defence;

/// <summary>
/// Pays a won raid (ADR-096 D6) to who blew the horn, or to a defender still there when they are gone. Call under the
/// world lock.
/// </summary>
internal sealed class RaidReward(
    PlayerRegistry players, RaidDefenders defenders, PlayerDeeds deeds, DefenceRewardDrop drop, float tileSize)
{
    /// <summary>Drops the reward of the battle at its post, if anyone is there to claim it.</summary>
    public void Pay(DefenceBattle battle)
    {
        PlayerState? claimant = null;
        foreach (KeyValuePair<ulong, PlayerState> entry in players)
        {
            if (entry.Value.SourceCharacter.Id == battle.CharacterId)
            {
                claimant = entry.Value;
                break;
            }

            if (claimant is null && defenders.IsNear(entry.Value, battle.OwnerId, battle.PostX, battle.PostY))
            {
                claimant = entry.Value;
            }
        }

        if (claimant is null)
        {
            return;
        }

        Vector2 post = TileSpace.Middle(battle.PostX, battle.PostY, tileSize);
        deeds.RecordDeed(claimant, AchievementDeed.DefenceWon);
        drop.Drop(claimant, battle.Level, (ulong)TileKey.Pack(battle.PostX, battle.PostY), post);
    }
}
