// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Contracts.Common.Discovery;
using Carbon.Runtime.Networking;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Lifecycle.Singleplayer;

/// <summary>
/// Calls an open world to the networks near it, at once and then every <see cref="LanCall.Interval"/> (ADR-203 D10).
/// Nothing is sent after <see cref="Stop"/> returns.
/// </summary>
/// <param name="describe">What the world is at this moment.</param>
/// <param name="wire">Where the calls go.</param>
/// <param name="time">What times the calls.</param>
/// <param name="logger">Where a call that cannot be made is said.</param>
internal sealed class LanWorldBeacon(Func<LanCall> describe, ILanBeaconWire wire, TimeProvider time, ILogger logger) : IDisposable
{
    private readonly Lock _gate = new();
    private readonly byte[] _datagram = new byte[LanCall.MaxBytes];
    private ITimer? _next;
    private int _round;
    private bool _calling;
    private bool _over;
    private bool _failed;

    /// <summary>Calls from now on; nothing changes when it calls already, or after <see cref="Dispose"/>.</summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_calling || _over)
            {
                return;
            }

            _calling = true;
            this.CallLocked(++_round);
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _calling = false;
            _next?.Dispose();
            _next = null;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_over)
            {
                return;
            }

            _over = true;
            this.Stop();
            wire.Dispose();
        }
    }

    // One timer for one call: a call that was due when the door shut finds its round over.
    private void CallLocked(int round)
    {
        if (!_calling || round != _round)
        {
            return;
        }

        _next?.Dispose();
        try
        {
            LanCall call = describe();
            wire.Send(_datagram.AsSpan(0, LanCallCodec.Write(in call, _datagram)));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The world plays on without being heard; it is said once.
            if (!_failed)
            {
                _failed = true;
                logger.LogWarning(ex, "The open world cannot be called to the local network.");
            }
        }

        _next = time.CreateTimer(
            static state =>
            {
                (LanWorldBeacon caller, int due) = ((LanWorldBeacon, int))state!;
                lock (caller._gate)
                {
                    caller.CallLocked(due);
                }
            },
            (this, round),
            LanCall.Interval,
            Timeout.InfiniteTimeSpan);
    }
}
