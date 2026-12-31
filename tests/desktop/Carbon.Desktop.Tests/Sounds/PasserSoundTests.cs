// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Audio.Creatures;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Audio.Voices.World;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Sounds;

/// <summary>Others are heard as they come near (prompt 337 D4).</summary>
public sealed class PasserSoundTests
{
    private const ushort Wolf = 103;
    private const ushort Golem = 102;
    private const ushort Harpy = 125;
    private const ushort Slime = 101;

    private readonly SoundHarness _harness = new();

    [Theory]
    [InlineData((ushort)0, (ushort)0, BiomeKind.LushPlains, StructureKind.None, "step_grass", 68f)]
    [InlineData((ushort)0, (ushort)0, BiomeKind.LushPlains, StructureKind.WoodFloor, "step_wood", 68f)]
    [InlineData((ushort)0, (ushort)0, BiomeKind.DuneDesert, StructureKind.None, "step_sand", 68f)]
    [InlineData(Wolf, (ushort)0, BiomeKind.FrozenTundra, StructureKind.None, "step_snow", 68f)]
    [InlineData((ushort)0, (ushort)441, BiomeKind.AlpinePeaks, StructureKind.None, "step_stone", 68f)]
    [InlineData((ushort)0, (ushort)440, BiomeKind.LushPlains, StructureKind.None, "hoof_soft", 81f)]
    [InlineData((ushort)0, (ushort)442, BiomeKind.LushPlains, StructureKind.StoneFloor, "hoof_hard", 81f)]
    [InlineData(Golem, (ushort)0, BiomeKind.LushPlains, StructureKind.None, "step_heavy", 110f)]
    [InlineData(Harpy, (ushort)0, BiomeKind.LushPlains, StructureKind.None, "wing_beat", 90f)]
    public void A_passer_steps_on_what_is_under_them(ushort archetype, ushort mount, BiomeKind biome, StructureKind floor, string file, float stride)
    {
        Passer passer = new(9, Vector2.Zero, archetype, Boss: false, mount, Aboard: false, Down: false, SwimState.Walking, biome, floor);

        // Half a stride to the first step, a whole one to the second.
        this.Walk(passer, stride * 1.6f, 2f);

        _harness.Sound.Started.Should().HaveCount(2).And.OnlyContain(name => name.StartsWith(file + "_", System.StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(Slime, false, SwimState.Walking)]
    [InlineData((ushort)0, true, SwimState.Walking)]
    [InlineData((ushort)0, false, SwimState.Swimming)]
    public void A_passer_without_a_step_is_silent(ushort archetype, bool down, SwimState swim)
    {
        this.Walk(new Passer(9, Vector2.Zero, archetype, false, 0, false, down, swim, BiomeKind.LushPlains, StructureKind.None), 400f, 4f);

        _harness.Sound.Started.Should().BeEmpty();
    }

    [Fact]
    public void A_crowd_has_four_voices_and_the_nearest_keep_them()
    {
        // Nearest first, as they are handed over; the two farthest stand to the left.
        float[] across = [60f, 100f, 140f, 180f, -300f, -340f];
        Passer[] crowd = new Passer[across.Length];
        for (float walked = 0f; walked <= 40f; walked += 2f)
        {
            for (int i = 0; i < crowd.Length; i++)
            {
                crowd[i] = Walker((ulong)(i + 1), new Vector2(across[i], walked));
            }

            _harness.World.Passers = crowd;
            _harness.Step();
        }

        _harness.Sound.Started.Should().HaveCount(PasserVoice.MaxVoices);
        _harness.Sound.Pans.Should().OnlyContain(pan => pan > 0f, "the four nearest are on the right");
    }

    [Fact]
    public void A_full_fight_silences_the_passers()
    {
        for (int i = 0; i < 4; i++)
        {
            _harness.Sound.Audio.PlayAt("thunder_crack", Vector2.Zero);
            _harness.Sound.Audio.PlayAt("boss_roar", Vector2.Zero);
            _harness.Sound.Audio.PlayAt("combat_boss_roar", Vector2.Zero);
            _harness.Sound.Audio.PlayAt("combat_skill_fire", Vector2.Zero);
        }

        _harness.Step();
        _harness.Sound.Audio.Engine.SfxLoadScale.Should().BeLessThan(1f, "the fight is full");
        _harness.Sound.Started.Clear();

        this.Walk(Walker(9, Vector2.Zero), 300f, 4f);

        _harness.Sound.Started.Should().BeEmpty();
    }

    [Fact]
    public void Who_comes_into_sight_is_no_news()
    {
        this.Walk(Walker(9, Vector2.Zero), 30f, 2f);
        _harness.Sound.Started.Should().BeEmpty("a walk begins with half a stride");

        // Gone, and back a long way further on.
        _harness.World.Passers = default;
        _harness.Step();
        this.Walk(Walker(9, new Vector2(300f, 0f)), 30f, 2f);

        _harness.Sound.Started.Should().BeEmpty();
    }

    [Fact]
    public void A_lost_link_forgets_every_passer()
    {
        this.Walk(Walker(9, Vector2.Zero), 30f, 2f);
        _harness.World.Around = _harness.World.Around with { Severed = true };
        _harness.Step();
        _harness.World.Around = _harness.World.Around with { Severed = false };
        this.Walk(Walker(9, new Vector2(30f, 0f)), 30f, 2f);

        _harness.Sound.Started.Should().BeEmpty("sixty units were walked, but in two walks");
    }

    [Fact]
    public void The_nearest_sixteen_within_reach_are_chosen_nearest_first()
    {
        NearestPassers nearest = new();
        nearest.Clear(new Vector2(1000f, 0f));
        nearest.Offer(99, new Vector2(1000f + NearestPassers.Earshot + 1f, 0f));
        for (int i = 0; i < 20; i++)
        {
            nearest.Offer(i, new Vector2(1000f + (20f * (20 - i)), 0f));
        }

        nearest.Count.Should().Be(NearestPassers.Capacity);
        List<int> chosen = [];
        for (int i = 0; i < nearest.Count; i++)
        {
            chosen.Add(nearest[i]);
        }

        chosen.Should().Equal(Enumerable.Range(4, 16).Reverse());
    }

    [Fact]
    public void Every_monster_and_every_mount_has_a_gait()
    {
        List<string> without = [];
        using JsonDocument monsters = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "monsters.json")));
        foreach (JsonElement monster in monsters.RootElement.GetProperty("monsters").EnumerateArray())
        {
            if (CreatureGaits.Of(monster.GetProperty("archetypeId").GetUInt16(), boss: false) is null)
            {
                without.Add(monster.GetProperty("id").ToString());
            }
        }

        int mounts = 0;
        using JsonDocument items = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "items.json")));
        foreach (JsonElement item in items.RootElement.GetProperty("items").EnumerateArray())
        {
            if (item.TryGetProperty("mountSpeed", out JsonElement speed) && speed.GetSingle() > 0f)
            {
                mounts++;
                if (MountGaits.Of(item.GetProperty("id").GetUInt16()) is null)
                {
                    without.Add(item.GetProperty("code").GetString()!);
                }
            }
        }

        mounts.Should().BeGreaterThan(0);
        without.Should().BeEmpty("add it to CreatureGaits or MountGaits");
    }

    private static Passer Walker(ulong id, Vector2 at) =>
        new(id, at, 0, false, 0, false, false, SwimState.Walking, BiomeKind.LushPlains, StructureKind.None);

    private void Walk(Passer passer, float way, float aStep)
    {
        Vector2 start = passer.Position;
        for (float walked = 0f; walked <= way; walked += aStep)
        {
            _harness.World.Passers = new[] { passer with { Position = start + new Vector2(0f, walked) } };
            _harness.Step();
        }
    }
}
