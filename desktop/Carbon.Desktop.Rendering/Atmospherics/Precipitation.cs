// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// What falls from the sky: rain, or snow over the frozen tundra and the alpine peaks. Only a picture — the rules of rain
/// stay what the server says. It reads the biome under the middle of the view and cross-fades between the two.
/// </summary>
internal sealed class Precipitation
{
    private readonly BiomeCrossFade _biome = new();
    private ChunkWorld2D? _world;
    private float _lookedAt;

    /// <summary>Gets how much of what falls is snow, 0..1.</summary>
    public float SnowShare
    {
        get
        {
            float current = IsSnowBiome(_biome.Current) ? 1f : 0f;
            float previous = IsSnowBiome(_biome.Previous) ? 1f : 0f;
            return !_biome.HasBiome ? 0f : float.Lerp(previous, current, _biome.Blend);
        }
    }

    /// <summary>Gets how much of the birds' lands is under the middle of the view, 0..1: it fades from land to land.</summary>
    public float FlockShare
    {
        get
        {
            float current = AmbientLife.Flies(_biome.Current) ? 1f : 0f;
            float previous = AmbientLife.Flies(_biome.Previous) ? 1f : 0f;
            return !_biome.HasBiome ? 0f : float.Lerp(previous, current, _biome.Blend);
        }
    }

    /// <summary>Gets whether it snows in a biome instead of raining.</summary>
    public static bool IsSnowBiome(BiomeKind biome) => biome is BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks;

    /// <summary>Advances the fade to <paramref name="time"/> and looks at the biome when it is time.</summary>
    /// <param name="time">The animation clock; the fade takes what has passed since the last look.</param>
    /// <param name="chunkWorld">The world.</param>
    /// <param name="middle">The middle of the view.</param>
    public void AdvanceTo(float time, ChunkWorld2D chunkWorld, Vector2 middle)
    {
        ArgumentNullException.ThrowIfNull(chunkWorld);
        float dt = time - _lookedAt;
        _lookedAt = time;
        if (!ReferenceEquals(_world, chunkWorld))
        {
            _world = chunkWorld;
            _biome.Forget();
        }

        if (_biome.Advance(dt))
        {
            float tileSize = chunkWorld.TileSize;
            _biome.Observe(chunkWorld.Generator.SampleTile(
                (int)MathF.Floor(middle.X / tileSize), (int)MathF.Floor(middle.Y / tileSize)).Biome);
        }
    }
}
