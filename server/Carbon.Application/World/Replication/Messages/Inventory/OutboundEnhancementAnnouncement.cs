// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;

namespace Carbon.Application.World.Replication.Messages.Inventory;

internal readonly record struct OutboundEnhancementAnnouncement(
    int RecipientsOffset,
    int RecipientsCount,
    string PlayerName,
    ushort ItemId,
    EnhancementOutcome Outcome,
    byte Level);
