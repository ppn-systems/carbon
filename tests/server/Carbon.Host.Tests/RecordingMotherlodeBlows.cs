// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Props;
using Carbon.Maps.Props;

namespace Carbon.Host.Tests;

/// <summary>Records the blows a strike hands to the motherlodes.</summary>
internal sealed class RecordingMotherlodeBlows : IMotherlodeBlows
{
    public List<(int TileX, int TileY, float Before, float After)> Blows { get; } = [];

    public List<(int TileX, int TileY)> Clears { get; } = [];

    public void Struck(PlayerState state, int tileX, int tileY, in MapProp before, in MapProp after) =>
        this.Blows.Add((tileX, tileY, before.Destructibility.CurrentDurability, after.Destructibility.CurrentDurability));

    public void Cleared(int tileX, int tileY) => this.Clears.Add((tileX, tileY));
}
