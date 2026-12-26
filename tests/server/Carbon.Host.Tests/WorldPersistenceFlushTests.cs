// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Data;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>Characterization of <see cref="AuthoritativeWorld.FlushDirtyPersistenceAsync"/>: a failed save keeps its rows dirty.</summary>
public sealed class WorldPersistenceFlushTests
{
    private const float TileSize = 32f;
    private const ulong OwnerConn = 9401UL;
    private const ulong GuestConn = 9402UL;

    [Fact]
    public async Task FlushDirtyPersistenceAsync_WhenEveryStoreFails_RequeuesChunkCharacterAndPermissionRows()
    {
        FailOnceStores stores = new();
        AuthoritativeWorld world = CreateWorld(stores);
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        EnterPlayer(world, OwnerConn, Guid.NewGuid(), "OwnerHero", spawn);
        EnterPlayer(world, GuestConn, Guid.NewGuid(), "GuestHero", spawn);
        int ox = (int)MathF.Floor(spawn.X / TileSize);
        int oy = (int)MathF.Floor(spawn.Y / TileSize);
        world.TryToggleNoRoof(OwnerConn, ox, oy, noRoof: true).Status.Should().Be(OpStatus.Ok);
        world.TryUpdateBuildPermission(OwnerConn, "GuestHero", allow: true).Should().Be(OpStatus.Ok);
        world.StepFixedTick();

        Func<Task> first = () => world.FlushDirtyPersistenceAsync();
        (await first.Should().ThrowAsync<AggregateException>().ConfigureAwait(true))
            .Which.InnerExceptions.Should().HaveCount(2, "chunks and characters are one commit, and the permission store failed beside it");
        stores.SavedChunks.Should().BeEmpty();
        stores.SavedCharacters.Should().BeEmpty();
        stores.Grants.Should().BeEmpty();

        // The character store is reached only once the chunks of the same commit went through, and fails then.
        await first.Should().ThrowAsync<InvalidOperationException>().WithMessage("character store down").ConfigureAwait(true);
        stores.SavedCharacters.Should().BeEmpty();

        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        stores.SavedChunks.Should().Contain((Chunk2D.ToChunkCoord(ox), Chunk2D.ToChunkCoord(oy)), "the failed chunk row stays dirty for the next flush");
        stores.SavedCharacters.Should().Contain(["OwnerHero", "GuestHero"], "failed character rows are requeued");
        stores.Grants.Should().ContainSingle("the failed permission write is requeued exactly once");
    }

    [Fact]
    public async Task FlushDirtyPersistenceAsync_AfterSuccessfulSave_DoesNotResaveRows()
    {
        FailOnceStores stores = new() { ShouldFail = false };
        AuthoritativeWorld world = CreateWorld(stores);
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        EnterPlayer(world, OwnerConn, Guid.NewGuid(), "OwnerHero", spawn);
        EnterPlayer(world, GuestConn, Guid.NewGuid(), "GuestHero", spawn);
        world.TryUpdateBuildPermission(OwnerConn, "GuestHero", allow: false).Should().Be(OpStatus.Ok);

        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        int chunks = stores.SavedChunks.Count;
        int characters = stores.SavedCharacters.Count;
        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        stores.Revokes.Should().ContainSingle("a saved permission write is not queued again");
        stores.SavedChunks.Should().HaveCount(chunks, "saved chunks are no longer dirty");
        stores.SavedCharacters.Should().HaveCount(characters, "saved characters are no longer dirty");
    }

    private static AuthoritativeWorld CreateWorld(FailOnceStores stores) =>
        TestWorld.Create(new RecordingOutboundSink(), d => d with
        {
            TileSize = TileSize,
            ChunkDeltaStore = stores.Chunks,
            CharacterStore = stores.Characters,
            WorldRows = new InMemoryWorldRowsStore(characters: stores.Characters, chunks: stores.Chunks),
            Entropy = TestGameplayEntropy.Create(1337UL),
            BuildPermissions = stores.Permissions,
        });

    private static void EnterPlayer(AuthoritativeWorld world, ulong conn, Guid charId, string name, Vector2 pos)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        CharacterRecord record = new(
            charId,
            Guid.NewGuid(),
            name,
            1,
            default,
            pos.X,
            pos.Y,
            100f,
            100f,
            SelectedHotbarSlot: 0,
            InventoryBinaryCodec.Serialize(bag),
            DateTimeOffset.UnixEpoch);
        world.TryEnterWorld(conn, record).Status.Should().Be(OpStatus.Ok);
    }

    private sealed class FailOnceStores
    {
        private bool _chunkFailed;
        private bool _characterFailed;
        private bool _permissionFailed;

        public FailOnceStores()
        {
            this.Chunks = Substitute.For<IChunkDeltaStore>();
            _ = this.Chunks.SaveBatchAsync(Arg.Any<IReadOnlyList<ChunkDeltaRecord>>(), Arg.Any<CancellationToken>()).Returns(call =>
            {
                if (this.ShouldFail && !_chunkFailed)
                {
                    _chunkFailed = true;
                    throw new InvalidOperationException("chunk store down");
                }

                this.SavedChunks.AddRange(call.Arg<IReadOnlyList<ChunkDeltaRecord>>().Select(d => (d.ChunkX, d.ChunkY)));
                return Task.CompletedTask;
            });
            this.Characters = Substitute.For<ICharacterStore>();
            _ = this.Characters.SaveBatchAsync(Arg.Any<IReadOnlyList<CharacterRecord>>(), Arg.Any<CancellationToken>()).Returns(call =>
            {
                if (this.ShouldFail && !_characterFailed)
                {
                    _characterFailed = true;
                    throw new InvalidOperationException("character store down");
                }

                this.SavedCharacters.AddRange(call.Arg<IReadOnlyList<CharacterRecord>>().Select(c => c.Name));
                return Task.CompletedTask;
            });
            this.Permissions = Substitute.For<IBuildPermissionStore>();
            _ = this.Permissions.GrantAsync(Arg.Any<ulong>(), Arg.Any<ulong>(), Arg.Any<CancellationToken>()).Returns(call =>
            {
                if (this.ShouldFail && !_permissionFailed)
                {
                    _permissionFailed = true;
                    throw new InvalidOperationException("permission store down");
                }

                this.Grants.Add((call.ArgAt<ulong>(0), call.ArgAt<ulong>(1)));
                return Task.CompletedTask;
            });
            _ = this.Permissions.RevokeAsync(Arg.Any<ulong>(), Arg.Any<ulong>(), Arg.Any<CancellationToken>()).Returns(call =>
            {
                this.Revokes.Add((call.ArgAt<ulong>(0), call.ArgAt<ulong>(1)));
                return Task.CompletedTask;
            });
        }

        public bool ShouldFail { get; init; } = true;

        public IChunkDeltaStore Chunks { get; }

        public ICharacterStore Characters { get; }

        public IBuildPermissionStore Permissions { get; }

        public List<(int X, int Y)> SavedChunks { get; } = [];

        public List<string> SavedCharacters { get; } = [];

        public List<(ulong Owner, ulong Guest)> Grants { get; } = [];

        public List<(ulong Owner, ulong Guest)> Revokes { get; } = [];
    }
}
