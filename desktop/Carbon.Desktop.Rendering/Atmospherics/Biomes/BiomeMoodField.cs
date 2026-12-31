// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.Atmospherics.Biomes;

/// <summary>
/// The mood of the ground under the player, cross-faded. A new biome group has to be seen on two samples in a row before it
/// counts, so walking along a border does not flicker. Fixed-size state: nothing allocates per frame.
/// </summary>
internal sealed class BiomeMoodField
{
    /// <summary>The biome is sampled at most this often.</summary>
    public const float SampleIntervalSeconds = 0.25f;

    /// <summary>How long a change of group takes to cross-fade.</summary>
    public const float CrossFadeSeconds = 2f;

    private readonly float[] _weights = new float[BiomeMoods.GroupCount];
    private BiomeMoodGroup _target;
    private BiomeMoodGroup _candidate;
    private float _sampleClock;
    private bool _hasBiome;

    /// <summary>Gets how much of <paramref name="group"/> is shown (the weights sum to one).</summary>
    public float WeightOf(BiomeMoodGroup group) => _weights[(int)group];

    /// <summary>Forgets the ground: the next sample is shown at once (another world).</summary>
    public void Reset()
    {
        Array.Clear(_weights);
        _hasBiome = false;
        _sampleClock = 0f;
    }

    /// <summary>Advances the cross-fade and the sampling clock.</summary>
    /// <param name="dt">Frame seconds.</param>
    /// <returns><see langword="true"/> when the biome should be sampled now.</returns>
    public bool Advance(float dt)
    {
        float step = Math.Max(0f, dt) / CrossFadeSeconds;
        float others = 1f - _weights[(int)_target];
        if (_hasBiome && others > 0f)
        {
            float left = MathF.Max(0f, others - step);
            float keep = left / others;
            for (int i = 0; i < _weights.Length; i++)
            {
                _weights[i] *= keep;
            }

            _weights[(int)_target] = 1f - left;
        }

        _sampleClock -= dt;
        if (_sampleClock > 0f)
        {
            return false;
        }

        _sampleClock = SampleIntervalSeconds;
        return true;
    }

    /// <summary>Records one sample of the biome under the player; the first one is shown at once.</summary>
    /// <param name="biome">The sampled biome.</param>
    public void Observe(BiomeKind biome) => this.Observe(BiomeMoods.GroupOf(biome));

    /// <summary>Records one sample as a group (town and dungeon worlds are <see cref="BiomeMoodGroup.Plains"/>).</summary>
    /// <param name="group">The sampled group.</param>
    public void Observe(BiomeMoodGroup group)
    {
        if (!_hasBiome)
        {
            _hasBiome = true;
            _target = group;
            _candidate = group;
            _weights[(int)group] = 1f;
            return;
        }

        if (group == _candidate)
        {
            _target = group;
        }

        _candidate = group;
    }

    /// <summary>Gets the blended mood at an hour.</summary>
    /// <param name="hour">Hour of day.</param>
    /// <param name="night">How dark it is, 0..1.</param>
    public BiomeMood Current(float hour, float night)
    {
        if (!_hasBiome)
        {
            return BiomeMood.Neutral;
        }

        Vector3 gain = Vector3.Zero;
        Vector3 lift = Vector3.Zero;
        Vector3 tint = Vector3.Zero;
        Vector3 hazeColor = Vector3.Zero;
        float saturation = 0f;
        float haze = 0f;
        for (int i = 0; i < _weights.Length; i++)
        {
            float weight = _weights[i];
            if (weight <= 0f)
            {
                continue;
            }

            BiomeMood mood = BiomeMoods.At((BiomeMoodGroup)i, hour, night);
            gain += mood.Gain * weight;
            lift += mood.Lift * weight;
            tint += mood.AmbientTint * weight;
            saturation += mood.Saturation * weight;
            hazeColor += mood.HazeColor * (weight * mood.HazeDensity);
            haze += mood.HazeDensity * weight;
        }

        return new BiomeMood(gain, lift, saturation, tint, haze > 0f ? hazeColor / haze : Vector3.Zero, haze);
    }
}
