// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Application.World.Replication.Messages.Scene;

namespace Carbon.Application.World.Replication.Sending;

/// <summary>How the notices of the world are sent.</summary>
internal static class NoticeSends
{
    public static void Enhancement(in OutboundEnhancementAnnouncement m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Commerce.SendEnhancementAnnouncedEvent(
            batch.RecipientsOf(m.RecipientsOffset, m.RecipientsCount), m.PlayerName, m.ItemId, m.Outcome, m.Level);

    public static void SystemNotice(in OutboundSystemNotice m, OutboundBatch batch, WorldSinks sinks) =>
        sinks.Chat.SendSystemNoticeEvent(
            batch.RecipientsOf(m.RecipientsOffset, m.RecipientsCount), m.Kind, m.Args, 0U);
}
