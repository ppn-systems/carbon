// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Activities.Runs;

namespace Carbon.Desktop.Hud.Activities.Bounties;

/// <summary>
/// Asks for the fresh board once when the boards' day changes (ADR-077 D4), and only when yesterday's offers would still
/// be on screen: the board is open and holds no contract. A board with a contract waits for it.
/// </summary>
/// <param name="bounties">The boards the fresh one is asked from.</param>
/// <param name="delaySeconds">How long to wait, so that players do not all ask at once.</param>
internal sealed class BountyDayWatch(IBountySession bounties, Func<double>? delaySeconds = null)
{
    /// <summary>The longest wait before asking.</summary>
    public const double MaxDelaySeconds = 10.0;

    private readonly IBountySession _bounties = bounties ?? throw new ArgumentNullException(nameof(bounties));

    // At least a second: the client's clock may run a little ahead of the server's.
    private readonly Func<double> _delaySeconds = delaySeconds ?? (static () => 1.0 + (Random.Shared.NextDouble() * (MaxDelaySeconds - 1.0)));
    private int? _day;
    private double? _askAt;

    /// <summary>Follows the day, once per frame.</summary>
    /// <param name="boardOpen">Whether the board is on screen.</param>
    /// <param name="now">A monotonic clock in seconds.</param>
    public void Update(bool boardOpen, double now)
    {
        if (_bounties.ClockDay is not int day)
        {
            return;
        }

        if (_day is int last && day > last && boardOpen && !_bounties.Board.HasActiveContract)
        {
            _askAt = now + _delaySeconds();
        }

        _day = day;
        if (now >= _askAt)
        {
            _askAt = null;
            _ = _bounties.TryQuery();
        }
    }
}
