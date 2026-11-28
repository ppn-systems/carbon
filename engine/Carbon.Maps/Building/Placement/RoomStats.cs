// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Placement;

/// <summary>
/// Summary of an enclosed room's interior contents and functional classification (ADR-046 D4).
/// </summary>
public readonly record struct RoomStats(
    bool IsEnclosed,
    int AreaTiles,
    RoomRole Role,
    int BedCount,
    int StationCount,
    int StoveCount,
    int StorageCount,
    int FloorCount);
