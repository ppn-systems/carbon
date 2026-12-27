// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Deeds;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.WorldBoss;

/// <summary>
/// What a share gives beside items and gold: experience, and the kill for quests, achievements and contracts, for those who
/// qualified only. No season token (ADR-109). Call under the world lock.
/// </summary>
internal sealed class WorldBossShareDeeds(
    PlayerDeeds deeds, PowerAwardService power, CharacterProgressionService progression, BossKindCredit kindCredit, ICharacterChanges changes)
{
    public void GrantLocked(PlayerState state, in BossClaim claim, int stage, bool bagChanged)
    {
        power.GrantKill(state, progression.Config.KillReward.ScaleKillReward(claim.Experience, claim.Level, stage));
        deeds.RecordDeed(state, AchievementDeed.MonsterKilled, claim.Archetype);
        deeds.RecordDeed(state, AchievementDeed.WorldBossWon);
        deeds.RecordQuestDeed(state, PlayerDeed.Kill, claim.Archetype);
        deeds.RecordQuestDeed(state, PlayerDeed.WorldBoss, claim.Archetype);
        kindCredit.CountLocked(state, claim.Archetype);
        changes.MarkDirty(state, inventoryChanged: bagChanged);
    }
}
