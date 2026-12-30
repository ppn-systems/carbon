// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Application.World.War.Arena;

/// <summary>The moves between worlds the wars ask for, until they are taken after the tick. Only used under the war world's lock.</summary>
internal sealed class GuildWarDepartures
{
    private readonly List<GuildWarMove> _moves = new(32);

    /// <summary>Queues a move.</summary>
    public void Add(in GuildWarMove move) => _moves.Add(move);

    /// <summary>Takes the queued moves (call under the world lock).</summary>
    public void TakeMovesLocked(List<GuildWarMove> output)
    {
        output.AddRange(_moves);
        _moves.Clear();
    }
}
