// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.Maps.Biomes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The signs of the underworld: how far apart, when none, and that eyes are never reached.</summary>
public sealed class DreadSignsTests
{
    private const float Tile = 32f;
    private const float Step = 0.05f;
    private const float Light = 4f * Tile;

    [Theory]
    [InlineData(1u, 1f)]
    [InlineData(2u, 0.5f)]
    [InlineData(3u, 0.1f)]
    public void An_hour_of_walking_keeps_the_calm_long_and_uneven(uint chance, float level)
    {
        List<Heard> heard = Walk(chance, level, minutes: 60);
        float least = DreadSigns.GapAt(level);
        float most = least * (1f + DreadSigns.GapSpread);
        List<float> gaps = [];
        int answers = 0;
        for (int i = 1; i < heard.Count; i++)
        {
            heard[i].Kind.Should().NotBe(heard[i - 1].Kind, "no sign comes twice in a row");
            float gap = heard[i].Began - heard[i - 1].Ended;
            if (gap <= DreadSigns.SilenceSeconds + 1f)
            {
                (heard[i].Kind is SignKind.Eyes or SignKind.Shape).Should().BeTrue("an answer is seen");
                answers++;
                continue;
            }

            // The held breath after a sign comes before the calm.
            gap.Should().BeInRange(least - Step, most + DreadSigns.SilenceSeconds + 1f);
            gaps.Add(gap);
        }

        gaps.Should().NotBeEmpty();
        answers.Should().BeLessThan(heard.Count * 3 / 10, "most signs come to nothing");
        if (gaps.Count > 4)
        {
            gaps.Should().Contain(gap => MathF.Abs(gap - gaps[0]) > 2f, "the gap is no beat that can be learned");
        }
    }

    // The table of docs/art/dread.md: how often a sign comes in ten minutes, over a hundred seeded hours.
    [Theory]
    [InlineData(BiomeKind.GlowcapForest, 0.1f, 1.8f, 2.3f, 0.5f)]
    [InlineData(BiomeKind.SunlessShore, 0.1f, 1.8f, 2.3f, 0.5f)]
    [InlineData(BiomeKind.CrystalForest, 0.1f, 1.8f, 2.3f, 0.5f)]
    [InlineData(BiomeKind.SeaOfFire, 0.1f, 1.8f, 2.3f, 0.5f)]
    [InlineData(BiomeKind.GlowcapForest, 1f, 9.5f, 11.5f, 2.1f)]
    [InlineData(BiomeKind.SunlessShore, 1f, 9.5f, 11.5f, 2.1f)]
    [InlineData(BiomeKind.CrystalForest, 1f, 9.5f, 11.5f, 2.1f)]
    [InlineData(BiomeKind.SeaOfFire, 1f, 9.5f, 11.5f, 2.1f)]
    public void Signs_stay_rare(BiomeKind region, float level, float fewest, float most, float mostOfOne)
    {
        int[] counts = new int[(int)SignKind.Groan + 1];
        int total = 0;
        for (uint seed = 1; seed <= 100; seed++)
        {
            foreach (Heard heard in Walk(seed * 2654435761u, level, 60, region))
            {
                counts[(int)heard.Kind]++;
                total++;
            }
        }

        // A hundred hours are six hundred times ten minutes.
        (total / 600f).Should().BeInRange(fewest, most);
        counts.Should().OnlyContain(count => count / 600f <= mostOfOne);
    }

    [Fact]
    public void The_lowest_dread_leaves_minutes_between_signs() =>
        DreadSigns.GapAt(0f).Should().BeGreaterThanOrEqualTo(180f);

    [Fact]
    public void A_fight_ends_the_sign_and_begins_none()
    {
        DreadSigns signs = new(7u);
        Ground ground = new();
        Vector2 hero = Vector2.Zero;
        Until(signs, ground, hero, _ => true);

        for (int i = 0; i < 20 * 600; i++)
        {
            signs.Advance(Around(hero, walking: true, fight: true), 1f, ground, Step);
            signs.Current.Kind.Should().Be(SignKind.None);
        }

        signs.Advance(Around(hero, walking: true, fight: false), 1f, ground, Step);
        signs.Current.Kind.Should().Be(SignKind.None, "no sign begins the moment a fight ends");
    }

    [Fact]
    public void Eyes_are_gone_before_one_can_reach_or_light_them()
    {
        DreadSigns signs = new(11u);
        Ground ground = new();
        Vector2 hero = Vector2.Zero;
        Until(signs, ground, hero, sign => sign.Kind == SignKind.Eyes);
        Vector2 at = signs.Current.Place;
        Vector2.Distance(hero, at).Should().BeGreaterThan(Light);

        for (int i = 0; i < 2000 && signs.Current.Kind == SignKind.Eyes; i++)
        {
            hero += Vector2.Normalize(at - hero) * 4f;
            signs.Advance(Around(hero, walking: true, fight: false), 1f, ground, Step);
            if (signs.Current.Kind == SignKind.Eyes)
            {
                Vector2.Distance(hero, signs.Current.Place).Should().BeGreaterThan(Light);
            }
        }

        signs.Current.Kind.Should().NotBe(SignKind.Eyes);
    }

