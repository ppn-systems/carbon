// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Replication;

/// <summary>Who is near enough to a place to be told what happens there. Called only under the world lock.</summary>
internal sealed class AreaOfInterest : INearbyViewers
{
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly OutboundTickBuffer _outbound;
    private readonly float _viewRadius;
    private readonly float _tileSize;
    private readonly List<ulong> _scratch = new(64);

    /// <summary>Initializes a new instance of the <see cref="AreaOfInterest"/> class.</summary>
    public AreaOfInterest(PlayerRegistry players, WorldSimulation simulation, OutboundTickBuffer outbound, float viewRadius, float tileSize)
    {
        _players = players;
        _simulation = simulation;
        _outbound = outbound;
        _viewRadius = viewRadius;
        _tileSize = tileSize;
    }

    /// <summary>Fills <paramref name="output"/> with the connections that see <paramref name="target"/>.</summary>
    public void CollectViewers(Vector2 target, List<ulong> output)
    {
        output.Clear();
        float radiusSq = (_viewRadius + (_tileSize * 2f)) * (_viewRadius + (_tileSize * 2f));
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if (!_simulation.Entities.HasTransform(state.Entity))
            {
                continue;
            }

            if (Vector2.DistanceSquared(_simulation.Entities.GetTransform(state.Entity).Position, target) <= radiusSq)
            {
                output.Add(kvp.Key);
            }
        }
    }

    /// <summary>Fills <paramref name="output"/> with the connections that see the middle of the tile.</summary>
    public void CollectTileViewers(int tileX, int tileY, List<ulong> output)
    {
        Vector2 target = new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
        this.CollectViewers(target, output);
    }

    /// <summary>Appends the viewers of the tile to the tick's recipient column and returns the range.</summary>
    public (int Offset, int Count) AppendTileRecipients(int tileX, int tileY)
    {
        this.CollectTileViewers(tileX, tileY, _scratch);
        int offset = _outbound.Pending.Recipients.Count;
        int count = _scratch.Count;
        for (int i = 0; i < count; i++)
        {
            _outbound.Pending.Recipients.Add(_scratch[i]);
        }

        return (offset, count);
    }

    /// <summary>Copies the viewers of the tile into a stack or pooled buffer (zero steady-state allocation).</summary>
    public void SnapshotTileViewers(int tileX, int tileY, ref PostLockBuffer<ulong> buffer)
    {
        this.CollectTileViewers(tileX, tileY, _scratch);
        buffer.CopyFrom(_scratch);
    }

    /// <summary>Copies the connections near the player into a stack or pooled buffer (zero steady-state allocation).</summary>
    public void SnapshotNearby(PlayerState state, ref PostLockBuffer<ulong> buffer)
    {
        if (!_simulation.Entities.HasTransform(state.Entity))
        {
            buffer.Dispose();
            return;
        }

        this.CollectViewers(_simulation.Entities.GetTransform(state.Entity).Position, _scratch);
        buffer.CopyFrom(_scratch);
    }

    /// <summary>Copies every connection of the world into the buffer.</summary>
    public void SnapshotEveryone(ref PostLockBuffer<ulong> buffer)
    {
        _scratch.Clear();
        foreach (ulong connection in _players.ConnectionIds)
        {
            _scratch.Add(connection);
        }

        buffer.CopyFrom(_scratch);
    }
}
