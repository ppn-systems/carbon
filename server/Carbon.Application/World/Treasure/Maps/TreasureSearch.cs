// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Application.World.Treasure.Maps;

/// <summary>A used map whose hiding place is being chosen.</summary>
internal sealed class TreasureSearch
{
    public required ulong ConnectionId { get; init; }

    public required uint MapItemId { get; init; }

    public required byte Tier { get; init; }

    public required int PlayerX { get; init; }

    public required int PlayerY { get; init; }

    public required ulong ReadyTick { get; init; }

    public required Task<(int X, int Y)?> Site { get; set; }

    public int Attempts { get; set; }
}