    [Fact]
    public void Eyes_are_gone_at_once_when_the_light_grows_or_someone_stands_there()
    {
        foreach (bool light in new[] { true, false })
        {
            DreadSigns signs = new(11u);
            Ground ground = new();
            Until(signs, ground, Vector2.Zero, sign => sign.Kind == SignKind.Eyes);
            SignSurroundings around = Around(Vector2.Zero, walking: false, fight: false);
            ground.Taken = !light;

            signs.Advance(light ? around with { LightRadius = 20f * Tile } : around, 1f, ground, Step);

            signs.Current.Kind.Should().Be(SignKind.None);
        }
    }

    [Fact]
    public void A_sign_that_is_seen_gives_way_to_a_warning()
    {
        DreadSigns signs = new(11u);
        Ground ground = new();
        Until(signs, ground, Vector2.Zero, sign => sign.Kind == SignKind.Eyes);
        ground.Warned = true;

        signs.Advance(Around(Vector2.Zero, walking: false, fight: false), 1f, ground, Step);

        signs.Current.Kind.Should().Be(SignKind.None);
    }

    [Fact]
    public void A_seen_sign_takes_no_tile_the_ground_refuses()
    {
        DreadSigns signs = new(5u);
        Ground ground = new() { Taken = true };
        for (int i = 0; i < 20 * 3600; i++)
        {
            signs.Advance(Around(Vector2.Zero, walking: false, fight: false), 1f, ground, Step);
            signs.Current.Kind.Should().NotBe(SignKind.Eyes).And.NotBe(SignKind.Shape);
        }
    }

    [Fact]
    public void A_sign_running_allocates_nothing()
    {
        DreadSigns signs = new(13u);
        Ground ground = new();
        SignSurroundings around = Around(Vector2.Zero, walking: false, fight: false);

        int running = 0;

        AllocationResult window = AllocationProbe.Measure(4000, warmupIterations: 4000, _ =>
        {
            signs.Advance(around, 1f, ground, 0.5f);
            running += signs.Current.Kind != SignKind.None ? 1 : 0;
        });

        running.Should().BeGreaterThan(0, "signs ran while it was measured");

        window.Bytes.Should().Be(0, $"the signs are advanced every frame ({window})");
    }

    private static SignSurroundings Around(Vector2 hero, bool walking, bool fight) =>
        new(BiomeKind.GlowcapForest, hero, Vector2.UnitX, Tile, Light, walking, fight);

    private static void Until(DreadSigns signs, Ground ground, Vector2 hero, Func<Sign, bool> wanted)
    {
        for (int i = 0; i < 20 * 7200; i++)
        {
            signs.Advance(Around(hero, walking: false, fight: false), 1f, ground, Step);
            if (signs.Current.Kind != SignKind.None && wanted(signs.Current))
            {
                return;
            }
        }

        throw new InvalidOperationException("No such sign came in two hours.");
    }

    // The hero walks six seconds, stands two.
    private static List<Heard> Walk(uint chance, float level, int minutes, BiomeKind region = BiomeKind.GlowcapForest)
    {
        DreadSigns signs = new(chance);
        Ground ground = new();
        List<Heard> heard = [];
        uint last = 0;
        Vector2 hero = Vector2.Zero;
        for (int i = 0; i < minutes * 60 * 20; i++)
        {
            float time = i * Step;
            bool walking = time % 8f < 6f;
            hero.X += walking ? 3f : 0f;
            signs.Advance(Around(hero, walking, fight: false) with { Region = region }, level, ground, Step);
            Sign sign = signs.Current;
            if (sign.Kind != SignKind.None && sign.Number != last)
            {
                last = sign.Number;
                heard.Add(new Heard(sign.Kind, time, time));
            }
            else if (sign.Kind != SignKind.None)
            {
                heard[^1] = heard[^1] with { Ended = time };
            }
        }

        return heard;
    }

    private readonly record struct Heard(SignKind Kind, float Began, float Ended);

    private sealed class Ground : IDreadGround
    {
        public bool Taken { get; set; }

        public bool IsClear(int tileX, int tileY) => !this.Taken;

        public bool IsStillWater(int tileX, int tileY) => !this.Taken;

        public bool IsCrystal(int tileX, int tileY) => !this.Taken;

        public bool IsRock(int tileX, int tileY) => true;

        public bool Warned { get; set; }

        public bool IsWarned(Vector2 place) => this.Warned;
    }
}
