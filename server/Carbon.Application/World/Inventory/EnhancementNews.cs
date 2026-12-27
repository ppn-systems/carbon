// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Enhancement;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Inventory;

/// <summary>What an enhancement earns and who hears of it. Call under the world lock.</summary>
internal sealed class EnhancementNews(
    PlayerDeeds deeds, PowerAwardService power, WorldTables tables, PlayerRegistry players, OutboundTickBuffer outbound)
{
    private readonly List<ulong> _audience = new(64);

    /// <summary>Records the deed of each success and grants what they teach, as for as many single attempts.</summary>
    public void EarnedLocked(PlayerState state, ForgeSeriesReport report)
    {
        for (int i = 0; i < report.Successes; i++)
        {
            deeds.RecordDeed(state, AchievementDeed.ItemEnhanced, report.ItemId);
        }

        if (report.Experience > 0U)
        {
            power.Grant(state, report.Experience);
        }
    }

    /// <summary>Tells the quests of each success.</summary>
    public void MarkedLocked(PlayerState state, ForgeSeriesReport report)
    {
        if (report.Successes > 0)
        {
            deeds.RecordQuestDeed(state, PlayerDeed.Enhance, 0U, report.Successes);
        }
    }

    /// <summary>Tells everyone, once, of how a series ended: a great level reached or a broken item.</summary>
    public void AnnounceLocked(PlayerState state, ForgeSeriesReport report)
    {
        (EnhancementOutcome outcome, byte level) = report.Stop switch
        {
            SeriesStop.Reached => (EnhancementOutcome.Success, report.LevelAfter),
            SeriesStop.Broken => (EnhancementOutcome.Destroyed, report.LastPreviousLevel),
            SeriesStop.None or SeriesStop.CountUsed or SeriesStop.ShortOfGold or SeriesStop.ShortOfMaterial or
                SeriesStop.ShortOfProtection or _ => (EnhancementOutcome.None, (byte)0),
        };
        if (!tables.ItemRules.Enhancement.IsAnnounced(outcome, level))
        {
            return;
        }

        _audience.Clear();
        _audience.AddRange(players.ConnectionIds);
        (int offset, int count) = outbound.Pending.AddRecipients(CollectionsMarshal.AsSpan(_audience));
        outbound.Pending.EnhancementAnnouncements.Add(new OutboundEnhancementAnnouncement(
            offset, count, state.SourceCharacter.Name, (ushort)report.ItemId, outcome, level));
    }
}
