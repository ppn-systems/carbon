// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;

namespace Carbon.Application.World.Replication.Messages;

internal readonly record struct OutboundPropChange(
    int RecipientsOffset,
    int RecipientsCount,
    int TileX,
    int TileY,
    float Durability,
    bool IsDestroyed,
    TreeGrowthStage GrowthStage = TreeGrowthStage.Mature);
