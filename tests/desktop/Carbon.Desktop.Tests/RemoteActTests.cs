// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Player.Combat;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What another player does is drawn from their act (ADR-135), as long as the same of the own hero.</summary>
public sealed class RemoteActTests
{
    private const ulong Other = 700UL;

    public static TheoryData<uint> WeaponsAndTools() =>
        [.. ItemRules.LoadShippedDefaults().Items.All.ToArray()
            .Where(static item => item.Category is ItemCategory.Weapon or ItemCategory.Tool)
            .Select(static item => item.Id)];

    [Theory]
    [InlineData(PlayerAct.Eat, ActionAnimationKind.ConsumeItem)]
    [InlineData(PlayerAct.Drink, ActionAnimationKind.Drink)]
    [InlineData(PlayerAct.Reach, ActionAnimationKind.Reach)]
    [InlineData(PlayerAct.Hammer, ActionAnimationKind.Hammer)]
    [InlineData(PlayerAct.Fell, ActionAnimationKind.Fell)]
    [InlineData(PlayerAct.Till, ActionAnimationKind.Till)]
    [InlineData(PlayerAct.Sow, ActionAnimationKind.Sow)]
    [InlineData(PlayerAct.Pour, ActionAnimationKind.Pour)]
    [InlineData(PlayerAct.Pluck, ActionAnimationKind.Pluck)]
    [InlineData(PlayerAct.Dig, ActionAnimationKind.Dig)]
    [InlineData(PlayerAct.Kneel, ActionAnimationKind.Kneel)]
    public async Task AnAct_PosesTheOtherPlayerTowardsItsAim(PlayerAct act, ActionAnimationKind kind)
    {
        MultiplayerSession session = Arrange();

        Act(session, act, itemId: 0);

        RemoteEntityView view = session.RemoteEntities.Should().ContainSingle().Subject;
        view.ActiveActionKind.Should().Be(kind);
        view.AttackAnimDuration.Should().Be(PlayerActDurations.Seconds(act));
        view.FacingDirection.Should().Be(Vector2.UnitX);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Theory]
    [MemberData(nameof(WeaponsAndTools))]
    public async Task ASwing_LastsAsLongAsTheOwnOne(uint itemId)
    {
        MultiplayerSession session = Arrange();
        ItemRules.LoadShippedDefaults().Items.TryGet(itemId, out ItemArchetype? held).Should().BeTrue();
        ActionAnimationKind own = ActionAnimationRules.KindOf(PlayerAct.Swing, held);

        Act(session, PlayerAct.Swing, (ushort)itemId);

        RemoteEntityView view = session.RemoteEntities.Should().ContainSingle().Subject;
        view.ActiveActionKind.Should().Be(own);
        view.AttackAnimDuration.Should().Be(ActionDurations.Seconds(own, view.ComboStep));
        await session.DisposeAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task AnActOfSomebodyUnknown_PosesNobody()
    {
        MultiplayerSession session = Arrange();
        using PlayerActedEvent packet = new() { NetworkId = Other + 1UL, Act = PlayerAct.Kneel };

        session.Feature<OtherActsSession>().OnPlayerActedEvent(packet);

        session.RemoteEntities.Should().ContainSingle().Which.ActiveActionKind.Should().Be(ActionAnimationKind.None);
        await session.DisposeAsync().ConfigureAwait(true);
    }

    private static MultiplayerSession Arrange()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = Other,
            Kind = EntityKind.Player,
            Name = "other",
            PositionX = 100f,
            PositionY = 100f,
            Radius = 8f,
            CurrentHealth = 30f,
            MaxHealth = 30f,
        };
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);
        return session;
    }

    private static void Act(MultiplayerSession session, PlayerAct act, ushort itemId)
    {
        using PlayerActedEvent packet = new() { NetworkId = Other, Act = act, ItemId = itemId, AimX = 190f, AimY = 100f };
        session.Feature<OtherActsSession>().OnPlayerActedEvent(packet);
    }
}
