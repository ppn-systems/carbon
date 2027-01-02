// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Arenas;

/// <summary>
/// What a tick of a tower or rift world leaves for after it: the moves home of the players who are done there, and a
/// save of their progress. A move that failed can be queued again a little later. Call under the world lock unless said
/// otherwise.
/// </summary>
internal sealed class ArenaWayHome
{
    private readonly HashSet<ulong> _sentOut = new();

    // Queued or on its way: Forget leaves these, so one connection never has two moves.
    private readonly HashSet<ulong> _underway = new();

    // The tick before which a connection whose move failed is not sent again.
    private readonly Dictionary<ulong, ulong> _retryAt = new();

    // The one thing a move touches from outside the world lock.
    private readonly ConcurrentQueue<(ulong ConnectionId, bool Failed)> _ended = new();
    private ulong _tick;
    private ulong _retryTicks;
    private ILogger? _logger;
    private List<ulong> _pendingReturns = new(4);
    private List<ulong> _dispatchReturns = new(4);
    private bool _pendingSave;
    private bool _dispatchSave;
    private Func<ulong, Task<OpStatus>>? _returnCallback;

    /// <param name="callback">Moves one connection home and says how that went.</param>
    /// <param name="retryTicks">The ticks from a failed move to the next.</param>
    /// <param name="logger">Gets each failed move.</param>
    public void SetReturnCallback(Func<ulong, Task<OpStatus>> callback, ulong retryTicks, ILogger? logger)
    {
        _returnCallback = callback;
        _retryTicks = retryTicks;
        _logger = logger;
    }

    /// <summary>Queues the move home of a player who is done here, once until it fails or they are forgotten.</summary>
    /// <returns>Whether this call queued it.</returns>
    public bool SendOut(ulong connectionId)
    {
        if (_underway.Contains(connectionId) ||
            (_retryAt.TryGetValue(connectionId, out ulong retryAt) && _tick < retryAt) ||
            !_sentOut.Add(connectionId))
        {
            return false;
        }

        _ = _retryAt.Remove(connectionId);
        _ = _underway.Add(connectionId);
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
        _tick++;
        while (_ended.TryDequeue(out (ulong ConnectionId, bool Failed) move))
        {
            _ = _underway.Remove(move.ConnectionId);
            if (move.Failed)
            {
                _ = _sentOut.Remove(move.ConnectionId);
                _retryAt[move.ConnectionId] = _tick + _retryTicks;
            }
        }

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
            _ = this.MoveAsync(_dispatchReturns[i]);
        }

        _dispatchReturns.Clear();
        bool save = _dispatchSave;
        _dispatchSave = false;
        return save;
    }

    // Runs outside the world lock: the next swap takes what it says here.
    private async Task MoveAsync(ulong connectionId)
    {
        if (_returnCallback is null)
        {
            return;
        }

        bool failed = true;
        try
        {
            OpStatus status = await _returnCallback(connectionId).ConfigureAwait(false);
            failed = status != OpStatus.Ok;
            if (failed)
            {
                _logger?.LogWarning("Taking connection {ConnectionId} home from an arena failed with {Status}.", connectionId, status);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger?.LogError(ex, "Taking connection {ConnectionId} home from an arena threw.", connectionId);
        }
        finally
        {
            _ended.Enqueue((connectionId, failed));
        }
    }
}
