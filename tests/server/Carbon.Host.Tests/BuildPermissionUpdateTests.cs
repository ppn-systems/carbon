// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;
using RecordingOutboundSink = Carbon.Host.Tests.AuthoritativeWorldMultiplayerTests.RecordingOutboundSink;

namespace Carbon.Host.Tests;

/// <summary>Characterization of <see cref="AuthoritativeWorld.TryUpdateBuildPermission"/> refusals (ADR-046 D3).</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class BuildPermissionUpdateTests
{
    private const ulong OwnerConn = 9501UL;
    private const ulong GuestConn = 9502UL;

    [Theory]
    [InlineData(OwnerConn, "", OpStatus.Invalid)]
    [InlineData(OwnerConn, "   ", OpStatus.Invalid)]
    [InlineData(OwnerConn, "Nobody", OpStatus.NotFound)]
    [InlineData(OwnerConn, "ownerhero", OpStatus.Invalid)]
    [InlineData(4242UL, "GuestHero", OpStatus.Forbidden)]
    [InlineData(OwnerConn, "GUESTHERO", OpStatus.Ok)]
    public void TryUpdateBuildPermission_ByTargetName_ReturnsStatus(ulong conn, string target, OpStatus expected)
    {
        AuthoritativeWorld world = CreateWorld();

        world.TryUpdateBuildPermission(conn, target, allow: true).Should().Be(expected);
    }

    [Fact]
    public void TryUpdateBuildPermission_GrantThenRevoke_TogglesTheTable()
    {
        AuthoritativeWorld world = CreateWorld();

        world.TryUpdateBuildPermission(OwnerConn, "GuestHero", allow: true).Should().Be(OpStatus.Ok);
        world.TryUpdateBuildPermission(OwnerConn, "GuestHero", allow: false).Should().Be(OpStatus.Ok, "revoking is accepted too");
    }

    private static AuthoritativeWorld CreateWorld()
    {
        AuthoritativeWorld world = new(
            1337UL,
            32f,
            0.0008f,
            30,
            Substitute.For<IChunkDeltaStore>(),
            Substitute.For<ICharacterStore>(),
            new RecordingOutboundSink(),
            entropy: TestGameplayEntropy.Create(1337UL), time: new ManualClock());
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        Enter(world, OwnerConn, "OwnerHero", spawn);
        Enter(world, GuestConn, "GuestHero", spawn);
        return world;
    }

    private static void Enter(AuthoritativeWorld world, ulong conn, string name, Vector2 pos)
    {
        CharacterRecord record = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            name,
            1,
            default,
            pos.X,
            pos.Y,
            100f,
            100f,
            SelectedHotbarSlot: 0,
            InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)),
            DateTimeOffset.UnixEpoch);
        world.TryEnterWorld(conn, record).Status.Should().Be(OpStatus.Ok);
    }
}
