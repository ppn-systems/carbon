// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Diagnostics;

/// <summary>Counts the frames second by second: how many there were and how long the longest took.</summary>
internal sealed class FramePace
{
    private double _elapsed;
    private double _worst;
    private int _frames;

    /// <summary>Gets the frames a second of the last whole second; 0 before the first ends.</summary>
    public int Fps { get; private set; }

    /// <summary>Gets the longest frame of the last whole second, in milliseconds.</summary>
    public int WorstMs { get; private set; }

    /// <summary>Takes a frame that lasted <paramref name="seconds"/>.</summary>
    public void Add(double seconds)
    {
        _elapsed += seconds;
        _worst = Math.Max(_worst, seconds);
        _frames++;
        if (_elapsed < 1d)
        {
            return;
        }

        this.Fps = (int)Math.Round(_frames / _elapsed);
        this.WorstMs = (int)Math.Round(_worst * 1000d);
        _elapsed = 0d;
        _worst = 0d;
        _frames = 0;
    }
}
