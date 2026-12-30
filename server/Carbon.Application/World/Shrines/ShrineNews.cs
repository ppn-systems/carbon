// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Scene;
using Carbon.Contracts.Maps.Shrines;

namespace Carbon.Application.World.Shrines;

/// <summary>Tells a player where their prayer stands and which shrines they used today. Call under the world lock.</summary>
internal sealed class ShrineNews(ShrineRules rules, OutboundTickBuffer outbound) : IShrineSnapshots
{
    /// <summary>Tells a player which shrines they used today.</summary>
    public void SendSnapshotLocked(PlayerState state) => this.QueueStatusLocked(state, ShrinePhase.Snapshot);

    public void QueueStatusLocked(PlayerState state, ShrinePhase phase)
    {
        int today = rules.Today;
        string[] tiles = state.Shrines.Day == today && !string.IsNullOrEmpty(state.Shrines.Tiles) ? state.Shrines.Tiles.Split(';') : [];
        ShrineTileWire[] used = new ShrineTileWire[tiles.Length];
        for (int i = 0; i < tiles.Length; i++)
        {
            int comma = tiles[i].IndexOf(',', StringComparison.Ordinal);
            used[i] = new ShrineTileWire
            {
                TileX = int.Parse(tiles[i].AsSpan(0, comma), CultureInfo.InvariantCulture),
                TileY = int.Parse(tiles[i].AsSpan(comma + 1), CultureInfo.InvariantCulture),
            };
        }

        outbound.Pending.ShrineStatuses.Add(new OutboundShrineStatus(state.Session.ConnectionId, phase, used));
    }
}
