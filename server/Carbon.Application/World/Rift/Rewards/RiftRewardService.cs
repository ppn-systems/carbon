// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Rift.Runs;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Economy.Rift;
using Carbon.Items.Rift;
using Carbon.Progression.Achievements;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Rift.Rewards;

/// <summary>
/// Pays the end of a run (ADR-106 D6): progress, share and items of each member still in it when the boss falls, at most
/// the day's limit. Those who are here stay seated until the farewell is over.
/// </summary>
internal sealed class RiftRewardService(
    RiftLedger ledger,
    RiftShare share,
    RiftItemRewards items,
    PlayerDeeds deeds,
    PlayerRegistry players,
    ArenaWayHome wayHome,
    TimeProvider time)
{
    /// <summary>Settles the won run, with what was left on its clock at the kill. Call under the world lock.</summary>
    public void CompleteRiftLocked(RiftRun run, RiftTable table, int secondsLeft)
    {
        long gold = table.GetGold(run.Tier, secondsLeft);
        int day = RiftRules.DayOf(time.GetUtcNow());
        foreach (RiftMember member in run.Members)
        {
            if (member.IsGone)
            {
                continue;
            }

            if (member.ConnectionId == 0UL || !players.TryGetByConnection(member.ConnectionId, out PlayerState? state))
            {
                // Inside the time to come back: the tier and the day's reward now, the gold when they are here again.
                RiftClear away = this.Record(run, member, day, table);
                if (away.Paid)
                {
                    share.Owe(member.CharacterId, gold);
                }

                _ = this.GiveItemsLocked(run, member, state: null, away);
                member.IsGone = true;
                member.GoneReason = RiftEndReason.Completed;
                continue;
            }

            deeds.RecordQuestDeed(state, PlayerDeed.RiftTier, 0U, run.Tier);
            RiftClear clear = this.Record(run, member, day, table);
            long paid = share.Pay(member.ConnectionId, member.CharacterId, state, clear, gold);
            (int shards, int scrolls, bool mailed) = this.GiveItemsLocked(run, member, state, clear);
            member.Reward = new RiftReward((int)Math.Min(paid, int.MaxValue), shards, scrolls, mailed);
        }
    }

    private RiftClear Record(RiftRun run, RiftMember member, int day, RiftTable table)
    {
        ledger.Release(member.CharacterId);
        wayHome.RequestProgressSave();
        return ledger.RecordClear(member.CharacterId, run.Tier, day, table.DailyRewards);
    }

    // ADR-120 D1, D2: the paid clear's shards, and the first clear's on top, the day's limit or not.
    private (int Shards, int Scrolls, bool Mailed) GiveItemsLocked(RiftRun run, RiftMember member, PlayerState? state, RiftClear clear)
    {
        if (clear.First)
        {
            deeds.ReachCounter(member.CharacterId, AchievementCounter.RiftTier, (uint)run.Tier);
        }

        int shards = (clear.Paid ? RiftRules.ShardsFor(run.Tier) : 0) + (clear.First ? RiftRules.FirstClearShards : 0);
        int scrolls = clear.First ? RiftRules.FirstClearScrolls(run.Tier) : 0;
        bool mailed = items.GiveLocked(state, member.ConnectionId, member.CharacterId, member.Name, shards, scrolls);
        return (shards, scrolls, mailed);
    }
}
