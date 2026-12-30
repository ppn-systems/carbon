// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Skills.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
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
    [InlineData(TestSkillIds.ThunderstrikeId, ActionAnimationKind.LightningStrike, 90f, false)]
    [InlineData(TestSkillIds.IronAegisId, ActionAnimationKind.GuardAegis, 0f, false)]
    // A passive is read from its scroll: the pose is seen and nothing is heard.
    [InlineData((ushort)10, ActionAnimationKind.SelfAura, 0f, true)]
    public async Task SkillCastEvent_ShowsTheSkillsLengthAndImpact(ushort skillId, ActionAnimationKind kind, float impact, bool silent)
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        using EntityEnteredViewEvent spawn = new()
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
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);
        using SkillCastEvent cast = new() { CasterNetworkId = 700, AbilitySlot = (byte)skillId, AimX = 190f, AimY = 100f };

        session.Feature<OtherActsSession>().OnSkillCastEvent(cast);

        RemoteEntityView view = session.RemoteEntities.Should().ContainSingle().Subject;
        view.ActiveActionKind.Should().Be(kind);
        view.AttackAnimDuration.Should().Be(ActionDurations.Seconds(kind));
        view.ImpactDistance.Should().BeApproximately(impact, 0.01f);
        view.SilentAct.Should().Be(silent);
        await session.DisposeAsync().ConfigureAwait(true);
    }
}
