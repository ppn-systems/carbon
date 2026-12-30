// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>
/// The clock of the wind: it runs on frame time and follows the server's time, so that clients which started apart see
/// one wind. A gap of more than a second (entry, a journey) is jumped; a smaller one is closed slowly and the clock never
/// runs backwards for it. It wraps after <see cref="Period"/> seconds, which keeps a float exact.
/// </summary>
internal sealed class WindClock
{
    /// <summary>The seconds after which the clock starts over; every wave of the wind turns whole in it.</summary>
    public const float Period = 3600f;

    // Above this gap the clock jumps.
    private const double Jump = 1.0;

    // The share of a frame's time by which a smaller gap is closed.
    private const double Catch = 0.05;

    private double _time;
    private double? _heard;
    private double _server;

    /// <summary>Gets the time in seconds, 0 up to <see cref="Period"/>.</summary>
    public float Time => (float)_time;

    /// <summary>Moves the clock on by a frame.</summary>
    /// <param name="dt">Frame time in seconds.</param>
    /// <param name="server">The server's time in seconds; <see langword="null"/> offline, where the clock just runs.</param>
    public void Advance(float dt, double? server)
    {
        double step = dt;
        if (server is double heard)
        {
            // The server's time is only told with news, so between two words it runs on as ours does.
            _server = heard == _heard ? _server + dt : heard;
            _heard = heard;
            double gap = Wrap(_server - _time);
            if (gap >= Period * 0.5)
            {
                gap -= Period;
            }

            // The frame that is being made has passed on the server's clock too.
            gap -= step;
            if (Math.Abs(gap) > Jump)
            {
                _time = Wrap(_server);
                return;
            }

            step += Math.Clamp(gap, -Catch * dt, Catch * dt);
        }
        else
        {
            _heard = null;
        }

        _time = Wrap(_time + step);
    }

    private static double Wrap(double seconds)
    {
        double wrapped = seconds % Period;
        return wrapped < 0.0 ? wrapped + Period : wrapped;
    }
}
