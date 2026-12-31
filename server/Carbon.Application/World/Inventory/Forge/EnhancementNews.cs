// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Enhancement;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Inventory.Forge;

/// <summary>What an enhancement earns and who hears of it. Call under the world lock.</summary>
internal sealed class EnhancementNews(
    PlayerDeeds deeds, PowerAwardService power, WorldTables tables, PlayerRegistry players, OutboundTickBuffer outbound)
{
    private readonly List<ulong> _audience = new(64);

    /// <summary>Records the deed of the level won and grants what it teaches.</summary>
    public void EarnedLocked(PlayerState state, ForgeSeriesReport report)
    {
        if (report.Net != EnhancementOutcome.Success)
        {
            return;
        }

        deeds.RecordDeed(state, AchievementDeed.ItemEnhanced, report.ItemId);
        power.Grant(state, report.Experience);
    }

    /// <summary>Tells the quests of the level won.</summary>
    public void MarkedLocked(PlayerState state, ForgeSeriesReport report)
    {
        if (report.Net == EnhancementOutcome.Success)
        {
            deeds.RecordQuestDeed(state, PlayerDeed.Enhance, 0U, 1);
        }
    }

    /// <summary>Tells everyone, once, of how a series ended: a great level reached or a broken item.</summary>
    public void AnnounceLocked(PlayerState state, ForgeSeriesReport report)
    {
        EnhancementOutcome outcome = report.Net;
        byte level = outcome == EnhancementOutcome.Destroyed ? report.LastPreviousLevel : report.LevelAfter;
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
