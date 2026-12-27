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

    /// <summary>Records the deed of a success and grants what it teaches.</summary>
    public void EarnedLocked(PlayerState state, in ForgeAttempt attempt, uint experience)
    {
        if (attempt.Outcome == EnhancementOutcome.Success)
        {
            deeds.RecordDeed(state, AchievementDeed.ItemEnhanced, attempt.ItemId);
        }

        if (experience > 0U)
        {
            power.Grant(state, experience);
        }
    }

    /// <summary>Tells the quests of a success.</summary>
    public void MarkedLocked(PlayerState state, in ForgeAttempt attempt)
    {
        if (attempt.Outcome == EnhancementOutcome.Success)
        {
            deeds.RecordQuestDeed(state, PlayerDeed.Enhance, 0U);
        }
    }

    /// <summary>Tells everyone of a great success or a broken item.</summary>
    public void AnnounceLocked(PlayerState state, in ForgeAttempt attempt)
    {
        if (!tables.ItemRules.Enhancement.IsAnnounced(attempt.Outcome, attempt.NewLevel))
        {
            return;
        }

        _audience.Clear();
        _audience.AddRange(players.ConnectionIds);
        (int offset, int count) = outbound.Pending.AddRecipients(CollectionsMarshal.AsSpan(_audience));
        outbound.Pending.EnhancementAnnouncements.Add(new OutboundEnhancementAnnouncement(
            offset, count, state.SourceCharacter.Name, (ushort)attempt.ItemId, attempt.Outcome, attempt.IsDestroyed ? attempt.PreviousLevel : attempt.NewLevel));
    }
}
