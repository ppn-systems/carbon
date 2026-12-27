// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Farming;

/// <summary>The plots of a chunk, for a player near enough to ask for it. Takes the world lock.</summary>
internal sealed class PlotChunkState
{
    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly FarmPlotBook _book;
    private readonly FieldClimate _climate;
    private readonly PlotNews _news;
    private readonly float _tileSize;

    public PlotChunkState(
        Lock gate, PlayerRegistry players, WorldSimulation simulation, FarmPlotBook book, FieldClimate climate, PlotNews news, float tileSize)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _book = book;
        _climate = climate;
        _news = news;
        _tileSize = tileSize;
    }

    public bool TryPopulate(ulong connectionId, int chunkX, int chunkY, int start, FarmPlotsChangedEvent packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                !_simulation.Entities.HasTransform(state.Entity) || !_book.TryGetChunk(chunkX, chunkY, out List<FarmPlot> plots) ||
                start >= plots.Count)
            {
                return false;
            }

            Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
            if (Math.Abs((long)chunkX - Chunk2D.ToChunkCoord((int)MathF.Floor(position.X / _tileSize))) > AuthoritativeWorld.ChunkRequestReach ||
                Math.Abs((long)chunkY - Chunk2D.ToChunkCoord((int)MathF.Floor(position.Y / _tileSize))) > AuthoritativeWorld.ChunkRequestReach)
            {
                return false;
            }

            int count = Math.Min(FarmPlotsChangedEvent.MaxPlots, plots.Count - start);
            packet.TileXs = new int[count];
            packet.TileYs = new int[count];
            packet.Crops = new byte[count];
            packet.PlotFlags = new byte[count];
            packet.GrownSeconds = new int[count];
            packet.WateredSeconds = new int[count];
            long now = _climate.UtcSeconds;
            for (int i = 0; i < count; i++)
            {
                FarmPlotSnapshot plot = _news.SnapshotOf(plots[start + i], now);
                packet.TileXs[i] = plot.TileX;
                packet.TileYs[i] = plot.TileY;
                packet.Crops[i] = plot.Crop;
                packet.PlotFlags[i] = plot.Flags;
                packet.GrownSeconds[i] = plot.GrownSeconds;
                packet.WateredSeconds[i] = plot.WateredSeconds;
            }

            return true;
        }
    }
}
