// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Carbon.Application.World.Arenas;

/// <summary>
/// What a tick of a tower or rift world leaves for after it: the moves home of the players who are done there, and a
/// save of their progress. Call under the world lock unless said otherwise.
/// </summary>
internal sealed class ArenaWayHome
{
    private readonly HashSet<ulong> _sentOut = new();
    private List<ulong> _pendingReturns = new(4);
    private List<ulong> _dispatchReturns = new(4);
    private bool _pendingSave;
    private bool _dispatchSave;
    private Func<ulong, Task>? _returnCallback;

    public void SetReturnCallback(Func<ulong, Task> callback) => _returnCallback = callback;

    /// <summary>Queues the move home of a player who is done here, once.</summary>
    /// <returns>Whether this call queued it.</returns>
    public bool SendOut(ulong connectionId)
    {
        if (!_sentOut.Add(connectionId))
        {
            return false;
        }

        _pendingReturns.Add(connectionId);
        return true;
    }

    /// <summary>The connection arrived or left, so it can be sent out again.</summary>
    public void Forget(ulong connectionId) => _ = _sentOut.Remove(connectionId);

    /// <summary>Asks for arena progress to be stored after this tick.</summary>
    public void RequestProgressSave() => _pendingSave = true;

    /// <summary>Hands what this tick queued to the dispatch side. Call under the world lock.</summary>
    public void SwapLocked()
    {
        (_dispatchReturns, _pendingReturns) = (_pendingReturns, _dispatchReturns);
        _pendingReturns.Clear();
        (_dispatchSave, _pendingSave) = (_pendingSave, false);
    }

    /// <summary>Starts the queued moves home. Call after the world lock is released.</summary>
    /// <returns>Whether progress should be stored now.</returns>
    public bool Dispatch()
    {
        for (int i = 0; i < _dispatchReturns.Count; i++)
        {
            _ = _returnCallback?.Invoke(_dispatchReturns[i]);
        }

        _dispatchReturns.Clear();
        bool save = _dispatchSave;
        _dispatchSave = false;
        return save;
    }
}
