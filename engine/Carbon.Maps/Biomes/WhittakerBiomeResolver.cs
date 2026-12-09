// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Biomes;

/// <summary>
/// Resolves continuous climate parameters (Elevation, Temperature, Moisture) into discrete Whittaker biomes.
/// Hot path zero allocation.
/// </summary>
public static class WhittakerBiomeResolver
{
    /// <summary>
    /// Resolves biome type from normalized climate inputs in the range [0.0, 1.0].
    /// </summary>
    /// <param name="elevation">Normalized elevation height [0.0, 1.0].</param>
    /// <param name="temperature">Normalized temperature [0.0, 1.0] (0 = sub-zero, 1 = scorching).</param>
    /// <param name="moisture">Normalized moisture rainfall [0.0, 1.0] (0 = arid, 1 = deluge).</param>
    /// <returns>Resolved <see cref="BiomeKind"/>.</returns>
    public static BiomeKind Resolve(float elevation, float temperature, float moisture)
    {
        // 1. Water boundaries
        if (elevation < 0.22f)
        {
            return BiomeKind.DeepOcean;
        }

        if (elevation < WorldConstants.SeaLevel)
        {
            return BiomeKind.ShallowWater;
        }

        // Ocean coastal beach sand in temperate and warm climates (polar ice meets water directly)
        if (elevation < WorldConstants.CoastLevel)
        {
            if (temperature < 0.25f)
            {
                return BiomeKind.FrozenTundra;
            }

            return BiomeKind.BeachSand;
        }

        // 2. High altitude mountain peaks (elevation > 0.80f)
        if (elevation > 0.80f)
        {
            if (temperature < 0.18f)
            {
                return BiomeKind.AlpinePeaks; // Glaciated eternal ice peak
            }

            if (temperature < 0.32f)
            {
                return BiomeKind.FrozenTundra; // Alpine snow peak
            }

            if (temperature > 0.60f)
            {
                return BiomeKind.VolcanicAshland; // Scorched volcanic peak
            }

            if (temperature > 0.48f && moisture < 0.48f)
            {
                return BiomeKind.RedMesa; // Arid canyon plateau
            }

            if (moisture >= 0.70f)
            {
                return BiomeKind.BlossomWoods; // Highland fairy blossom valley
            }

            // High altitude temperate mountain: conifer woods or bare alpine rock
            return moisture >= 0.45f ? BiomeKind.AncientForest : BiomeKind.AlpinePeaks;
        }

        // 3. Sub-zero polar climate
        if (temperature < 0.22f)
        {
            if (elevation >= 0.72f)
            {
                return BiomeKind.AlpinePeaks; // Mountain glacier
            }

            return BiomeKind.FrozenTundra;
        }

        // 4. Hot arid desert, red mesa highlands & savanna
        if (temperature > 0.62f && moisture < 0.28f)
        {
            return BiomeKind.DuneDesert;
        }

        if (temperature > 0.55f && moisture < 0.48f && elevation >= 0.62f)
        {
            return BiomeKind.RedMesa;
        }

        if (temperature >= 0.55f && moisture < 0.48f)
        {
            return BiomeKind.Savanna; // Golden acacia savanna transitions to forest at 0.48
        }

        // 5. Tropical jungle
        if (temperature > 0.60f && moisture >= 0.62f)
        {
            return BiomeKind.TropicalJungle;
        }

        // 6. Wetlands, blossom woods & swamps
        if (temperature is >= 0.35f and <= 0.60f && moisture >= 0.74f)
        {
            return BiomeKind.MistySwamp;
        }

        if (temperature is >= 0.40f and <= 0.60f && moisture >= 0.62f)
        {
            return BiomeKind.BlossomWoods; // Blooming sakura paradise
        }

        // 7. Woodlands & forests
        if (moisture >= 0.50f)
        {
            return BiomeKind.AncientForest;
        }

        // 8. Default starter plains
        return BiomeKind.LushPlains;
    }
}
