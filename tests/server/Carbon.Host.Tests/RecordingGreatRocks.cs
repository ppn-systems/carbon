// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Props;

namespace Carbon.Host.Tests;

/// <summary>Records the great rocks that were opened.</summary>
internal sealed class RecordingGreatRocks : IGreatRocks
{
    public List<(PlayerState? Breaker, int TileX, int TileY)> Opened { get; } = [];

    void IGreatRocks.Opened(PlayerState? breaker, int tileX, int tileY) => this.Opened.Add((breaker, tileX, tileY));
}
