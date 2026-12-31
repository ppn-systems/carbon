// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.Rendering.World.Actors.Motion;

/// <summary>
/// What a figure that stands about does (ADR-179): it breathes at its own speed, and after a while does one of its
/// build's small acts, then rests. Who and when come from the id and the clock, so only the start of the wait and the act
/// being ended are kept.
/// </summary>
internal struct Waiting
{
    /// <summary>Seconds a monster or pet stands before its first small act.</summary>
    public const float WaitSeconds = 4f;

    /// <summary>Seconds a hero stands before the first small act.</summary>
    public const float HeroWaitSeconds = 6f;

    /// <summary>Seconds in which an act that is cut off fades out.</summary>
    public const float EndSeconds = 0.1f;

    private const float BreathSpread = 0.12f;

    // Acts come once a period, a second later for each id of a group of ten and by a jitter the group shares. So two of
    // one group begin a second apart within a period; two groups, or one period and the next, can meet.
    private const int PeriodSeconds = 10;
    private const float JitterSeconds = 2.5f;

    private bool _standing;
    private float _standingSince;
    private CompiledVectorAnimation? _act;
    private float _progress;
    private float _cutAt;
    private bool _cut;

    /// <summary>Gets the time the idle clip of figure <paramref name="id"/> is sampled at.</summary>
    public static float Breath(ulong id, float animTime) =>
        (animTime * (1f + (BreathSpread * ((Hash(id, 0U) * 2f) - 1f)))) + (id % 7 * 0.13f);

    /// <summary>Gets which act plays at <paramref name="clock"/> and how far into it, or -1 between two.</summary>
    /// <param name="id">The figure.</param>
    /// <param name="clock">Render clock in seconds.</param>
    /// <param name="earliest">No act begins before this.</param>
    /// <param name="acts">The acts of its build.</param>
    public static (int Act, float Progress) At(ulong id, float clock, float earliest, ReadOnlySpan<CompiledVectorAnimation> acts)
    {
        if (acts.Length == 0)
        {
            return (-1, 0f);
        }

        int offset = (int)(id % PeriodSeconds);
        long period = (long)MathF.Floor((clock - offset) / PeriodSeconds);

        // The act of the period before may still be running.
        for (long slot = period; slot >= period - 1; slot--)
        {
            float start = (slot * PeriodSeconds) + offset + (Hash(id / PeriodSeconds, (uint)slot) * JitterSeconds);
            int act = (int)(Hash(id, (uint)slot + 1U) * acts.Length) % acts.Length;
            float into = clock - start;
            if (start >= earliest && into >= 0f && into < acts[act].Duration)
            {
                return (act, into / acts[act].Duration);
            }
        }

        return (-1, 0f);
    }

    /// <summary>Gets the small act to add this frame.</summary>
    /// <param name="id">The figure.</param>
    /// <param name="standing">Whether it stands idle and nothing has it busy.</param>
    /// <param name="waitSeconds">How long it stands before the first act.</param>
    /// <param name="acts">The acts of its build.</param>
    /// <param name="animTime">Render clock in seconds.</param>
    public (CompiledVectorAnimation? Act, float Progress, float Weight) Step(
        ulong id, bool standing, float waitSeconds, ReadOnlySpan<CompiledVectorAnimation> acts, float animTime)
    {
        if (standing)
        {
            if (!_standing)
            {
                _standing = true;
                _standingSince = animTime;
                _act = null;
            }

            (int act, float progress) = At(id, animTime, _standingSince + waitSeconds, acts);
            _act = act < 0 ? null : acts[act];
            _progress = progress;
            _cut = false;
            return _act is null ? default : (_act, progress, 1f);
        }

        _standing = false;
        if (_act is null)
        {
            return default;
        }

        if (!_cut)
        {
            _cut = true;
            _cutAt = animTime;
        }

        float weight = 1f - ((animTime - _cutAt) / EndSeconds);
        if (weight <= 0f)
        {
            _act = null;
            return default;
        }

        return (_act, _progress, weight);
    }

    private static float Hash(ulong id, uint salt)
    {
        ulong h = (id * 0x9E3779B97F4A7C15UL) ^ ((salt + 1UL) * 0xBF58476D1CE4E5B9UL);
        h ^= h >> 29;
        h *= 0x94D049BB133111EBUL;
        h ^= h >> 32;
        return (h & 0xFFFF) / 65536f;
    }
}
