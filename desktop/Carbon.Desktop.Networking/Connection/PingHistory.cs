// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>
/// The pings of the last minute and what they come to. It keeps and computes; it neither asks nor reads a clock. Its
/// caller serializes its calls.
/// </summary>
internal sealed class PingHistory
{
    /// <summary>How long a ping counts.</summary>
    public static readonly TimeSpan Span = TimeSpan.FromSeconds(60);

    private const int Capacity = 64;
    private const int Median = 3;
    private const double LostMark = -1d;

    private readonly (DateTimeOffset At, double Milliseconds)[] _pings = new (DateTimeOffset, double)[Capacity];
    private int _first;
    private int _count;

    /// <summary>Forgets every ping.</summary>
    public void Clear() => _count = 0;

    /// <summary>Keeps an answer that came at <paramref name="at"/>.</summary>
    public void Answered(DateTimeOffset at, double milliseconds) => this.Add(at, Math.Max(0d, milliseconds));

    /// <summary>Keeps a ping that got no answer in time.</summary>
    public void Lost(DateTimeOffset at) => this.Add(at, LostMark);

    /// <summary>Drops the pings older than <see cref="Span"/> at <paramref name="now"/>; <see langword="true"/> when one was dropped.</summary>
    public bool Expire(DateTimeOffset now)
    {
        bool dropped = false;
        while (_count > 0 && now - _pings[_first].At > Span)
        {
            _first = (_first + 1) % Capacity;
            _count--;
            dropped = true;
        }

        return dropped;
    }

    /// <summary>Gets what the kept pings come to.</summary>
    public PingReading Reading()
    {
        Span<double> latest = stackalloc double[Median];
        int recent = 0;
        int answered = 0;
        int lost = 0;
        double sum = 0d;
        double worst = 0d;
        for (int i = 0; i < _count; i++)
        {
            double ms = _pings[(_first + i) % Capacity].Milliseconds;
            if (ms < 0d)
            {
                lost++;
            }
            else
            {
                answered++;
                sum += ms;
                worst = Math.Max(worst, ms);
            }

            // Of the last three pings, those that answered.
            if (i >= _count - Median && ms >= 0d)
            {
                latest[recent++] = ms;
            }
        }

        int average = answered == 0 ? 0 : Whole(sum / answered);
        if (recent == 0)
        {
            return new PingReading(PingState.Unknown, 0, average, Whole(worst), lost);
        }

        latest[..recent].Sort();
        double middle = recent % 2 == 1 ? latest[recent / 2] : (latest[(recent / 2) - 1] + latest[recent / 2]) / 2d;
        return new PingReading(PingState.Measured, Whole(middle), average, Whole(worst), lost);
    }

    private static int Whole(double milliseconds) => (int)Math.Round(milliseconds, MidpointRounding.AwayFromZero);

    private void Add(DateTimeOffset at, double milliseconds)
    {
        if (_count == Capacity)
        {
            _first = (_first + 1) % Capacity;
            _count--;
        }

        _pings[(_first + _count) % Capacity] = (at, milliseconds);
        _count++;
    }
}
