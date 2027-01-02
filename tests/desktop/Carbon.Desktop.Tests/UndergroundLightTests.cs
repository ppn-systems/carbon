// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Common.Mines;
using Carbon.App.Rendering.PostProcessing;
using Carbon.App.Rendering.World.Underground;
using Carbon.App.Rendering.World.Underground.Motherlode;
using Carbon.App.VectorArt.Compilation.World;
using Carbon.App.VectorArt.Compiled;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The light of the places under the ground.</summary>
public sealed class UndergroundLightTests
{
    [Fact]
    public void A_cave_is_dark_alike_at_every_hour_and_an_arena_less_so()
    {
        SkyLight noon = SkyLightRule.For(Under(12f, arena: false));

        SkyLightRule.For(Under(0f, arena: false)).Ambient.Should().Be(noon.Ambient);
        SkyLightRule.For(Under(19f, arena: false)).Ambient.Should().Be(noon.Ambient);
        SkyLightRule.For(Under(12f, arena: true)).Ambient.X.Should().BeGreaterThan(noon.Ambient.X);
    }

    [Fact]
    public void A_cave_is_graded_alike_at_every_hour()
    {
        ColorGrade noon = TimeOfDayGrading.For(underground: true, 12f, 0f, 1f, 0f, 0f);

        TimeOfDayGrading.For(underground: true, 0f, 1f, 0f, 1f, 1f).Should().Be(noon);
        TimeOfDayGrading.For(underground: false, 0f, 0f, 1f, 0f, 0f).Should()
            .NotBe(TimeOfDayGrading.For(underground: false, 12f, 0f, 1f, 0f, 0f));
    }

    [Fact]
    public void A_soul_flame_and_its_light_have_one_colour()
    {
        string source = Path.Combine(
            DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory), "resources", "art", "props", "soul_brazier.cvg.json");
        CompiledPropLight light = PropArtCompiler.Compile(source).Light!.Value;
        Span<ColorRgba> layers = stackalloc ColorRgba[4];

