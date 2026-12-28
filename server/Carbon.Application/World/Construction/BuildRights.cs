// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Persistence;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction;

/// <summary>
/// The build and door rights of a server (ADR-046 D3, D6), shared by its worlds, and the changes the store does not hold
/// yet. Only the last change of a pair waits, and one save runs at a time, so the store ends with the owner's last word
/// also after a failed write. Thread-safe; its gate is a leaf.
/// </summary>
internal sealed class BuildRights(Household household)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<(ulong OwnerId, ulong GuestId), (bool Allow, ulong Change)> _unsaved = [];
    private readonly FlushTurns _saves = new();
    private ulong _changes;

    /// <summary>Gets whose a character's things are.</summary>
    public Household Household { get; } = household;

    /// <summary>Gets the rights as they are now.</summary>
    public BuildPermissionTable Table { get; } = new();

    /// <summary>Gives or takes a right and keeps it for the next save.</summary>
    public void Set(ulong ownerId, ulong guestId, bool allow)
    {
        lock (_gate)
        {
            if (allow)
            {
                this.Table.Grant(ownerId, guestId);
            }
            else
            {
                _ = this.Table.Revoke(ownerId, guestId);
            }

            _unsaved[(ownerId, guestId)] = (allow, ++_changes);
        }
    }

    /// <summary>Stores every waiting change; a change that fails is added to <paramref name="failures"/> and waits on.</summary>
    public Task SaveAsync(IBuildPermissionStore store, List<Exception> failures, CancellationToken ct)
    {
        lock (_gate)
        {
            // Nothing waits: a flush must not queue behind another world's for nothing.
            if (_unsaved.Count == 0)
            {
                return Task.CompletedTask;
            }
        }

        return _saves.RunAsync(token => this.WriteAsync(store, failures, token), ct);
    }

    private async Task WriteAsync(IBuildPermissionStore store, List<Exception> failures, CancellationToken ct)
    {
        KeyValuePair<(ulong OwnerId, ulong GuestId), (bool Allow, ulong Change)>[] waiting;
        lock (_gate)
        {
            waiting = [.. _unsaved];
        }

        foreach (((ulong OwnerId, ulong GuestId) pair, (bool allow, ulong change)) in waiting)
        {
            try
            {
                if (allow)
                {
                    await store.GrantAsync(pair.OwnerId, pair.GuestId, ct).ConfigureAwait(false);
                }
                else
                {
                    await store.RevokeAsync(pair.OwnerId, pair.GuestId, ct).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                failures.Add(ex);
                continue;
            }

            lock (_gate)
            {
                if (_unsaved.TryGetValue(pair, out (bool Allow, ulong Change) now) && now.Change == change)
                {
                    _ = _unsaved.Remove(pair);
                }
            }
        }
    }
}
