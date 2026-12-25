// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Building.Defence;

/// <summary>
/// Where one raid stands in time (ADR-096): its wave, how long the wave has lasted and how long nobody has held the plot.
/// It counts monsters but holds none.
/// </summary>
public sealed class RaidClock(DefenceRules rules)
{
    private ulong _ticks;
    private int _waveSeconds;
    private int _absentSeconds;

    /// <summary>Gets the rules the raid runs by.</summary>
    public DefenceRules Rules { get; } = rules;

    /// <summary>Gets the running wave, from 0.</summary>
    public int Wave { get; private set; }

    /// <summary>Gets the waves of a raid.</summary>
    public int WaveCount => this.Rules.WaveSizes.Count;

    /// <summary>Gets the monsters of the running wave.</summary>
    public int WaveSize => this.Rules.WaveSizes[this.Wave];

    /// <summary>Gets whether the running wave is the last.</summary>
    public bool IsLastWave => this.Wave == this.WaveCount - 1;

    /// <summary>Gets the seconds until the next wave comes whatever is left of this one.</summary>
    public int SecondsLeft => Math.Max(0, this.Rules.WaveSeconds - _waveSeconds);

    /// <summary>One world tick. A fallen post ends the raid at once; otherwise it is judged each full second.</summary>
    public RaidVerdict Tick(bool postStands, ushort tickRate)
    {
        if (!postStands)
        {
            return RaidVerdict.PostFallen;
        }

        return ++_ticks % tickRate == 0UL ? RaidVerdict.SecondPassed : RaidVerdict.Waiting;
    }

    /// <summary>Judges one second. <see cref="RaidVerdict.NextWave"/> has already moved <see cref="Wave"/> on.</summary>
    public RaidVerdict Second(bool defended, int monstersLeft)
    {
        _absentSeconds = defended ? 0 : _absentSeconds + 1;
        if (_absentSeconds >= this.Rules.PresenceGraceSeconds)
        {
            return RaidVerdict.Abandoned;
        }

        _waveSeconds++;
        if (monstersLeft > 0 && _waveSeconds < this.Rules.WaveSeconds)
        {
            return RaidVerdict.Fighting;
        }

        if (this.IsLastWave)
        {
            return RaidVerdict.Won;
        }

        this.Wave++;
        _waveSeconds = 0;
        return RaidVerdict.NextWave;
    }
}
