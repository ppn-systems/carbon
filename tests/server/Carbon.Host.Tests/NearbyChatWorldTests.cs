// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The world answers Nearby chat lookups on its tick (ADR-058).</summary>
public sealed class NearbyChatWorldTests
{
    [Fact]
    public async Task CollectNearbyPlayersAsync_ReturnsOnlyPlayersWithinTheRadius_OnTheNextTick()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-nearby-chat-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            AuthoritativeWorld world = TestWorld.Create(new TestSinks(), d => d with
            {
                ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(factory)),
                CharacterStore = new SqlCharacterStore(new SqliteDatabase(factory)),
                WorldRows = new InMemoryWorldRowsStore(characters: new SqlCharacterStore(new SqliteDatabase(factory)), chunks: new SqlChunkDeltaStore(new SqliteDatabase(factory))),
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
            await world.InitializeFromStoreAsync().ConfigureAwait(true);

            Vector2 spawn = world.DefaultSpawnWorldPosition;
            Enter(world, 1UL, "Speaker", spawn);
            Enter(world, 2UL, "Listener", spawn + new Vector2(8f * 32f, 0f));
            Enter(world, 3UL, "FarAway", spawn + new Vector2(40f * 32f, 0f));
            world.StepFixedTick();

            List<ulong> near = [];
            ValueTask<bool> pending = world.Features.Chat.CollectNearbyPlayersAsync(1UL, 640f, near);
            pending.IsCompleted.Should().BeFalse("the lookup runs on the world tick, never on the network thread");
            world.StepFixedTick();

            (await pending.ConfigureAwait(true)).Should().BeTrue();
            near.Should().BeEquivalentTo([1UL, 2UL]);

            List<ulong> wide = [];
            ValueTask<bool> widePending = world.Features.Chat.CollectNearbyPlayersAsync(1UL, 2000f, wide);
            world.StepFixedTick();
            (await widePending.ConfigureAwait(true)).Should().BeTrue();
            wide.Should().BeEquivalentTo([1UL, 2UL, 3UL]);

            List<ulong> none = [];
            ValueTask<bool> unknown = world.Features.Chat.CollectNearbyPlayersAsync(99UL, 640f, none);
            world.StepFixedTick();
            (await unknown.ConfigureAwait(true)).Should().BeFalse();
            none.Should().BeEmpty();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task CollectNearbyPlayersAsync_WorldShuttingDown_CompletesWithFalse()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-nearby-chat-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            AuthoritativeWorld world = TestWorld.Create(new TestSinks(), d => d with
            {
                ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(factory)),
                CharacterStore = new SqlCharacterStore(new SqliteDatabase(factory)),
                WorldRows = new InMemoryWorldRowsStore(characters: new SqlCharacterStore(new SqliteDatabase(factory)), chunks: new SqlChunkDeltaStore(new SqliteDatabase(factory))),
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            Enter(world, 1UL, "Speaker", world.DefaultSpawnWorldPosition);

            List<ulong> near = [];
            ValueTask<bool> pending = world.Features.Chat.CollectNearbyPlayersAsync(1UL, 640f, near);
            world.FailPendingCommands();

            (await pending.ConfigureAwait(true)).Should().BeFalse();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    [Fact]
    public async Task TryChargeDiamondsAsync_ChargesOnTheTick_AllOrNothing()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-chat-fee-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            RecordingOutboundSink sink = new();
            AuthoritativeWorld world = TestWorld.Create(sink, d => d with
            {
                ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(factory)),
                CharacterStore = new SqlCharacterStore(new SqliteDatabase(factory)),
                WorldRows = new InMemoryWorldRowsStore(characters: new SqlCharacterStore(new SqliteDatabase(factory)), chunks: new SqlChunkDeltaStore(new SqliteDatabase(factory))),
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            Vector2 spawn = world.DefaultSpawnWorldPosition;
            CharacterRecord rich = new(Guid.NewGuid(), Guid.NewGuid(), "Shouter", 1, default, spawn.X, spawn.Y, 100f, 100f, 0, [], ManualClock.DefaultStart, Diamonds: 3);
            world.TryEnterWorld(1UL, rich).Status.Should().Be(OpStatus.Ok);
            world.StepFixedTick();
            sink.WalletSyncs.Clear();

            ValueTask<bool> first = world.Features.Chat.TryChargeDiamondsAsync(1UL, 2);
            first.IsCompleted.Should().BeFalse("the debit runs on the world tick");
            world.StepFixedTick();
            (await first.ConfigureAwait(true)).Should().BeTrue();

            ValueTask<bool> second = world.Features.Chat.TryChargeDiamondsAsync(1UL, 2);
            world.StepFixedTick();
            (await second.ConfigureAwait(true)).Should().BeFalse("1 diamond left cannot pay 2");

            sink.WalletSyncs.Should().ContainSingle().Which.Diamonds.Should().Be(1);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }

    private static void Enter(AuthoritativeWorld world, ulong connectionId, string name, Vector2 position)
    {
        CharacterRecord hero = new(Guid.NewGuid(), Guid.NewGuid(), name, 1, default, position.X, position.Y, 100f, 100f, 0, [], ManualClock.DefaultStart);
        world.TryEnterWorld(connectionId, hero).Status.Should().Be(OpStatus.Ok);
    }
}
