// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Concurrent;
using System.Threading;
using Carbon.Abstractions.World;

namespace Carbon.Application.World.Sessions;

/// <summary>
/// Tells the observers who entered and who left, in the order it was written down. It is written down while the gate of
/// the sessions is held and told after it, so no observer runs under the gate.
/// </summary>
/// <param name="isBound">Whether a connection plays in a world now: an arrival of one that does not is not told.</param>
/// <param name="observer">Who is told.</param>
internal sealed class PresenceAnnouncer(Func<ulong, bool> isBound, Late<IPlayerPresenceObserver> observer)
{
    private readonly ConcurrentQueue<Change> _changes = new();
    private readonly Lock _telling = new();

    /// <summary>Writes down an arrival. Call under the gate of the sessions.</summary>
    public void Entered(ulong connectionId, Guid characterId, string characterName, ulong networkId, ulong power, byte classId) =>
        _changes.Enqueue(new Change(connectionId, new Arrival(characterId, characterName, networkId, power, classId)));

    /// <summary>Writes down a departure. Call under the gate of the sessions.</summary>
    public void Left(ulong connectionId) => _changes.Enqueue(new Change(connectionId, null));

    /// <summary>
    /// Tells what is written down. Call without the gate. When it returns, what the caller wrote down is told, unless the
    /// caller is an observer being told: then it follows as soon as that observer returns.
    /// </summary>
    public void Tell()
    {
        if (_telling.IsHeldByCurrentThread)
        {
            return;
        }

        lock (_telling)
        {
            while (_changes.TryDequeue(out Change change))
            {
                if (change.Arrival is not { } arrival)
                {
                    observer.OrNull?.OnPlayerLeft(change.ConnectionId);
                }
                else if (isBound(change.ConnectionId))
                {
                    observer.OrNull?.OnPlayerEntered(
                        change.ConnectionId, arrival.CharacterId, arrival.Name, arrival.NetworkId, arrival.Power, arrival.ClassId);
                }
            }
        }
    }

    private readonly record struct Change(ulong ConnectionId, Arrival? Arrival);

    private sealed record Arrival(Guid CharacterId, string Name, ulong NetworkId, ulong Power, byte ClassId);
}