        light.Colors.Should().HaveCountGreaterThan(1).And.OnlyHaveUniqueItems();
        foreach (ColorRgba colour in light.Colors)
        {
            SoulFlame.LayersOf(colour, layers);
            layers[1].Should().Be(colour);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_first_second_is_never_darker_than_the_place(bool reduceFlashes)
    {
        float last = ArrivalCurve.Brightness(0f, reduceFlashes);
        last.Should().Be(3f);
        for (int ms = 10; ms <= 3000; ms += 10)
        {
            float now = ArrivalCurve.Brightness(ms / 1000f, reduceFlashes);
            now.Should().BeInRange(1f, last);
            last = now;
        }

        last.Should().Be(1f);
    }

    [Fact]
    public void Torches_catch_one_after_another_and_all_burn_within_the_first_second()
    {
        for (int i = 1; i < ArenaTorches.Count; i++)
        {
            float age = 0.15f + (0.15f * i);
            ArrivalCurve.TorchShare(i - 1, ArenaTorches.Count, age, false, false).Should().Be(1f);
            ArrivalCurve.TorchShare(i, ArenaTorches.Count, age - 0.01f, false, false).Should().Be(0f);
        }

        ArrivalCurve.TorchShare(ArenaTorches.Count - 1, ArenaTorches.Count, 1f, false, false).Should().Be(1f);
    }

    [Fact]
    public void Reduce_motion_lights_every_torch_from_the_start_and_reduce_flashes_fades_them_together()
    {
        ArrivalCurve.TorchShare(5, ArenaTorches.Count, 0f, reduceMotion: true, reduceFlashes: false).Should().Be(1f);
        float first = ArrivalCurve.TorchShare(0, ArenaTorches.Count, 0.3f, false, true);
        ArrivalCurve.TorchShare(5, ArenaTorches.Count, 0.3f, false, true).Should().Be(first).And.BeApproximately(0.5f, 1e-4f);
    }

    [Fact]
    public void Arrival_starts_anew_under_the_ground_and_in_each_rift_room_only()
    {
        UndergroundArrival arrival = new();
        arrival.Advance(new UndergroundSpot(UndergroundPlace.Cave, 0), 0.1f);
        arrival.Advance(new UndergroundSpot(UndergroundPlace.Cave, 0), 0.5f);
        arrival.Advance(new UndergroundSpot(UndergroundPlace.Crypt, 0), 0.25f);
        arrival.Age.Should().BeApproximately(0.75f, 1e-4f);

        arrival.Advance(new UndergroundSpot(UndergroundPlace.RiftRoom, 1), 0.1f);
        arrival.Age.Should().Be(0f);
        arrival.Advance(new UndergroundSpot(UndergroundPlace.RiftRoom, 1), 0.1f);
        arrival.Advance(new UndergroundSpot(UndergroundPlace.RiftRoom, 2), 0.1f);
        arrival.Age.Should().Be(0f);
    }

    [Fact]
    public void Arrival_starts_anew_on_climbing_between_a_cave_and_the_underworld()
    {
        UndergroundArrival arrival = new();
        arrival.Advance(new UndergroundSpot(UndergroundPlace.Cave, 0), 0.1f);
        arrival.Advance(new UndergroundSpot(UndergroundPlace.Cave, 0), 5f);
        arrival.Advance(new UndergroundSpot(UndergroundPlace.Deep, 0), 0.1f);
        arrival.Age.Should().Be(0f);
        arrival.Advance(new UndergroundSpot(UndergroundPlace.Deep, 0), 5f);
        arrival.Advance(new UndergroundSpot(UndergroundPlace.Cave, 0), 0.1f);
        arrival.Age.Should().Be(0f);
    }

    [Fact]
    public void A_cave_is_darker_than_an_arena_which_is_darker_than_night_vision()
    {
        Vector3 cave = SkyLightRule.For(Under(12f, arena: false)).Ambient;
        Vector3 arena = SkyLightRule.For(Under(12f, arena: true)).Ambient;
        Vector3 nightVision = SkyLightRule.For(Under(12f, arena: false) with { NightVision = true }).Ambient;

        cave.X.Should().BeInRange(0.08f, arena.X - 0.05f);
        arena.X.Should().BeLessThan(nightVision.X);
        cave.Z.Should().BeGreaterThan(cave.X);
    }

    [Fact]
    public void Empty_hands_give_more_under_the_ground_and_every_item_light_more_still()
    {
        StillWorld world = new();

        PlayerLightProfile above = PlayerLightResolver.Resolve(world, world);
        PlayerLightProfile below = PlayerLightResolver.Resolve(world, world, underground: true);

        (below.Radius, below.Intensity).Should().Be((130f, 0.6f));
        below.Radius.Should().BeGreaterThan(above.Radius);
        below.Intensity.Should().BeGreaterThan(above.Intensity);
        int lights = 0;
        foreach (ItemArchetype item in ItemRules.LoadShippedDefaults().Items.All)
        {
            if (item.Light.EmitsLight)
            {
                lights++;
                item.Light.Radius.Should().BeGreaterThan(below.Radius);
                item.Light.Intensity.Should().BeGreaterThan(below.Intensity);
            }
        }

        lights.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Without_a_light_map_the_lantern_is_drawn_weaker_under_the_ground_only()
    {
        PlayerLightProfile lantern = PlayerLightResolver.Resolve(new StillWorld(), new StillWorld(), underground: true);

        HeroLantern.Drawn(in lantern, lightMap: true, underground: true).Should().Be(lantern);
        HeroLantern.Drawn(in lantern, lightMap: false, underground: false).Should().Be(lantern);
        HeroLantern.Drawn(in lantern, lightMap: false, underground: true).Intensity.Should().BeApproximately(0.36f, 0.001f);
    }

    [Fact]
    public void The_way_out_shows_the_daylight_of_the_hour_outside()
    {
        ColorRgba noon = OutsideDaylight.ColorAt(12f);
        ColorRgba dusk = OutsideDaylight.ColorAt(18.1f);
        ColorRgba night = OutsideDaylight.ColorAt(23f);

        (noon.B - noon.R).Should().BeInRange(-10, 15);
        dusk.R.Should().BeGreaterThan((byte)(dusk.B + 80));
        night.B.Should().BeGreaterThan((byte)(night.R + 60));
        OutsideDaylight.StrengthAt(23f).Should().BeLessThan(OutsideDaylight.StrengthAt(12f));
    }

    private static SkyConditions Under(float hour, bool arena) =>
        new(WorldKind.Dungeon, hour, MoonPhase.FullMoon, NightEventKind.None, NightEventPhase.None, 0f, false, 0f, false, arena);
}
