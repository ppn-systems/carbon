// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.Atmospherics.Biomes;

/// <summary>
/// The biome under the camera and how far it has faded in: it says four times a second when to look again, and a new
/// biome takes 1.5 s to replace the one before.
/// </summary>
internal sealed class BiomeCrossFade
{
    /// <summary>The biome is sampled at most this often (4 times a second).</summary>
    public const float SampleIntervalSeconds = 0.25f;

    /// <summary>How long a change of biome takes to cross-fade.</summary>
    public const float Seconds = 1.5f;

    private float _sampleClock;
    private bool _hasBiome;

    /// <summary>Gets the biome fading in.</summary>
    public BiomeKind Current { get; private set; }

    /// <summary>Gets the biome fading out; <see cref="Current"/> when there is none.</summary>
    public BiomeKind Previous { get; private set; }

    /// <summary>Gets how far the fade from <see cref="Previous"/> to <see cref="Current"/> has got (0..1).</summary>
    public float Blend { get; private set; } = 1f;

    /// <summary>Gets whether a biome has been observed yet.</summary>
    public bool HasBiome => _hasBiome;

    /// <summary>Advances the fade and the sampling clock.</summary>
    /// <returns><see langword="true"/> when the biome should be sampled now.</returns>
    public bool Advance(float dt)
    {
        this.Blend = MathF.Min(1f, this.Blend + (dt / Seconds));
        _sampleClock -= dt;
        if (_sampleClock > 0f)
        {
            return false;
        }

        _sampleClock = SampleIntervalSeconds;
        return true;
    }

    /// <summary>Records the biome under the camera; a different one starts a fade from the current one.</summary>
    public void Observe(BiomeKind biome)
    {
        if (!_hasBiome)
        {
            this.Current = biome;
            this.Previous = biome;
            this.Blend = 1f;
            _hasBiome = true;
        }
        else if (biome != this.Current)
        {
            this.Previous = this.Current;
            this.Current = biome;
            this.Blend = 0f;
        }
    }

    /// <summary>Forgets the biome, so the next one appears at once.</summary>
    public void Forget()
    {
        _hasBiome = false;
        _sampleClock = 0f;
        this.Current = default;
        this.Previous = default;
        this.Blend = 1f;
    }
}
