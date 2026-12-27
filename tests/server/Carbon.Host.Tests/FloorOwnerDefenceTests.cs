// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-136 D4: whose floor a piece stands on survives a save and a base defence battle.</summary>
public sealed class FloorOwnerDefenceTests
{
    [Fact]
    public async Task Battle_AGuestsPieceOnTheHostsFloor_IsRebuiltAsItWasAfterARestart()
    {
        using DefenceWorldFixture f = await DefenceWorldFixture.CreateAsync().ConfigureAwait(true);
        Guid host = await f.EnterWithPostAsync().ConfigureAwait(true);
        Guid guest = Guid.NewGuid();
        (ulong OwnerId, ulong GuestId)[] grants =
        [
            (StructureOwners.OwnerIdOf(host), StructureOwners.OwnerIdOf(guest)),
            (StructureOwners.OwnerIdOf(guest), StructureOwners.OwnerIdOf(host)),
        ];
        f.World.LoadBuildPermissions(grants);
        (int x, int y) = (f.Post.X, f.Post.Y + 3);
        f.Place(host, x, y, StructureKind.WoodFloor);
        f.Place(guest, x, y, StructureKind.WoodWall);
        f.Blow();
        f.Break(x, y);
        f.Record(x, y).OwnerId.Should().Be(StructureOwners.OwnerIdOf(host), "the broken wall left the host's floor");

        await f.RestartAsync(grants).ConfigureAwait(true);
        f.Step(DefenceWorldFixture.TickRate * 3);

        f.Structure(x, y).Type.Should().Be(StructureKind.WoodWall);
        f.Record(x, y).OwnerId.Should().Be(StructureOwners.OwnerIdOf(guest));
        f.Record(x, y).FloorBeneath.Should().Be(StructureKind.WoodFloor);
        f.Record(x, y).FloorOwnerId.Should().Be(StructureOwners.OwnerIdOf(host));
    }
}
