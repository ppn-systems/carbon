// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Noise;
using Carbon.Primitives.Hashing;
using Carbon.Maps.Topography;

namespace Carbon.Maps.Generators.Stages;

/// <summary>
/// Resolves the Whittaker biome, the visual variant and the discrete 2.5D height level. The climate the biome is chosen
/// from is jittered by a small fine-grained noise (an ecotone), so neighbouring biomes interleave along ragged borders
/// instead of meeting on the smooth iso-lines of the climate fields.
/// </summary>
public sealed class BiomeStage : ITileStage
{
    // Roughly a 50-tile feature size at the default frequency; the jitter spans a few hundredths of temperature and moisture.
    private const float EcotoneScale = 24f;
    private const float EcotoneAmplitude = 0.12f;

    private readonly ulong _seed;
    private readonly FractalNoise2D _ecotone;

    /// <summary>Initializes a new instance of the <see cref="BiomeStage"/> class.</summary>
    /// <param name="seed">World seed.</param>
    public BiomeStage(ulong seed)
    {
        _seed = seed;
        _ecotone = new FractalNoise2D(seed ^ 0x6E2C0A7B91D35F48UL);
    }

    /// <inheritdoc/>
    public bool Apply(ref TileSample sample)
    {
        float ex = sample.Fx * EcotoneScale;
        float ey = sample.Fy * EcotoneScale;
        float temperatureJitter = (_ecotone.Evaluate(ex, ey, octaves: 2) - 0.5f) * EcotoneAmplitude;
        float moistureJitter = (_ecotone.Evaluate(ex + 57.3f, ey - 91.1f, octaves: 2) - 0.5f) * EcotoneAmplitude;
        BiomeKind biome = WhittakerBiomeResolver.Resolve(sample.Elevation, sample.Temperature + temperatureJitter, sample.Moisture + moistureJitter);
        bool isSolid = BiomeProperties.Get(biome).IsSolid;
        if (!isSolid && biome == BiomeKind.VolcanicAshland)
        {
            // Volcanic ashlands are walkable overall, punctuated by impassable obsidian lava fissures.
            isSolid = (SpatialHash.Hash32(_seed, sample.WorldX >> 1, sample.WorldY >> 1, 0x7A7AUL) & 15) == 0;
        }

        byte variant = (byte)(SpatialHash.Hash32(_seed, sample.WorldX, sample.WorldY, 0x0A71UL) & 3);
        byte heightLevel = TopographyRules.ResolveTerrainHeightLevel(sample.Relief, sample.CoastElevation);

        sample.Tile = new MapTile(biome, sample.Elevation, sample.Temperature, sample.Moisture, isSolid, variant, heightLevel);
        return true;
    }
}
