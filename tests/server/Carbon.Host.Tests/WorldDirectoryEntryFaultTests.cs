// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Xunit;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>What a server run starts with, and where a journey asked for by packet may start.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class WorldDirectoryEntryFaultTests
{
    private const ulong Conn = 91UL;

    [Fact]
    public async Task InitializeAllFromStore_ForgetsAnEarlierRunsBounties_ButNotABoardWithAContract()
    {
        InMemoryBountyStore bounties = new();
        Guid character = Guid.NewGuid();
        BountyProgressRecord held = new(character, 40, 1, BountySlotState.Accepted, 1);
        await bounties.UpsertAsync(new BountyProgressRecord(character, 1, 0, BountySlotState.Available, 3)).ConfigureAwait(true);
        await bounties.UpsertAsync(held).ConfigureAwait(true);
        WorldDirectory directory = Create(bounties);

        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);

        (await bounties.LoadBoardAsync(character, 1).ConfigureAwait(true)).Should().Equal(held);
        await bounties.UpsertAsync(held with { State = BountySlotState.Available }).ConfigureAwait(true);
        (await bounties.LoadBoardAsync(character, 1).ConfigureAwait(true)).Should().BeEmpty();
    }

    [Fact]
    public async Task PortalInteract_WaystoneHome_MovesOnlyFromAWaystoneThePlayerStandsAt()
    {
        WorldDirectory directory = Create(new InMemoryBountyStore());
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
        CharacterRecord hero = new(
            Guid.NewGuid(), Guid.NewGuid(), "Traveller", 1, new CharacterLook(1, 0, []), 16f, 16f, 100f, 100f, 0, [],
            DateTimeOffset.UtcNow, WorldId: "skyhaven");
        directory.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);

        WorldTransferOutcome away = await directory.SubmitPortalInteractAsync(Conn, WorldPortalTargets.WaystoneHome, 0, 0).ConfigureAwait(true);
        away.Status.Should().Be(OpStatus.OutOfRange);

        directory.ResolveForConnection(Conn).Chunks.Buildings.ForcePlaceStructure(1, 0, StructureKind.Waystone);
        WorldTransferOutcome farTile = await directory.SubmitPortalInteractAsync(Conn, WorldPortalTargets.WaystoneHome, 200, 200).ConfigureAwait(true);
        farTile.Status.Should().Be(OpStatus.OutOfRange);
        WorldTransferOutcome atIt = await directory.SubmitPortalInteractAsync(Conn, WorldPortalTargets.WaystoneHome, 1, 0).ConfigureAwait(true);
        atIt.Status.Should().Be(OpStatus.Ok);
    }

    private static WorldDirectory Create(IBountyStore bounties) =>
        new(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new NullOutboundSink()) with
        {
            BountyStore = bounties,
        });
}
