// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Whoever stands up where they were killed is seen standing by the others.</summary>
public sealed class RevivedFigureTests
{
    private const ulong Other = 700UL;

    [Fact]
    public async Task ADeltaNewerThanTheDeath_ShowsThemStanding_AnOlderOneDoesNot()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        RemoteEntitySession remotes = session.Feature<RemoteEntitySession>();
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = Other,
            Kind = EntityKind.Player,
            Name = "other",
            Radius = 8f,
            CurrentHealth = 30f,
            MaxHealth = 30f,
        };
        remotes.OnEntityEnteredViewEvent(spawn);
        using EntityDeltaBatchEvent before = Delta(tick: 60UL, health: 30f);
        remotes.OnEntityDeltaBatchEvent(before);
        using CombatHitEvent kill = new() { AttackerNetworkId = 5UL, DefenderNetworkId = Other, Damage = 30f, IsKilled = true };
        session.Feature<CombatHitSession>().OnCombatHitEvent(kill);

        using EntityDeltaBatchEvent late = Delta(tick: 59UL, health: 12f);
        remotes.OnEntityDeltaBatchEvent(late);
        session.RemoteEntities.Should().ContainSingle().Which.CurrentHealth.Should().Be(0f, "the health is older than the death");

        using EntityDeltaBatchEvent revived = Delta(tick: 64UL, health: 15f);
        remotes.OnEntityDeltaBatchEvent(revived);
        session.RemoteEntities.Should().ContainSingle().Which.CurrentHealth.Should().Be(15f);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    private static EntityDeltaBatchEvent Delta(ulong tick, float health) => new()
    {
        ServerTick = tick,
        NetworkIds = new[] { Other },
        PositionsX = new[] { 0f },
        PositionsY = new[] { 0f },
        VelocitiesX = new[] { 0f },
        VelocitiesY = new[] { 0f },
        CurrentHealths = new[] { health },
    };
}
