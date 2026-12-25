// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A cast somebody else made is shown as long as one of the player's own, and lands where it was aimed.</summary>
public sealed class RemoteCastTests
{
    [Theory]
    [InlineData(TestSkillIds.ThunderstrikeId, ActionAnimationKind.LightningStrike, 90f)]
    [InlineData(TestSkillIds.IronAegisId, ActionAnimationKind.GuardAegis, 0f)]
    public async Task SkillCastBroadcast_ShowsTheSkillsLengthAndImpact(ushort skillId, ActionAnimationKind kind, float impact)
    {
        MultiplayerSession session = new(new DesktopOptions());
        session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        using EntitySpawn spawn = new()
        {
            NetworkId = 700,
            Kind = EntityKind.Player,
            Name = "other",
            PositionX = 100f,
            PositionY = 100f,
            Radius = 8f,
            CurrentHealth = 10f,
            MaxHealth = 10f,
        };
        session.Feature<RemoteEntitySession>().OnEntitySpawn(spawn);
        using SkillCastBroadcast cast = new() { CasterNetworkId = 700, AbilitySlot = (byte)skillId, AimX = 190f, AimY = 100f };

        RemoteEntitySession remotes = (RemoteEntitySession)typeof(MultiplayerSession)
            .GetField("_remotes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(session)!;
        remotes.OnSkillCastBroadcast(cast);

        RemoteEntityView view = session.RemoteEntities.Should().ContainSingle().Subject;
        view.ActiveActionKind.Should().Be(kind);
        view.AttackAnimDuration.Should().Be(ActionDurations.Seconds(kind));
        view.ImpactDistance.Should().BeApproximately(impact, 0.01f);
        await session.DisposeAsync().ConfigureAwait(true);
    }
}
