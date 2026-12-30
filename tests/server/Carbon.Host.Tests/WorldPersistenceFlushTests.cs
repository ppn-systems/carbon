// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Data;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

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
        using FailOnceStores stores = new();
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
        using FailOnceStores stores = new() { ShouldFail = false };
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
            WorldRows = stores.WorldRows,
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

    private sealed class FailOnceStores : IDisposable
    {
        private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();
        private bool _chunkFailed;
        private bool _characterFailed;
        private bool _permissionFailed;

        public FailOnceStores()
        {
            _db.TableBlockHook = (table, _) =>
            {
                if (!this.ShouldFail)
                {
                    return;
                }

                if (table == "world_chunk_deltas" && !_chunkFailed)
                {
                    _chunkFailed = true;
                    throw new InvalidOperationException("chunk store down");
                }

                if (table == "characters" && !_characterFailed)
                {
                    _characterFailed = true;
                    throw new InvalidOperationException("character store down");
                }

                if (table == "build_permissions" && !_permissionFailed)
                {
                    _permissionFailed = true;
                    throw new InvalidOperationException("permission store down");
                }
            };
            _db.ChunkDeltas.AfterSaveBatchHook = batch =>
                this.SavedChunks.AddRange(batch.Select(d => (d.ChunkX, d.ChunkY)));
            _db.Characters.AfterSaveBatchHook = batch =>
                this.SavedCharacters.AddRange(batch.Select(c => c.Name));
            _db.WorldRows.AfterCommitHook = commit =>
            {
                this.SavedChunks.AddRange(commit.Chunks.Select(d => (d.ChunkX, d.ChunkY)));
                this.SavedCharacters.AddRange(commit.Characters.Select(c => c.Name));
            };
            _db.AfterWriteHook = (table, op) =>
            {
                if (table == "build_permissions")
                {
                    (ulong Owner, ulong Guest)[] current = [.. _db.BuildPermissions.LoadAllAsync().GetAwaiter().GetResult()];
                    if (op == "INSERT")
                    {
                        foreach ((ulong Owner, ulong Guest) pair in current)
                        {
                            if (!this.Grants.Contains(pair))
                            {
                                this.Grants.Add(pair);
                            }
                        }
                    }
                    else if (op == "DELETE")
                    {
                        this.Revokes.Add((0UL, 0UL));
                    }
                }
            };
        }

        public bool ShouldFail { get; init; } = true;

        public ChunkDeltaStore Chunks => _db.ChunkDeltas;

        public CharacterStore Characters => _db.Characters;

        public BuildPermissionStore Permissions => _db.BuildPermissions;

        public WorldRowsStore WorldRows => _db.WorldRows;

        public List<(int X, int Y)> SavedChunks { get; } = [];

        public List<string> SavedCharacters { get; } = [];

        public List<(ulong Owner, ulong Guest)> Grants { get; } = [];

        public List<(ulong Owner, ulong Guest)> Revokes { get; } = [];

        public void Dispose() => _db.Dispose();
    }
}
