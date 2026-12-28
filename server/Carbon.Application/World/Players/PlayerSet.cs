// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Application.World.Players;

/// <summary>Some of the characters of a world, to go over without a change to them.</summary>
internal readonly struct PlayerSet(Dictionary<ulong, PlayerState> byConnection)
{
    public Dictionary<ulong, PlayerState>.ValueCollection Values => byConnection.Values;

    public Dictionary<ulong, PlayerState>.Enumerator GetEnumerator() => byConnection.GetEnumerator();
}
