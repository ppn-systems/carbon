// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Progression.Achievements;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What the directory does over all worlds holds when one of them fails.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class WorldDirectoryFaultTests
{
    private const ulong Conn = 71UL;
    private const ulong Friend = 72UL;

    [Fact]
    public async Task Flush_WhenAWorldFailsToSave_SavesTheAchievementsAndReportsTheFailure()
    {
        ICharacterStore characters = Substitute.For<ICharacterStore>();
        characters.SaveBatchAsync(Arg.Any<IReadOnlyList<CharacterRecord>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("characters down")));
        WorldDirectory directory = Create(characters);
        AchievementProbe achievements = new();
        directory.Achievements = achievements.Ledger;
        CharacterRecord hero = Record("Hero", "skyhaven");
        directory.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
        achievements.Ledger.Add(hero.Id, AchievementCounter.Crafted);
        directory.LeaveWorld(Conn).Should().BeTrue();

        Func<Task> flush = () => directory.FlushDirtyPersistenceAsync();

        await flush.Should().ThrowAsync<Exception>();
        (await achievements.Store.LoadAsync(hero.Id)).Should().NotBeNull();
    }

    [Fact]
    public async Task BuildPermission_ForAFriendInAnotherWorld_ChangesOnlyOnATick()
    {
        WorldDirectory directory = Create(Substitute.For<ICharacterStore>());
        directory.TryEnterWorld(Conn, Record("Owner", "skyhaven")).Status.Should().Be(OpStatus.Ok);
        directory.TryEnterWorld(Friend, Record("Friend", "overworld")).Status.Should().Be(OpStatus.Ok);

        Task<WorldMutationOutcome> update = directory.SubmitBuildPermissionUpdateAsync(Conn, "Friend", true).AsTask();
        directory.ResolveForConnection(Conn).StepFixedTick();
        Task early = await Task.WhenAny(update, Task.Delay(TimeSpan.FromMilliseconds(200)));

        early.Should().NotBeSameAs(update, "the right changes on the tick of the directory, not on the thread that asked");
        directory.StepFixedTick();
        (await update.WaitAsync(TimeSpan.FromSeconds(30))).Status.Should().Be(OpStatus.Ok);
    }

    private static CharacterRecord Record(string name, string worldId) => new(
        Guid.NewGuid(), Guid.NewGuid(), name, 1, default, 0f, 0f, 100f, 100f, 0,
        InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
        WorldId: worldId);

    private static WorldDirectory Create(ICharacterStore characters)
    {
        IChunkDeltaStore chunks = Substitute.For<IChunkDeltaStore>();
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
            Logger = NullLogger.Instance,
        });
    }
}
