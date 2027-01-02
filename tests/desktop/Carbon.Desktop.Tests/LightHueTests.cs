// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Common.Mines;
using Carbon.App.Rendering.Composition;
using Carbon.App.Rendering.PostProcessing;
using Carbon.App.Rendering.World.Structures.Lighting;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Environment;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns.Kinds;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Fires that overlap keep their colour (ADR-041): the light map holds more than a pixel shows, and the composite limits
/// the light by its strongest channel. The arithmetic of the shader is copied here and its text is held to the copy.
/// </summary>
public sealed class LightHueTests
{
    // The grey stone the hub and the villages are paved with.
    private static readonly Vector3 s_paving = new(0.55f, 0.57f, 0.60f);

    private static readonly StructureKind[] s_porch = [StructureKind.Campfire, StructureKind.StandingTorch, StructureKind.WallTorch];

    [Fact]
    public void TwoTorchesAndACampfire_OnPaving_KeepTheRedToGreenOfOneFire()
    {
        TheShaderIsAsCopied();
        (Vector3 ambient, ColorGrade grade, float gloom) = Night(23f);
        Lamp[] three = [At(StructureKind.Campfire, 20f), At(StructureKind.StandingTorch, 30f), At(StructureKind.StandingTorch, 40f)];

        // One fire at its brightest: weaker, the blue of the night is the larger part of the light.
        Vector3 one = Pixel(Light(ambient, Map([At(StructureKind.Campfire, 0f)], gloom)), ambient, in grade);
        Vector3 all = Pixel(Light(ambient, Map(three, gloom)), ambient, in grade);

        (all.X / all.Y).Should().BeApproximately(one.X / one.Y, 0.07f * (one.X / one.Y), $"one fire is {one * 255f}, three are {all * 255f}");
        Vector3 was = Pixel(LightAsItWas(ambient, three, gloom), ambient, in grade);
        (was.X / was.Y).Should().BeLessThan(0.9f * (one.X / one.Y), "channel by channel these three turned yellow");
        all.X.Should().BeGreaterThan(one.X, "three fires are still brighter than one");
    }

    [Theory]
    [InlineData(19.7f)]
    [InlineData(23f)]
    public void Paving_UnderTheSameFires_IsNeverBrighterAtNightThanAtNoon(float hour)
    {
        TheShaderIsAsCopied();
        (Vector3 night, ColorGrade nightGrade, float gloom) = Night(hour);
        (Vector3 noon, ColorGrade noonGrade, _) = Night(12f);
        for (float distance = 0f; distance <= 180f; distance += 5f)
        {
            Vector3 fires = Map([At(StructureKind.Campfire, distance), At(StructureKind.StandingTorch, distance), At(StructureKind.WallTorch, distance)], gloom);

            float atNight = Luma(Pixel(Light(night, fires), night, in nightGrade));
            float atNoon = Luma(Pixel(Light(noon, fires), noon, in noonGrade));

            atNight.Should().BeLessThanOrEqualTo(atNoon + (1f / 255f), $"{distance} units from the fires");
        }
    }

    [Fact]
    public void Underground_FarFromALightButWithTheMapInUse_GivesTheSamePixels()
    {
        TheShaderIsAsCopied();
        ColorGrade grade = TimeOfDayGrading.Underground;
        List<Vector3> airs = [.. Enum.GetValues<MineKind>().Select(kind => MineLooks.Of(kind).Air)];
        airs.AddRange(new[] { BiomeKind.SunlessShore, BiomeKind.CrystalForest, BiomeKind.SeaOfFire, BiomeKind.AncientForest }
            .Select(region => DeepLooks.Of(region).Air));
        airs.AddRange(Enumerable.Range(0, 256).Select(step => new Vector3(step / 255f, step / 400f, step / 300f)));

        foreach (Vector3 ambient in airs)
        {
            // The map as it was: cleared to half the ambient in eight bits, and doubled by the shader.
            Vector3 before = Stored(ambient * 0.5f) * 2f;

            Vector3 now = Light(ambient, Vector3.Zero);

            Eight(Pixel(now, ambient, in grade)).Should().Be(Eight(Pixel(before, ambient, in grade)), $"the ambient is {ambient}");
        }
    }

    [Fact]
    public void OneLamp_ChangesByAtMostTwoSteps()
    {
        TheShaderIsAsCopied();
        ColorGrade grade = TimeOfDayGrading.Underground;
        foreach (Vector3 ambient in new[] { Night(23f).Ambient, Night(19.7f).Ambient, MineLooks.Of(MineKind.Stone).Air })
        {
            foreach (StructureKind kind in StationLights.Kinds)
            {
                for (float distance = 0f; distance <= 176f; distance += 4f)
                {
                    Lamp lamp = At(kind, distance);

                    Vector3 before = Pixel(LightAsItWas(ambient, [lamp], 1f), ambient, in grade);
                    Vector3 now = Pixel(Light(ambient, Map([lamp], 1f)), ambient, in grade);

                    Vector3 off = Vector3.Abs(now - before) * 255f;
                    MathF.Max(off.X, MathF.Max(off.Y, off.Z)).Should().BeLessThanOrEqualTo(2.01f, $"{kind} at {distance} over {ambient}");
                }
            }
        }
    }

    [Fact]
    public void FiresThatOverlap_AreNowhereBrighterThanTheyWere()
    {
        TheShaderIsAsCopied();
        (Vector3 ambient, ColorGrade grade, float gloom) = Night(23f);
        for (float distance = 0f; distance <= 176f; distance += 4f)
        {
            Lamp[] lamps = [.. s_porch.Select(kind => At(kind, distance))];

            Vector3 before = Pixel(LightAsItWas(ambient, lamps, gloom), ambient, in grade);
            Vector3 now = Pixel(Light(ambient, Map(lamps, gloom)), ambient, in grade);

            // By luminance: where the hue comes back from yellow, red rises as green falls.
            ((Luma(now) - Luma(before)) * 255f).Should().BeLessThanOrEqualTo(2.01f, $"at {distance}");
        }
    }

