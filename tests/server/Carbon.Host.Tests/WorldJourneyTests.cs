// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A journey between worlds leaves the player in exactly one world, with its character write closed.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class WorldJourneyTests
{
    private const ulong Conn = 61UL;
    private const ulong Other = 62UL;

    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task Journey_WhenTheTargetRefuses_LeavesThePlayerWhereTheyWere()
    {
        WorldDirectory directory = Create();
        Guid account = Guid.NewGuid();
        CharacterRecord traveller = Record(account, "Traveller", "skyhaven");
        directory.TryEnterWorld(Conn, traveller).Status.Should().Be(OpStatus.Ok);
        directory.TryEnterWorld(Other, Record(account, "Fighter", "overworld")).Status.Should().Be(OpStatus.Ok);
        LingerIn(directory, Other);
        long writes = directory.GetCharacterSaveStamp(traveller.Id);

        WorldTransferOutcome outcome = await directory.SubmitAdminWorldTransferAsync(Conn, "overworld");

        outcome.Status.Should().Be(OpStatus.Conflict);
        WorldOf(directory, Conn).Should().Be("skyhaven");
        directory.IsAccountOnline(account).Should().BeTrue();
        directory.GetCharacterSaveStamp(traveller.Id).Should().Be(writes + 1, "the write of the journey is closed");
    }

    [Fact]
    public async Task Journey_WhenTheTargetThrowsWhileThePlayerEnters_LeavesThePlayerWhereTheyWere()
    {
        FaultyTime time = new();
        WorldDirectory directory = Create(overworldTime: time);
        CharacterRecord traveller = Record(Guid.NewGuid(), "Traveller", "skyhaven");
        directory.TryEnterWorld(Conn, traveller).Status.Should().Be(OpStatus.Ok);
        long writes = directory.GetCharacterSaveStamp(traveller.Id);
        time.Fails = true;

        WorldTransferOutcome outcome = await directory.SubmitAdminWorldTransferAsync(Conn, "overworld");

        outcome.Status.Should().Be(OpStatus.Conflict);
        WorldOf(directory, Conn).Should().Be("skyhaven");
        directory.GetCharacterSaveStamp(traveller.Id).Should().Be(writes + 1, "the write of the journey is closed");
    }

    [Fact]
    public async Task Journeys_TwoOfOnePlayerAtTheSameTime_LeaveThemInTheLastTargetOnly()
    {
        TaskCompletionSource save = new(TaskCreationOptions.RunContinuationsAsynchronously);
        WorldDirectory directory = Create(save.Task);
        CharacterRecord traveller = Record(Guid.NewGuid(), "Traveller", "skyhaven");
        directory.TryEnterWorld(Conn, traveller).Status.Should().Be(OpStatus.Ok);
        long writes = directory.GetCharacterSaveStamp(traveller.Id);

        Task<WorldTransferOutcome> first = directory.SubmitAdminWorldTransferAsync(Conn, "overworld").AsTask();
        Task<WorldTransferOutcome> second = directory.SubmitAdminWorldTransferAsync(Conn, "caverns").AsTask();
        first.IsCompleted.Should().BeFalse("its save is still running");
        save.SetResult();

        (await first.WaitAsync(s_timeout)).Status.Should().Be(OpStatus.Ok);
        (await second.WaitAsync(s_timeout)).Status.Should().Be(OpStatus.Ok);
        WorldOf(directory, Conn).Should().Be("caverns");
        PlayersHeld(directory).Should().Be(1);
        directory.GetCharacterSaveStamp(traveller.Id).Should().Be(writes + 2);
    }

    [Fact]
    public async Task Journey_WhenTheAccountIsExpelledDuringIt_LeavesNoPlayerBehind()
    {
        TaskCompletionSource save = new(TaskCreationOptions.RunContinuationsAsynchronously);
        WorldDirectory directory = Create(save.Task);
        Guid account = Guid.NewGuid();
        directory.TryEnterWorld(Conn, Record(account, "Traveller", "skyhaven")).Status.Should().Be(OpStatus.Ok);

        Task<WorldTransferOutcome> journey = directory.SubmitAdminWorldTransferAsync(Conn, "overworld").AsTask();
        // What a kick does: the account is expelled, then its connection is dropped.
        directory.ExpelAccount(account);
        directory.LeaveWorld(Conn).Should().BeTrue();
        save.SetResult();

        (await journey.WaitAsync(s_timeout)).Status.Should().Be(OpStatus.Ok);
        directory.IsAccountOnline(account).Should().BeFalse();
        PlayersHeld(directory).Should().Be(0);
    }

    private static string WorldOf(WorldDirectory directory, ulong connectionId)
    {
        directory.TryGetPlayerContext(connectionId, out string worldId, out _).Should().BeTrue();
        return worldId;
    }

    private static int PlayersHeld(WorldDirectory directory)
    {
        int count = 0;
        foreach (AuthoritativeWorld world in directory.Worlds)
        {
            foreach (KeyValuePair<ulong, PlayerState> _ in world.Players)
            {
                count++;
            }
        }

        return count;
    }

    // The player is in a fight, so dropping the connection leaves them standing in the world (ADR-124 D6).
    private static void LingerIn(WorldDirectory directory, ulong connectionId)
    {
        AuthoritativeWorld world = directory.ResolveForConnection(connectionId);
        world.StepFixedTick();
        world.Players.TryGetByConnection(connectionId, out PlayerState? state).Should().BeTrue();
        state!.LastCombatDamageTick = world.CurrentTick;
        directory.LeaveWorld(connectionId).Should().BeTrue();
        PlayersHeld(directory).Should().Be(2, "the fighter lingers");
    }

    private static CharacterRecord Record(Guid account, string name, string worldId) => new(
        Guid.NewGuid(), account, name, 1, default, 0f, 0f, 100f, 100f, 0,
        InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
        WorldId: worldId);

    private static WorldDirectory Create(Task? save = null, TimeProvider? overworldTime = null)
    {
        IChunkDeltaStore chunks = Substitute.For<IChunkDeltaStore>();
        ICharacterStore characters = Substitute.For<ICharacterStore>();
        if (save is not null)
        {
            characters.SaveBatchAsync(Arg.Any<IReadOnlyList<CharacterRecord>>(), Arg.Any<CancellationToken>()).Returns(save);
        }

        return new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
        {
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.WorldSeed,
            TileSize = template.TileSize,
            Frequency = template.Frequency,
            TickRate = 30,
            ChunkDeltaStore = chunks,
            CharacterStore = characters,
            OutboundSink = new NullOutboundSink(),
            Time = template.WorldId == "overworld" && overworldTime is not null ? overworldTime : TimeProvider.System,
            RiftStore = new InMemoryRiftStore(),
            Logger = NullLogger.Instance,
        });
    }

    private sealed class FaultyTime : TimeProvider
    {
        public bool Fails { get; set; }

        public override DateTimeOffset GetUtcNow() =>
            this.Fails ? throw new InvalidOperationException("the world cannot take anyone") : base.GetUtcNow();
    }
}
