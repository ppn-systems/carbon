// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Only a pet swings at its hit; players announce their swing by their act (ADR-135) and monsters by their phases.</summary>
public sealed class RemoteStrikeSwingTests
{
    private const ulong Attacker = 700UL;
    private const ulong Defender = 701UL;

    [Fact]
    public async Task APetsPoisonPulse_StartsNoSwingAndTurnsNobody()
    {
        MultiplayerSession session = Arrange(EntityKind.Pet, weapon: 0);
        Vector2 facing = View(session).FacingDirection;

        Hit(session, damage: 3f, statusEffectId: 2);

        View(session).ActiveActionKind.Should().Be(ActionAnimationKind.None);
        View(session).FacingDirection.Should().Be(facing);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task TheNoticeOfADeath_StartsNoSwing()
    {
        MultiplayerSession session = Arrange(EntityKind.Pet, weapon: 0);

        Hit(session, damage: 0f, statusEffectId: 0, isKilled: true);

        View(session).ActiveActionKind.Should().Be(ActionAnimationKind.None);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task APetsBlow_StartsASwing()
    {
        MultiplayerSession session = Arrange(EntityKind.Pet, weapon: 0);

        Hit(session, damage: 5f, statusEffectId: 0);

        View(session).ActiveActionKind.Should().Be(ActionAnimationKind.MonsterStrike);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Theory]
    [InlineData(EntityKind.Player)]
    [InlineData(EntityKind.Monster)]
    public async Task AHitOfWhoeverAnnouncesTheirSwing_StartsNone(EntityKind kind)
    {
        MultiplayerSession session = Arrange(kind, weapon: 0);

        Hit(session, damage: 5f, statusEffectId: 0);

        View(session).ActiveActionKind.Should().Be(ActionAnimationKind.None);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    private static MultiplayerSession Arrange(EntityKind kind, ushort weapon)
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        Spawn(session, Attacker, kind, 100f, weapon);
        Spawn(session, Defender, EntityKind.Player, 140f, weapon: 0);
        return session;
    }

    private static void Spawn(MultiplayerSession session, ulong networkId, EntityKind kind, float x, ushort weapon)
    {
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = networkId,
            Kind = kind,
            Name = "other",
            PositionX = x,
            PositionY = 100f,
            Radius = 8f,
            CurrentHealth = 30f,
            MaxHealth = 30f,
            EquippedWeaponId = weapon,
        };
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);
    }

    private static void Hit(MultiplayerSession session, float damage, ushort statusEffectId, bool isKilled = false)
    {
        using CombatHitEvent hit = new()
        {
            AttackerNetworkId = Attacker,
            DefenderNetworkId = Defender,
            Damage = damage,
            RemainingHealth = isKilled ? 0f : 20f,
            IsKilled = isKilled,
            StatusEffectId = statusEffectId,
        };
        session.Feature<CombatHitSession>().OnCombatHitEvent(hit);
    }

    private static RemoteEntityView View(MultiplayerSession session) =>
        session.RemoteEntities.Should().ContainSingle(view => view.NetworkId == Attacker).Subject;
}
