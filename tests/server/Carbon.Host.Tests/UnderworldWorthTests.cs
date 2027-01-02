// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Application.World;
using Carbon.Application.World.Monsters;
using Carbon.Creatures.Events;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What a kill under the ground of the underworld pays beside the same kill on the surface (ADR-227).</summary>
public sealed class UnderworldWorthTests
{
    [Fact]
    public void RewardOf_TheSameMonsterBelow_IsTheWorldsMultipleOfTheSurfaces()
    {
        RecordingSink sink = new();
        WorldDirectory directory = TestWorld.CreateDirectory(sink, d => d);
        MonsterSpawnedEvent born = new(default, 0, 30, IsElite: false, IsNight: false, Vector2.Zero);

        ulong above = RewardIn("overworld", born);
        ulong below = RewardIn("underworld", born);

        float multiplier = Spawning("underworld");
        multiplier.Should().BeGreaterThan(1f);
        below.Should().Be((ulong)Math.Round(above * (double)multiplier));

        ulong RewardIn(string worldId, in MonsterSpawnedEvent spawned)
        {
            AuthoritativeWorld world = directory.Worlds.Single(w => w.WorldId == worldId);
            return new MonsterWorth(WorldProbe.DerivedStatsOf(world), WorldProbe.CreatureSystemsOf(world)).RewardOf(400f, in spawned);
        }

        float Spawning(string worldId) =>
            WorldProbe.CreatureSystemsOf(directory.Worlds.Single(w => w.WorldId == worldId)).Spawner.ExperienceMultiplier;
    }
}
