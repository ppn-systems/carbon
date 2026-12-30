// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel;
using Carbon.Economy.Bounties;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What a server run starts with, and where a journey asked for by packet may start.</summary>
public sealed class WorldDirectoryEntryFaultTests
{
    private const ulong Conn = 91UL;

    [Fact]
    public async Task InitializeAllFromStore_ForgetsAnEarlierRunsBounties_ButNotABoardWithAContract()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        BountyStore bounties = db.Bounties;
        Guid hunter = Guid.NewGuid();
        Guid idler = Guid.NewGuid();
        BountyBoardState held = new(40, 1, 1, new(1, 101, 8, 1));
        await bounties.SaveBoardsAsync([new(hunter, held), new(idler, new BountyBoardState(1, 1, 3, null))]).ConfigureAwait(true);
        WorldDirectory directory = Create(bounties);

        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);

        (await bounties.LoadBoardAsync(hunter).ConfigureAwait(true)).Should().Be(held);
        (await bounties.LoadBoardAsync(idler).ConfigureAwait(true)).Should().BeNull();
    }

    [Fact]
    public async Task UsePortal_WaystoneHome_MovesOnlyFromAWaystoneThePlayerStandsAt()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        WorldDirectory directory = Create(db.Bounties);
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
        CharacterRecord hero = new(
            Guid.NewGuid(), Guid.NewGuid(), "Traveller", 1, new CharacterLook(1, 0, []), 16f, 16f, 100f, 100f, 0, [],
            ManualClock.DefaultStart, WorldId: "skyhaven");
        directory.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);

        WorldTransferOutcome away = await directory.SubmitPortalInteractAsync(Conn, WorldPortalTargets.WaystoneHome, 0, 0).ConfigureAwait(true);
        away.Status.Should().Be(OpStatus.OutOfRange);

        directory.ResolveForConnection(Conn).Chunks.Buildings.ForcePlaceStructure(1, 0, StructureKind.Waystone);
        WorldTransferOutcome farTile = await directory.SubmitPortalInteractAsync(Conn, WorldPortalTargets.WaystoneHome, 200, 200).ConfigureAwait(true);
        farTile.Status.Should().Be(OpStatus.OutOfRange);
        WorldTransferOutcome atIt = await directory.SubmitPortalInteractAsync(Conn, WorldPortalTargets.WaystoneHome, 1, 0).ConfigureAwait(true);
        atIt.Status.Should().Be(OpStatus.Ok);
    }

    private static WorldDirectory Create(BountyStore bounties) =>
        new(WorldTemplateCatalog.LoadEmbedded(), template => (TestWorld.Dependencies(template, new TestSinks()) with
        {
        }).WithBounties(bounties));
}
