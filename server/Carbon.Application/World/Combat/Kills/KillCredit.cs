// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Combat.Kills;

/// <summary>What a kill counts towards: contracts, the codex and deeds. Call under the world lock.</summary>
internal sealed class KillCredit(BountyKillCounter bountyKills, CodexDiscoveries codex, PlayerDeeds deeds, ICharacterChanges changes)
{
    /// <summary>
    /// Counts the kill for the killer first and then for every other member who shares it (ADR-101 D6); the diamond
    /// pity counter stays the killer's.
    /// </summary>
    public void CreditLocked(PlayerState killer, PartyShare share, ushort archetypeId)
    {
        this.CountLocked(killer, archetypeId);
        for (int i = 0; i < share.Count; i++)
        {
            PlayerState member = share[i];
            if (member != killer)
            {
                this.CountLocked(member, archetypeId);
            }
        }
    }

    private void CountLocked(PlayerState player, ushort archetypeId)
    {
        bountyKills.OnMonsterKilledLocked(player, archetypeId);
        codex.RecordMonsterKillLocked(player, archetypeId);
        deeds.RecordDeed(player, AchievementDeed.MonsterKilled, archetypeId);
        deeds.RecordQuestDeed(player, PlayerDeed.Kill, archetypeId);
        changes.MarkDirty(player, inventoryChanged: false);
    }
}
