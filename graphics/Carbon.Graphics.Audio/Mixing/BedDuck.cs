// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Audio.Mixing;

/// <summary>
/// The level of the music and ambience bed: moves towards the lower of what the playing voices ask for and what a caller
/// holds, fast down and slowly up.
/// </summary>
internal sealed class BedDuck
{
    /// <summary>Seconds for a full fall of the level.</summary>
    public const float AttackSeconds = 0.05f;

    /// <summary>Seconds for a full rise of the level.</summary>
    public const float ReleaseSeconds = 0.6f;

    private double _clock;
    private float _heldFloor = 1f;
    private double _heldUntil;

    /// <summary>Gets the linear gain of the bed now (1 when nothing lowers it).</summary>
    public float Level { get; private set; } = 1f;

    /// <summary>Keeps the level at least <paramref name="decibels"/> (negative) lower for <paramref name="seconds"/>.</summary>
    public void Hold(float decibels, float seconds)
    {
        _heldFloor = VolumeMath.DecibelsToLinear(MathF.Min(0f, decibels));
        _heldUntil = _clock + seconds;
    }

    /// <summary>Moves the level by one frame.</summary>
    /// <param name="step">Seconds since the previous update.</param>
    /// <param name="voiceFloor">The lowest gain the voices playing now ask for.</param>
    /// <returns><see cref="Level"/>.</returns>
    public float Update(float step, float voiceFloor)
    {
        _clock += step;
        float floor = _clock < _heldUntil ? MathF.Min(voiceFloor, _heldFloor) : voiceFloor;
        this.Level = floor < this.Level
            ? MathF.Max(floor, this.Level - (step / AttackSeconds))
            : MathF.Min(floor, this.Level + (step / ReleaseSeconds));
        return this.Level;
    }
}
