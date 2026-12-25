// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Networking.Replication;
using Carbon.Maps.Generators;

namespace Carbon.Desktop.Networking.Bounties;

/// <summary>The bounty boards' day and hour (<see cref="BountyCalendar"/>) by the client's server time.</summary>
/// <param name="clock">The server's time.</param>
/// <param name="online">Whether a world is loaded and the connection is up; without it nothing is known.</param>
internal sealed class BountyClock(ServerClock clock, Func<bool> online)
{
    private readonly ServerClock _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly Func<bool> _online = online ?? throw new ArgumentNullException(nameof(online));

    /// <summary>Gets the boards' day, or <see langword="null"/>.</summary>
    public int? Day => this.Tick is ulong tick ? BountyCalendar.Day(tick, _clock.TickRate) : null;

    /// <summary>Gets the hour of that day, or <see langword="null"/>.</summary>
    public float? Hour => this.Tick is ulong tick ? BountyCalendar.Hour(tick, _clock.TickRate) : null;

    private ulong? Tick =>
        _online() && _clock.TickRate != 0 ? (ulong)Math.Max(0L, (long)Math.Round(_clock.Time * _clock.TickRate)) : null;
}
