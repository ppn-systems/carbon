// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Replication.Messages;

internal readonly record struct OutboundStructureChange(
    int RecipientsOffset,
    int RecipientsCount,
    int TileX,
    int TileY,
    byte StructureType,
    byte DoorState,
    bool IsDamaged = false);
