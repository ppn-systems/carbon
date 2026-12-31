// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Players.Activities;

/// <summary>
/// The pauses one builder has been told, by site, so that going from one frame to another and back repeats nothing. It
/// holds as many as a builder has frames in hand and allocates nothing after it is made; the oldest makes way.
/// </summary>
internal sealed class PauseMemory
{
    private readonly (int X, int Y, BuildOutcomeCode Cause)[] _told = new (int, int, BuildOutcomeCode)[BuilderBacklog.Capacity + 1];
    private int _count;
    private int _oldest;

    /// <summary>Remembers the pause of the site; returns false when the builder was already told this cause.</summary>
    public bool TryNote(int x, int y, BuildOutcomeCode cause)
    {
        int at = this.IndexOf(x, y);
        if (at >= 0 && _told[at].Cause == cause)
        {
            return false;
        }

        if (at < 0)
        {
            if (_count < _told.Length)
            {
                at = _count++;
            }
            else
            {
                at = _oldest;
                _oldest = (_oldest + 1) % _told.Length;
            }
        }

        _told[at] = (x, y, cause);
        return true;
    }

    /// <summary>Work went on at the site: its next pause is told again.</summary>
    public void Forget(int x, int y)
    {
        int at = this.IndexOf(x, y);
        if (at >= 0)
        {
            // Ok is never a cause of a pause, so the entry matches no later one.
            _told[at].Cause = BuildOutcomeCode.Ok;
        }
    }

    /// <summary>Forgets every site.</summary>
    public void Clear()
    {
        Array.Clear(_told);
        _count = 0;
        _oldest = 0;
    }

    private int IndexOf(int x, int y)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_told[i].X == x && _told[i].Y == y)
            {
                return i;
            }
        }

        return -1;
    }
}
