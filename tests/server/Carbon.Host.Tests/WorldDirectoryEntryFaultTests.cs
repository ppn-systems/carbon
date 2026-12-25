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
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What a server run starts with, and where a journey asked for by packet may start.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class WorldDirectoryEntryFaultTests
{
    private const ulong Conn = 91UL;

    [Fact]
    public async Task InitializeAllFromStore_ForgetsTheBountiesOfAnEarlierRun()
    {
        InMemoryBountyStore bounties = new();
        Guid character = Guid.NewGuid();
        await bounties.UpsertAsync(new BountyProgressRecord(character, 1, 0, BountySlotState.Accepted, 3)).ConfigureAwait(true);
        await bounties.UpsertAsync(new BountyProgressRecord(character, 40, 1, BountySlotState.Accepted, 1)).ConfigureAwait(true);
        WorldDirectory directory = Create(bounties);

        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);

        (await bounties.LoadByCharacterDayAsync(character, 1).ConfigureAwait(true)).Should().BeEmpty();
        (await bounties.LoadByCharacterDayAsync(character, 40).ConfigureAwait(true)).Should().BeEmpty();
    }

    [Fact]
    public async Task PortalInteract_WaystoneHome_MovesOnlyFromAWaystoneThePlayerStandsAt()
    {
        WorldDirectory directory = Create(new InMemoryBountyStore());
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

    private static WorldDirectory Create(IBountyStore bounties) =>
        new(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
        {
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.WorldSeed,
            TileSize = template.TileSize,
            Frequency = template.Frequency,
            TickRate = 30,
            ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
            CharacterStore = Substitute.For<ICharacterStore>(),
            BountyStore = bounties,
            OutboundSink = new NullOutboundSink(),
            Logger = NullLogger.Instance,
            Time = new ManualClock(),
        });
}
