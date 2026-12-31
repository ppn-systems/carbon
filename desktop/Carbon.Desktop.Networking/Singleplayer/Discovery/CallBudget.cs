// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Networking.Singleplayer.Discovery;

/// <summary>
/// How many datagrams are looked at in a second (ADR-203 D12). Worlds call once in two seconds, so what is over is a
/// flood, which is thrown away before anything is made from it.
/// </summary>
/// <param name="time">What the seconds are counted with.</param>
internal sealed class CallBudget(TimeProvider time)
{
    public const int PerSecond = 64;

    private long _since;
    private int _taken;

    /// <summary>Takes one datagram's share of this second; <see langword="false"/> when it is used up.</summary>
    public bool TryTake()
    {
        if (_taken == 0 || time.GetElapsedTime(_since) >= TimeSpan.FromSeconds(1))
        {
            _since = time.GetTimestamp();
            _taken = 0;
        }

        if (_taken >= PerSecond)
        {
            return false;
        }

        _taken++;
        return true;
    }
}
