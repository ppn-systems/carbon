// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Audio.Voices;

/// <summary>Per-cue retrigger cooldown (anti-spam, ADR-057). Allocation-free after construction.</summary>
public sealed class CueCooldowns
{
    private readonly double[] _lastStart;

    /// <summary>Initializes a new instance of the <see cref="CueCooldowns"/> class.</summary>
    /// <param name="cueCount">Number of cues.</param>
    public CueCooldowns(int cueCount)
    {
        _lastStart = new double[Math.Max(0, cueCount)];
        Array.Fill(_lastStart, double.NegativeInfinity);
    }

    /// <summary>Records a start when the cue's cooldown has elapsed.</summary>
    /// <param name="cueIndex">Cue index.</param>
    /// <param name="cooldownSeconds">Minimum seconds between starts.</param>
    /// <param name="now">Current audio clock in seconds.</param>
    /// <returns><see langword="true"/> when the cue may start now.</returns>
    internal bool TryStart(int cueIndex, float cooldownSeconds, double now)
    {
        if (!this.IsReady(cueIndex, cooldownSeconds, now))
        {
            return false;
        }

        this.Record(cueIndex, now);
        return true;
    }

    /// <summary>Checks the cooldown without recording a start.</summary>
    /// <param name="cueIndex">Cue index.</param>
    /// <param name="cooldownSeconds">Minimum seconds between starts.</param>
    /// <param name="now">Current audio clock in seconds.</param>
    /// <returns><see langword="true"/> when the cue may start now.</returns>
    public bool IsReady(int cueIndex, float cooldownSeconds, double now) =>
        (uint)cueIndex < (uint)_lastStart.Length && (cooldownSeconds <= 0f || now - _lastStart[cueIndex] >= cooldownSeconds);

    /// <summary>Records that the cue started at <paramref name="now"/>.</summary>
    /// <param name="cueIndex">Cue index.</param>
    /// <param name="now">Current audio clock in seconds.</param>
    public void Record(int cueIndex, double now)
    {
        if ((uint)cueIndex < (uint)_lastStart.Length)
        {
            _lastStart[cueIndex] = now;
        }
    }
}
