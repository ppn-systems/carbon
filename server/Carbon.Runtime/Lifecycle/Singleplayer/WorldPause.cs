// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Runtime.Lifecycle.Ticking;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Lifecycle.Singleplayer;

/// <summary>
/// The pause of a local world (ADR-199). Any thread asks; the tick loop takes a <see cref="TickVerdict"/> once per period.
/// A world with a second player in it, or one that is open to others (ADR-203 D8), does not pause.
/// </summary>
/// <param name="playersInWorld">How many players the worlds hold now.</param>
/// <param name="isOpen">Whether others may come in now.</param>
/// <param name="logger">Logger.</param>
internal sealed class WorldPause(Func<int> playersInWorld, Func<bool> isOpen, ILogger logger)
{
    // The first of these periods answers what had arrived when the wish did, the second what was still on its way.
    internal const int SettleSteps = 2;

    private volatile bool _wanted;
    private int _settled;
    private bool _refused;

    /// <summary>Asks for the pause, or ends it.</summary>
    public void Request(bool paused) => _wanted = paused;

    /// <summary>Gets what this period does. Called by the tick loop only.</summary>
    public TickVerdict Next()
    {
        if (!_wanted)
        {
            _settled = 0;
            _refused = false;
            return TickVerdict.Step;
        }

        if (isOpen() || playersInWorld() > 1)
        {
            if (!_refused)
            {
                _refused = true;
                logger.LogWarning("The world is not paused: others are in it, or may come.");
            }

            _settled = 0;
            return TickVerdict.Step;
        }

        if (_settled >= SettleSteps)
        {
            return TickVerdict.Skip;
        }

        _settled++;
        return _settled == SettleSteps ? TickVerdict.StepAndSave : TickVerdict.Step;
    }
}
