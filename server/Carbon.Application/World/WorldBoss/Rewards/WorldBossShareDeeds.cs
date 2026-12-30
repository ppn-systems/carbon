// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Progression;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.WorldBoss.Rewards;

/// <summary>
/// What a share gives beside items and gold: experience, and the kill for quests, achievements and contracts, for those who
/// qualified only. No season token (ADR-109). Call under the world lock.
/// </summary>
internal sealed class WorldBossShareDeeds(
    PlayerDeeds deeds, PowerAwardService power, DerivedStats derived, BossKindCredit kindCredit, ICharacterChanges changes,
    KillTrainingTrim trim)
{
    public void GrantLocked(PlayerState state, in BossClaim claim, int stage, bool bagChanged)
    {
        power.GrantKill(state, derived.Config.KillReward.ScaleKillReward(claim.Experience, claim.Level, stage));
        trim.OnWorldBossKillLocked(state, stage, claim.Level);

        deeds.RecordDeed(state, AchievementDeed.MonsterKilled, claim.Archetype);
        deeds.RecordDeed(state, AchievementDeed.WorldBossWon);
        deeds.RecordQuestDeed(state, PlayerDeed.Kill, claim.Archetype);
        deeds.RecordQuestDeed(state, PlayerDeed.WorldBoss, claim.Archetype);
        kindCredit.CountLocked(state, claim.Archetype);
        changes.MarkDirty(state, inventoryChanged: bagChanged);
    }
}
