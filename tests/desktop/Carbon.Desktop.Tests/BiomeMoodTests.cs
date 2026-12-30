// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Biomes;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Maps.Biomes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Biomes differ in light and air (docs/art/graphics-quality.md): the table, its limits, the cross-fade and the haze.</summary>
public sealed class BiomeMoodTests
{
    private const float Dt = 0.25f;

    [Fact]
    public void GroupOf_EveryBiome_HasAnEntry()
    {
        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            Action lookup = () => BiomeMoods.For(BiomeMoods.GroupOf(biome));

            lookup.Should().NotThrow($"{biome} needs a mood");
        }
    }

    [Fact]
    public void Table_EveryGroupAtEveryHour_StaysInsideTheLimits()
    {
        foreach (BiomeMoodGroup group in Enum.GetValues<BiomeMoodGroup>())
        {
            for (float hour = 0f; hour < 24f; hour += 0.5f)
            {
                foreach (float night in new[] { 0f, 0.5f, 1f })
                {
                    BiomeMood mood = BiomeMoods.At(group, hour, night);
                    foreach (float gain in new[] { mood.Gain.X, mood.Gain.Y, mood.Gain.Z })
                    {
                        gain.Should().BeInRange(0.92f, 1.08f, $"{group} gain");
                    }

                    mood.Saturation.Should().BeInRange(0.85f, 1.12f, $"{group} saturation");
                    mood.HazeDensity.Should().BeInRange(0f, 1f, $"{group} haze");
                }
            }
        }
    }

    [Fact]
    public void At_DeepNight_LeavesTheNightAsItIs()
    {
        foreach (BiomeMoodGroup group in Enum.GetValues<BiomeMoodGroup>())
        {
            BiomeMood mood = BiomeMoods.At(group, 0f, 1f);

            foreach (Vector3 factor in new[] { mood.Gain, mood.Lift, mood.AmbientTint })
            {
                factor.Should().Be(Vector3.One, $"ADR-068 sets the night, not {group}");
            }
        }
    }

    [Fact]
    public void Table_GroupsLookAsDescribed()
    {
        BiomeMoods.For(BiomeMoodGroup.Plains).Should().Be(BiomeMood.Neutral, "plains are the reference");

        BiomeMood swamp = BiomeMoods.For(BiomeMoodGroup.Swamp);
        swamp.Saturation.Should().BeLessThan(1f);
        swamp.Gain.Y.Should().BeGreaterThan(swamp.Gain.X);

        BiomeMood desert = BiomeMoods.For(BiomeMoodGroup.Desert);
        desert.Gain.X.Should().BeGreaterThan(desert.Gain.Z, "desert is warm");

        BiomeMood cold = BiomeMoods.For(BiomeMoodGroup.Cold);
        cold.Gain.Z.Should().BeGreaterThan(cold.Gain.X, "tundra is cold blue");
        (cold.Gain.X + cold.Gain.Y + cold.Gain.Z).Should().BeGreaterThan(3f, "and brighter");

        BiomeMood ash = BiomeMoods.For(BiomeMoodGroup.Ashland);
        Vector3 ashLight = ash.Gain * ash.AmbientTint;
        ashLight.X.Should().BeGreaterThan(ashLight.Y, "ashland is red-brown");
        ashLight.Y.Should().BeGreaterThan(ashLight.Z);
        Vector3.Dot(ashLight, new Vector3(0.2126f, 0.7152f, 0.0722f)).Should().BeInRange(0.95f, 1.02f, "by day the hero must not sink into the ground");
        ash.HazeColor.X.Should().BeGreaterThan(ash.HazeColor.Z, "ember haze");

        BiomeMood forest = BiomeMoods.For(BiomeMoodGroup.Forest);
        forest.Gain.Y.Should().BeGreaterThan(forest.Gain.X, "forest is green");
    }

    [Theory]
    [InlineData(BiomeMoodGroup.Swamp, 6f, 0f, true)]
    [InlineData(BiomeMoodGroup.Swamp, 4f, 0f, true)]
    [InlineData(BiomeMoodGroup.Swamp, 8f, 0f, true)]
    [InlineData(BiomeMoodGroup.Swamp, 12f, 0f, false)]
    [InlineData(BiomeMoodGroup.Swamp, 23f, 1f, true)]
    [InlineData(BiomeMoodGroup.Desert, 12f, 0f, true)]
    [InlineData(BiomeMoodGroup.Desert, 17f, 0f, false)]
    [InlineData(BiomeMoodGroup.Desert, 0f, 1f, false)]
    [InlineData(BiomeMoodGroup.Ashland, 3f, 1f, true)]
    [InlineData(BiomeMoodGroup.Plains, 6f, 0f, false)]
    [InlineData(BiomeMoodGroup.Cold, 6f, 0f, false)]
    public void At_Haze_FollowsItsHours(BiomeMoodGroup group, float hour, float night, bool hazy) =>
        (BiomeMoods.At(group, hour, night).HazeDensity > 0f).Should().Be(hazy);

    [Fact]
    public void Apply_MultipliesTheHoursGrade()
    {
        ColorGrade grade = new(new Vector3(0.02f), new Vector3(0.9f), 1.1f, 0.8f, 0.3f);
        BiomeMood mood = BiomeMoods.For(BiomeMoodGroup.Swamp);

        ColorGrade result = mood.Apply(in grade);

        result.Gain.Should().Be(grade.Gain * mood.Gain);
        result.Lift.Should().Be(grade.Lift * mood.Lift);
        result.Saturation.Should().Be(grade.Saturation * mood.Saturation);
        result.Contrast.Should().Be(grade.Contrast);
        result.Vignette.Should().Be(grade.Vignette);
    }

    [Fact]
    public void Field_NewGroup_CrossFadesOverTwoSeconds()
    {
        BiomeMoodField field = new();
        field.Observe(BiomeKind.LushPlains);
        field.Observe(BiomeKind.MistySwamp);
        field.Observe(BiomeKind.MistySwamp);

        _ = field.Advance(1f);

        field.WeightOf(BiomeMoodGroup.Swamp).Should().BeApproximately(0.5f, 1e-4f);
        field.WeightOf(BiomeMoodGroup.Plains).Should().BeApproximately(0.5f, 1e-4f);
        field.Current(12f, 0f).Saturation.Should().BeApproximately((1f + BiomeMoods.For(BiomeMoodGroup.Swamp).Saturation) / 2f, 1e-4f);

        _ = field.Advance(1f);

        field.WeightOf(BiomeMoodGroup.Swamp).Should().BeApproximately(1f, 1e-4f);
        field.WeightOf(BiomeMoodGroup.Plains).Should().BeApproximately(0f, 1e-4f);
    }

    [Fact]
    public void Field_WalkingAlongABorder_DoesNotFlicker()
    {
        BiomeMoodField field = new();
        field.Observe(BiomeKind.LushPlains);

        for (int i = 0; i < 40; i++)
        {
            field.Observe(i % 2 == 0 ? BiomeKind.MistySwamp : BiomeKind.LushPlains);
            _ = field.Advance(Dt);

            field.WeightOf(BiomeMoodGroup.Plains).Should().Be(1f);
        }
    }

    [Theory]
    [InlineData(640f, 360f)]
    [InlineData(1280f, 720f)]
    [InlineData(3840f, 2160f)]
    [InlineData(5000f, 300f)]
    public void Haze_AnyView_HasFewPatchesThatNeverStackAboveTheLimit(float width, float height)
    {
        HazePuff[] puffs = new HazePuff[BiomeHaze.MaxPuffs + 8];
        for (float time = 0f; time < 60f; time += 3.7f)
        {
            Vector2 min = new(-1234f + (time * 17f), 987f - (time * 5f));

            int count = BiomeHaze.Layout(time, min, min + new Vector2(width, height), 1f, puffs);

            count.Should().BeInRange(1, BiomeHaze.MaxPuffs);
            for (int i = 0; i < count; i++)
            {
                ((float)puffs[i].Alpha).Should().BeLessThanOrEqualTo(BiomeHaze.MaxOpacity * 255f);
                for (int j = i + 1; j < count; j++)
                {
                    Vector2 apart = Vector2.Abs(puffs[i].Center - puffs[j].Center);
                    Vector2 reach = puffs[i].Radius + puffs[j].Radius;
                    (apart.X >= reach.X || apart.Y >= reach.Y).Should().BeTrue("stacked patches would be more opaque than one");
                }
            }
        }
    }

    [Fact]
    public void Haze_NoDensity_DrawsNothing() =>
        BiomeHaze.Layout(0f, Vector2.Zero, new Vector2(640f, 360f), 0f, new HazePuff[BiomeHaze.MaxPuffs]).Should().Be(0);
}
