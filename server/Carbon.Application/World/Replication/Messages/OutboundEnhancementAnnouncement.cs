// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Application.World.Replication.Messages;

internal readonly record struct OutboundEnhancementAnnouncement(
    int RecipientsOffset,
    int RecipientsCount,
    string PlayerName,
    ushort ItemId,
    EnhancementOutcome Outcome,
    byte Level);
