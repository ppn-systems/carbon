// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// The time a world has lived (ADR-199 D5): another clock's time without the stretches the world stood still. A countdown
/// of something the server counts in ticks reads this one. Any thread reads it.
/// </summary>
/// <param name="inner">The clock underneath.</param>
public sealed class PausableClock(TimeProvider inner) : TimeProvider
{
    private readonly TimeProvider _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly Lock _gate = new();
    private long _heldSince;
    private long _lost;
    private DateTimeOffset _utcHeldSince;
    private TimeSpan _utcLost;
    private bool _held;

    /// <summary>Gets whether the clock stands.</summary>
    public bool IsHeld
    {
        get
        {
            lock (_gate)
            {
                return _held;
            }
        }
    }

    /// <inheritdoc/>
    public override long TimestampFrequency => _inner.TimestampFrequency;

    /// <summary>Stops the clock, or lets it go on from where it stood.</summary>
    /// <returns>How long it stood, on the clock underneath; zero unless this ended a stop.</returns>
    public TimeSpan Hold(bool held)
    {
        lock (_gate)
        {
            if (held == _held)
            {
                return TimeSpan.Zero;
            }

            _held = held;
            if (held)
            {
                _heldSince = _inner.GetTimestamp();
                _utcHeldSince = _inner.GetUtcNow();
                return TimeSpan.Zero;
            }

            long now = _inner.GetTimestamp();
            TimeSpan stood = _inner.GetElapsedTime(_heldSince, now);
            _lost += now - _heldSince;
            _utcLost += _inner.GetUtcNow() - _utcHeldSince;
            return stood;
        }
    }

    /// <inheritdoc/>
    public override long GetTimestamp()
    {
        lock (_gate)
        {
            return (_held ? _heldSince : _inner.GetTimestamp()) - _lost;
        }
    }

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow()
    {
        lock (_gate)
        {
            return (_held ? _utcHeldSince : _inner.GetUtcNow()) - _utcLost;
        }
    }
}
