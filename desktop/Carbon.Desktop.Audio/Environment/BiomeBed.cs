// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Audio.Environment;

/// <summary>
/// The biome that music and ambience follow. A new one has to hold for <see cref="HoldSeconds"/>, and water inland
/// (<see cref="BiomeKind.ShallowWater"/>) does not count while the hero last stood on land, so walking a biome edge or
/// fording a river changes nothing.
/// </summary>
internal struct BiomeBed
{
    public const float HoldSeconds = 2f;

    private BiomeKind _settled;
    private BiomeKind _candidate;
    private BiomeKind? _land;
    private float _held;
    private bool _started;

    /// <summary>Takes the biome under the hero and returns the one to sound.</summary>
    public BiomeKind Follow(BiomeKind under, float dt)
    {
        if (under == BiomeKind.DeepOcean)
        {
            // At sea the shallows are sea again.
            _land = null;
        }
        else if (under != BiomeKind.ShallowWater)
        {
            _land = under;
        }
        else if (_land is { } land)
        {
            under = land;
        }

        if (!_started || under == _settled)
        {
            _started = true;
            _settled = under;
            _candidate = under;
            _held = 0f;
            return _settled;
        }

        if (under != _candidate)
        {
            _candidate = under;
            _held = 0f;
        }

        _held += dt;
        if (_held >= HoldSeconds)
        {
            _settled = under;
        }

        return _settled;
    }
}
