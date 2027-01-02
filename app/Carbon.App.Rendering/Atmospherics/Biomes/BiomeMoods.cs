// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;

namespace Carbon.App.Rendering.Atmospherics.Biomes;

/// <summary>The table of biome moods: which group each biome belongs to and what that group looks like.</summary>
public static class BiomeMoods
{
    /// <summary>How many groups there are.</summary>
    public const int GroupCount = 6;

    /// <summary>Gets the group of a biome.</summary>
    /// <param name="biome">The biome.</param>
    /// <returns>The group.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The biome has no entry.</exception>
    public static BiomeMoodGroup GroupOf(BiomeKind biome) => biome switch
    {
        BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.BeachSand or BiomeKind.LushPlains or BiomeKind.Savanna or BiomeKind.SkyAbyss or BiomeKind.Cavern or BiomeKind.SunlessShore => BiomeMoodGroup.Plains,
        BiomeKind.AncientForest or BiomeKind.TropicalJungle or BiomeKind.BlossomWoods or BiomeKind.GlowcapForest => BiomeMoodGroup.Forest,
        BiomeKind.MistySwamp => BiomeMoodGroup.Swamp,
        BiomeKind.DuneDesert or BiomeKind.RedMesa => BiomeMoodGroup.Desert,
        BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks or BiomeKind.CrystalForest => BiomeMoodGroup.Cold,
        BiomeKind.VolcanicAshland or BiomeKind.SeaOfFire => BiomeMoodGroup.Ashland,
        _ => throw new ArgumentOutOfRangeException(nameof(biome), biome, "The biome has no mood group."),
    };

    /// <summary>Gets when a group's haze hangs.</summary>
    /// <param name="group">The group.</param>
    /// <returns>The hours.</returns>
    public static BiomeHazeHours HazeHoursOf(BiomeMoodGroup group) => group switch
    {
        BiomeMoodGroup.Swamp => BiomeHazeHours.DawnAndNight,
        BiomeMoodGroup.Desert => BiomeHazeHours.Noon,
        BiomeMoodGroup.Ashland => BiomeHazeHours.Always,
        BiomeMoodGroup.Plains or BiomeMoodGroup.Forest or BiomeMoodGroup.Cold or _ => BiomeHazeHours.Never,
    };

    /// <summary>Gets a group's table entry, as it is by day with its haze at full.</summary>
    /// <param name="group">The group.</param>
    /// <returns>The mood.</returns>
    public static BiomeMood For(BiomeMoodGroup group) => group switch
    {
        BiomeMoodGroup.Forest => new BiomeMood(new Vector3(0.95f, 1.02f, 0.94f), new Vector3(0.85f, 1.20f, 0.90f), 1.08f, new Vector3(0.94f, 1.00f, 0.93f), Vector3.Zero, 0f),
        BiomeMoodGroup.Swamp => new BiomeMood(new Vector3(0.94f, 1.02f, 0.93f), new Vector3(0.95f, 1.25f, 0.90f), 0.86f, new Vector3(0.93f, 1.00f, 0.92f), new Vector3(0.58f, 0.70f, 0.52f), 1f),
        BiomeMoodGroup.Desert => new BiomeMood(new Vector3(1.07f, 1.01f, 0.93f), new Vector3(1.20f, 1.00f, 0.80f), 1.05f, new Vector3(1.04f, 0.99f, 0.92f), new Vector3(0.96f, 0.86f, 0.64f), 0.45f),
        BiomeMoodGroup.Cold => new BiomeMood(new Vector3(1.01f, 1.05f, 1.08f), new Vector3(0.85f, 1.00f, 1.30f), 0.90f, new Vector3(0.95f, 1.00f, 1.06f), Vector3.Zero, 0f),
        BiomeMoodGroup.Ashland => new BiomeMood(new Vector3(1.08f, 1.04f, 1.03f), new Vector3(1.40f, 0.95f, 0.75f), 0.92f, new Vector3(1.00f, 0.92f, 0.88f), new Vector3(0.62f, 0.28f, 0.16f), 0.80f),
        BiomeMoodGroup.Plains or _ => BiomeMood.Neutral,
    };

    /// <summary>
    /// Gets a group's mood at an hour. At night gain, lift and ambient tint fade to one, so every biome's night is exactly
    /// as dark as ADR-068 sets it, and the haze follows the group's hours.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <param name="hour">Hour of day.</param>
    /// <param name="night">How dark it is, 0..1.</param>
    /// <returns>The mood to show.</returns>
    public static BiomeMood At(BiomeMoodGroup group, float hour, float night)
    {
        BiomeMood mood = For(group);
        float dark = Math.Clamp(night, 0f, 1f);
        float h = ((hour % 24f) + 24f) % 24f;
        float haze = HazeHoursOf(group) switch
        {
            BiomeHazeHours.Always => 1f,
            BiomeHazeHours.DawnAndNight => MathF.Max(Window(h, 4f, 8f, 0.5f), dark),
            BiomeHazeHours.Noon => Window(h, 11f, 14f, 1f),
            BiomeHazeHours.Never or _ => 0f,
        };

        return mood with
        {
            Gain = Vector3.Lerp(mood.Gain, Vector3.One, dark),
            Lift = Vector3.Lerp(mood.Lift, Vector3.One, dark),
            AmbientTint = Vector3.Lerp(mood.AmbientTint, Vector3.One, dark),
            HazeDensity = mood.HazeDensity * haze,
        };
    }

    // 1 between from and to, fading to 0 over 'fade' hours outside them.
    private static float Window(float hour, float from, float to, float fade) =>
        Math.Clamp(1f - (MathF.Max(MathF.Max(from - hour, hour - to), 0f) / fade), 0f, 1f);
}
