// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Carbon.Application.World.Duels;

/// <summary>The invitations and running duels of a world; a player is in at most one. Only touched under the world lock.</summary>
/// <param name="tickRate">World ticks per second.</param>
internal sealed class DuelTable(ushort tickRate)
{
    private readonly Dictionary<ulong, ActiveDuel> _byConnection = new(8);
    private readonly List<ActiveDuel> _duels = new(8);
    private uint _nextId;

    /// <summary>Gets the number of invitations and running duels.</summary>
    public int Count => _duels.Count;

    /// <summary>Gets an invitation or duel, oldest first.</summary>
    public ActiveDuel this[Index index] => _duels[index];

    /// <summary>Gets whether the player is in an invitation or duel.</summary>
    public bool IsTaken(ulong connectionId) => _byConnection.ContainsKey(connectionId);

    /// <summary>Gets the player's invitation or duel.</summary>
    public bool TryGet(ulong connectionId, [NotNullWhen(true)] out ActiveDuel? duel) => _byConnection.TryGetValue(connectionId, out duel);

    /// <summary>Records a new invitation.</summary>
    public ActiveDuel Invite(ulong challenger, ulong invited, ulong now)
    {
        ActiveDuel duel = new(++_nextId == 0 ? ++_nextId : _nextId, challenger, invited, now, tickRate);
        _duels.Add(duel);
        _byConnection[challenger] = duel;
        _byConnection[invited] = duel;
        return duel;
    }

    /// <summary>Takes a duel out.</summary>
    public void Remove(ActiveDuel duel)
    {
        _ = _byConnection.Remove(duel.ConnectionOf(0));
        _ = _byConnection.Remove(duel.ConnectionOf(1));
        _ = _duels.Remove(duel);
    }
}
