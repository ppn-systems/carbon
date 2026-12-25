// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;

namespace Carbon.Desktop.Gameplay.Bounties;

/// <summary>
/// Asks for the fresh board once when the game day changes (ADR-077 D4: yesterday's contracts are gone), and only when
/// yesterday's would still be on screen: a contract in the tracker, or the board open.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="delaySeconds">How long to wait, so that players do not all ask at once.</param>
internal sealed class BountyDayWatch(IWorldSession session, Func<double>? delaySeconds = null)
{
    /// <summary>The longest wait before asking.</summary>
    public const double MaxDelaySeconds = 10.0;

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));

    // At least a second: the client's clock may run a little ahead of the server's.
    private readonly Func<double> _delaySeconds = delaySeconds ?? (static () => 1.0 + (Random.Shared.NextDouble() * (MaxDelaySeconds - 1.0)));
    private int? _day;
    private double? _askAt;

    /// <summary>Follows the day, once per frame.</summary>
    /// <param name="boardOpen">Whether the board is on screen.</param>
    /// <param name="tile">The tile of the open board.</param>
    /// <param name="now">A monotonic clock in seconds.</param>
    public void Update(bool boardOpen, (int X, int Y) tile, double now)
    {
        if (_session.AuthoritativeDayNumber is not int day)
        {
            return;
        }

        if (_day is int last && day > last && (boardOpen || _session.Bounties.Board.HasActiveContract))
        {
            _askAt = now + _delaySeconds();
        }

        _day = day;
        if (now >= _askAt)
        {
            _askAt = null;
            _ = _session.Bounties.TryQuery(tile.X, tile.Y);
        }
    }
}
