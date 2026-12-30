// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Overlays.Plates;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Desktop.Rendering.World.Underground.Motherlode;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Rift;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What shows of figures and dangers under the ground.</summary>
public sealed class UndergroundFigureTests
{
    [Fact]
    public void The_edge_of_a_poison_pool_is_the_servers_radius()
    {
        float radius = RiftArenaLayout.PoolRadiusTiles * 32f;
        for (int step = 0; step < PoolCells.RimSteps(radius); step++)
        {
            if (!PoolCells.TryRim(step, radius, out float x, out float y))
            {
                continue;
            }

            (MathF.Sqrt((x * x) + (y * y)) + (PoolCells.Cell * 0.5f)).Should().BeApproximately(radius, 1e-3f);
        }

        int widest = PoolCells.HalfRow(0, radius);
        (widest * PoolCells.Cell).Should().BeApproximately(radius, PoolCells.Cell);
        PoolCells.HalfRow((int)(radius / PoolCells.Cell) + 1, radius).Should().Be(-1);
    }

    [Fact]
    public void A_normal_monster_has_a_foot_light_that_names_nothing()
    {
        RemoteEntityView normal = new(1UL, EntityKind.Monster, "bat", new Vector2(600f, 0f), Vector2.Zero, 8f, 10f, 10f);

        MonsterRankLight.TryGet(in normal, 1f, 0f, out _).Should().BeFalse("under the sky it has none");
        MonsterRankLight.TryGetFootLight(in normal, 1f, out PointLight foot).Should().BeTrue();
        PlateNight.Shows(in normal, 360_000f, 1f, [foot]).Should().BeFalse("a shape in the dark is not a name");
        PlateNight.Shows(in normal, 360_000f, 1f, [foot with { Unnaming = false }]).Should().BeTrue();

        RemoteEntityView elite = normal with { Rank = MonsterRank.Elite };
        MonsterRankLight.TryGetFootLight(in elite, 1f, out _).Should().BeFalse();
    }

    [Fact]
    public void Foot_lights_are_kept_nearest_first()
    {
        FootLights feet = new();
        for (int i = 0; i < FootLights.Most + 6; i++)
        {
            feet.Add(new PointLight(new Vector2(1000f - (i * 10f), 0f), 44f, new ColorRgba(1, 2, 3), 0.2f));
        }

        List<PointLight> lights = new();
        feet.HandNearestTo(lights, Vector2.Zero);

        lights.Should().HaveCount(FootLights.Most);
        lights.Max(l => l.Position.X).Should().Be(1000f - (6 * 10f));
    }

    [Fact]
    public void The_lights_added_under_the_ground_stay_within_two_dozen()
    {
        (ArenaTorches.Count + ArenaFloorEffects.CrackLights + FootLights.Most).Should().BeLessThanOrEqualTo(24);

        // The chest of a crypt and the way out are one light each.
        (CaveEffects.MostLights + FootLights.Most + 2).Should().BeLessThanOrEqualTo(24);
    }
}
