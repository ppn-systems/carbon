// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The keeper's fire shows where its blows will reach when no torch burns near (ADR-227 D10).</summary>
public sealed class KeeperFireLightTests
{
    [Fact]
    public void Collect_LightsTheKeeperAlone()
    {
        List<PointLight> lights = new();

        KeeperFireLight.Collect(lights, [Seen(RootFireKeeper.ArchetypeId), Seen(1)], lightMap: true);

        lights.Should().ContainSingle("only the keeper carries the Root Fire");
    }

    [Theory]
    [InlineData(AttackKind.Spell, AttackAreaShape.Circle, 400f)]
    [InlineData(AttackKind.Spell, AttackAreaShape.Cone, 100f)]
    [InlineData(AttackKind.Melee, AttackAreaShape.Circle, 100f)]
    public void Add_LightsTheZoneOfABlowBeingRaised(AttackKind kind, AttackAreaShape shape, float litAt)
    {
        List<PointLight> lights = new();
        AttackPhaseView attack = new(kind, AttackPhase.Windup, 0.5f, new Vector2(400f, 0f), Vector2.UnitX, 90f, 1f, shape, 0);

        KeeperFireLight.Add(lights, new Vector2(100f, 0f), in attack, lightMap: true);

        lights.Should().HaveCount(2);
        lights[1].Position.X.Should().Be(litAt);
        lights[1].Radius.Should().BeGreaterThan(90f, "the rim of the zone lies inside the light");
    }

    [Fact]
    public void Add_IsWeakerWithoutALightMap_SoItDoesNotVeilThePicture()
    {
        List<PointLight> mapped = new();
        List<PointLight> unmapped = new();

        KeeperFireLight.Add(mapped, Vector2.Zero, default, lightMap: true);
        KeeperFireLight.Add(unmapped, Vector2.Zero, default, lightMap: false);

        unmapped[0].Intensity.Should().BeLessThan(mapped[0].Intensity);
    }

    private static RemoteEntityView Seen(ushort archetype) =>
        new(archetype, EntityKind.Monster, "seen", Vector2.Zero, Vector2.Zero, 28f, 1f, 1f, archetype);
}
