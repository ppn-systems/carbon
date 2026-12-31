// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Replication.Messages.Scene;

internal readonly record struct OutboundConstructionChange(
    int RecipientsOffset,
    int RecipientsCount,
    int TileX,
    int TileY,
    byte StructureType,
    byte Rotation,
    byte Stage,
    byte Size,
    float Progress,
    bool IsDeconstruction);