    [Fact]
    public void TheMap_HoldsTwoFullLampsOnTopOfEachOther()
    {
        float lampPeak = LampQuads.LampShare * LightMapRange.OfAQuad;

        LightMapRange.Held.Should().BeGreaterThanOrEqualTo(2f * lampPeak);
        LightMapRange.Held.Should().BeGreaterThan(LightMapRange.Ceiling, "the limit needs the channels the map still tells apart");
    }

    // The lines of CompositeShader that Light copies, and the numbers written into them.
    private static void TheShaderIsAsCopied()
    {
        string block = string.Join('\n', CompositeShader.FragmentSource.Split('\n').Select(line => line.Trim()));
        block.Should().Contain("vec3 ambient = floor((uAmbient * 127.5) + 0.5) / 127.5;")
            .And.Contain("vec3 light = ambient + (texture(uLight, uv).rgb * 3.0);")
            .And.Contain("float knee = min(2.0, max(ambient.r, max(ambient.g, ambient.b)) + 1.4);")
            .And.Contain("return light * ((knee + ((room * over) / (over + room))) / peak);")
            .And.Contain("return max(mapLight(uv) - 1.0, 0.0);")
            .And.Contain("vec3 light = uHasLightMap != 0 ? mapLight(uv) : uAmbient;");
    }

    // CompositeShader.mapLight.
    private static Vector3 Light(Vector3 ambient, Vector3 map)
    {
        Vector3 a = new(Step(ambient.X), Step(ambient.Y), Step(ambient.Z));
        Vector3 light = a + (map * LightMapRange.Held);
        float knee = MathF.Min(LightMapRange.Ceiling, MathF.Max(a.X, MathF.Max(a.Y, a.Z)) + (LampQuads.LampShare * LightMapRange.OfAQuad));
        float peak = MathF.Max(light.X, MathF.Max(light.Y, light.Z));
        if (peak <= knee)
        {
            return light;
        }

        float room = LightMapRange.Ceiling - knee;
        float over = peak - knee;
        return light * ((knee + (room * over / (over + room))) / peak);

        static float Step(float channel) => MathF.Floor((channel * 127.5f) + 0.5f) / 127.5f;
    }

    // What the lamps alone leave in the map: each quad added to black and stored in eight bits.
    private static Vector3 Map(IReadOnlyList<Lamp> lamps, float gloom)
    {
        Vector3 map = Vector3.Zero;
        foreach (Lamp lamp in lamps)
        {
            map = Stored(map + Added(LampQuads.MapColor(lamp.Color), lamp, gloom));
        }

        return map;
    }

    // The map as it was: cleared to half the ambient, the lamps added at their own colour, clipped at 2 by channel.
    private static Vector3 LightAsItWas(Vector3 ambient, IReadOnlyList<Lamp> lamps, float gloom)
    {
        Vector3 map = Stored(ambient * 0.5f);
        foreach (Lamp lamp in lamps)
        {
            map = Stored(map + Added(lamp.Color, lamp, gloom));
        }

        return map * 2f;
    }

    private static Vector3 Added(ColorRgba color, Lamp lamp, float gloom)
    {
        PointLight light = new(Vector2.Zero, lamp.Radius, lamp.Color, lamp.Intensity);
        (byte alpha, _) = LampQuads.QuadOf(in light, MathF.Pow(gloom, 1.1f), LampQuads.LampShare);
        float texel = MathF.Round(Math.Clamp(WorldLightingPass.LampFalloff(lamp.Distance / lamp.Radius), 0f, 1f) * 255f) / 255f;
        return new Vector3(color.R, color.G, color.B) / 255f * (alpha / 255f * texel);
    }

    private static Vector3 Stored(Vector3 c) => new(Eight(c).R / 255f, Eight(c).G / 255f, Eight(c).B / 255f);

    private static ColorRgba Eight(Vector3 c)
    {
        Vector3 k = Vector3.Clamp(c, Vector3.Zero, Vector3.One) * 255f;
        return new ColorRgba((byte)(k.X + 0.5f), (byte)(k.Y + 0.5f), (byte)(k.Z + 0.5f));
    }

    private static Vector3 Pixel(Vector3 light, Vector3 ambient, in ColorGrade grade) =>
        FireLightTests.Composite(s_paving, light, ambient, in grade, stepBack: true);

    private static float Luma(Vector3 c) => Vector3.Dot(c, ColorGrade.LumaWeights);

    private static (Vector3 Ambient, ColorGrade Grade, float Gloom) Night(float hour)
    {
        WorldSky sky = new(hour, 1440f, forcedRain: false);
        sky.Report.Hear(new ServerSky(Moon: MoonPhase.FullMoon));
        sky.Update(0f);
        ColorGrade grade = TimeOfDayGrading.Sample(sky.Clock.Hour, 0f, sky.Scene.Light.Moon, 0f);
        return (sky.Scene.SceneAmbient, grade, sky.Scene.Gloom);
    }

    private static Lamp At(StructureKind kind, float distance)
    {
        StationLights.TryGet(kind, out StationLight light).Should().BeTrue();
        return new Lamp(light.Color, light.Intensity, light.Radius, distance);
    }

    private readonly record struct Lamp(ColorRgba Color, float Intensity, float Radius, float Distance);
}
