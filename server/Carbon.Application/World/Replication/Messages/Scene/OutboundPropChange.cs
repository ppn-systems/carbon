// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;

namespace Carbon.Application.World.Replication.Messages.Scene;

internal readonly record struct OutboundPropChange(
    int RecipientsOffset,
    int RecipientsCount,
    int TileX,
    int TileY,
    float Durability,
    bool IsDestroyed,
    TreeGrowthStage GrowthStage = TreeGrowthStage.Mature);
