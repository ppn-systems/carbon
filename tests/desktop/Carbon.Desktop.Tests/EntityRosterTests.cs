// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Core.Entities;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Who is here: who left or was killed, the hit that comes after the despawn, forgetting, and the target.</summary>
public sealed class EntityRosterTests
{
    private readonly EntityRoster _roster = new(new Lock());

    [Theory]
    [InlineData(0f, true)]
    [InlineData(2f, true)]
    [InlineData(2.1f, false)]
    public void Departed_AMonsterAtTwoPercentOrLess_PlaysItsDeath(float health, bool dies)
    {
        RemoteEntityState wolf = this.Came(5UL, EntityKind.Monster, health);
        _roster.Leave(5UL, out _).Should().BeTrue();

        _roster.Departed(wolf, View(wolf));

        this.Dying().Should().Be(dies ? 1 : 0);
        _roster.Count.Should().Be(0);
    }

    [Fact]
    public void TryKillDeparted_TheHitAfterTheDespawn_PlaysTheDeathOnce()
    {
        RemoteEntityState wolf = this.Came(5UL, EntityKind.Monster, 100f);
        _ = _roster.Leave(5UL, out _);
        _roster.Departed(wolf, View(wolf));
        _roster.TryFindDeparted(5UL, out _).Should().BeTrue("a hit that does not kill only asks where it was");

        _roster.TryKillDeparted(5UL, out _).Should().BeTrue();

        this.Dying().Should().Be(1);
        _roster.TryKillDeparted(5UL, out _).Should().BeFalse();
    }

    [Fact]
    public void ForgetEverybody_ForgetsTheFiguresTheDeathsTheDeparturesAndTheTarget()
    {
        RemoteEntityState wolf = this.Came(5UL, EntityKind.Monster, 100f);
        this.Came(6UL, EntityKind.Monster, 100f);
        _roster.Slain(View(wolf));
        _roster.Target.Choose(6UL);
        int revision = _roster.Revision;

        _roster.ForgetEverybody();

        _roster.Count.Should().Be(0);
        this.Dying().Should().Be(0);
        _roster.Target.NetworkId.Should().Be(0UL, "a target goes with its world");
        _roster.Revision.Should().NotBe(revision);
    }

    [Fact]
    public void ForgetAllButTheFigures_KeepsThoseAlreadyAnnounced_ButTheOwnHero()
    {
        this.Came(1UL, EntityKind.Player, 100f);
        this.Came(6UL, EntityKind.Monster, 100f);
        _roster.Target.Choose(6UL);

        _roster.ForgetAllButTheFigures(ownNetworkId: 1UL);

        _roster.Count.Should().Be(1);
        _roster.TryGet(6UL, out _).Should().BeTrue();
        _roster.Target.NetworkId.Should().Be(0UL);
    }

    [Fact]
    public void Target_ChoosesTheLivingOnly_AndGoesWithItsFigure()
    {
        this.Came(5UL, EntityKind.Monster, 0f);
        this.Came(6UL, EntityKind.Monster, 100f);
        _roster.Target.Choose(5UL);
        _roster.Target.NetworkId.Should().Be(0UL);

        _roster.Target.Choose(6UL);
        _ = _roster.Leave(6UL, out _);

        _roster.Target.NetworkId.Should().Be(0UL);
    }

    [Fact]
    public void ChooseNextHostile_GoesThroughTheMonstersByDistance()
    {
        this.Came(5UL, EntityKind.Monster, 100f, x: 30f);
        this.Came(6UL, EntityKind.Monster, 100f, x: 10f);
        this.Came(7UL, EntityKind.Player, 100f, x: 1f);
        this.Came(8UL, EntityKind.Monster, 100f, x: 900f);

        ulong[] chosen = new ulong[3];
        for (int i = 0; i < chosen.Length; i++)
        {
            _roster.Target.ChooseNextHostile(Vector2.Zero, 340f).Should().BeTrue();
            chosen[i] = _roster.Target.NetworkId;
        }

        chosen.Should().Equal(6UL, 5UL, 6UL);
        _roster.Target.ChooseNextHostile(new Vector2(-5_000f, 0f), 340f).Should().BeFalse();
        _roster.Target.NetworkId.Should().Be(0UL);
    }

    private static RemoteEntityView View(RemoteEntityState figure) =>
        new(figure.NetworkId, figure.Kind, figure.Name, figure.Motion.Position, figure.Motion.Velocity, figure.Radius, figure.CurrentHealth, figure.MaxHealth);

    private RemoteEntityState Came(ulong id, EntityKind kind, float health, float x = 0f)
    {
        using EntityEnteredViewEvent spawn = new() { NetworkId = id, Kind = kind, PositionX = x, CurrentHealth = health, MaxHealth = 100f };
        RemoteEntityState figure = RemoteEntityState.FromSpawn(spawn, nameKey: null);
        _roster.Came(figure, serverTime: 0.0, player: Vector2.Zero);
        return figure;
    }

    private int Dying() => _roster.CopyDyingTo(new DyingMonsterView[4]);
}
