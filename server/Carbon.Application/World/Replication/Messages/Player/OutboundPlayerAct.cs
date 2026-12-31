// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Application.World.Replication.Messages.Player;

internal readonly record struct OutboundPlayerAct(
    int RecipientsOffset,
    int RecipientsCount,
    ulong NetworkId,
    PlayerAct Act,
    ushort ItemId,
    float AimX,
    float AimY);
