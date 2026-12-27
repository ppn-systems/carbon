// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Growth;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

public sealed class WorldLockSplittingTests(ITestOutputHelper output)
{
    [Fact]
    public async Task StepFixedTick_DrainedCommands_DispatchOutboundAfterWorldLockIsReleased()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-lock-split-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            SqlCharacterStore characters = new(new SqliteDatabase(factory));
            SqlChunkDeltaStore chunkDeltas = new(new SqliteDatabase(factory));

            LockProbingOutboundSink sink = new();
            AuthoritativeWorld world = TestWorld.Create(sink, d => d with
            {
                ChunkDeltaStore = chunkDeltas,
                CharacterStore = characters,
                WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: chunkDeltas),
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            sink.AttachWorld(world);

            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            StarterGameCatalog.GrantStarterLoadout(bag, startingClass: 0);
            CharacterRecord hero = new(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "LockProbe",
                3,
                default,
                world.DefaultSpawnWorldPosition.X,
                world.DefaultSpawnWorldPosition.Y,
                100f,
                100f,
                0,
                InventoryBinaryCodec.Serialize(bag),
                ManualClock.DefaultStart,
                Potential: 100UL);
            world.TryEnterWorld(701UL, hero).Status.Should().Be(OpStatus.Ok);

            Task<WorldMutationOutcome> hotbar = world.SubmitSelectHotbarSlotAsync(701UL, 2).AsTask();
            Task<WorldMutationOutcome> move = world.SubmitMoveInventorySlotAsync(701UL, 0, 20, (ushort)StarterGameCatalog.WoodAxe).AsTask();
            Task<WorldMutationOutcome> point = world.SubmitAllocateCharacterPointAsync(701UL, PointAllocationKind.Attribute, (ushort)PrimaryAttributeId.MaxHealth, 1).AsTask();

            world.StepFixedTick();

            (await hotbar.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
            (await move.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
            (await point.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

            sink.OutboundCallsObserved.Should().BeGreaterThan(0);
            sink.LockContentionDetected.Should().BeFalse("outbound sinks must never be invoked while AuthoritativeWorld._gate is held");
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
    public async Task DirectTrySlotAndHotbarCalls_SteadyState_AllocateNothing()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-direct-alloc-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            SqlCharacterStore characters = new(new SqliteDatabase(factory));
            SqlChunkDeltaStore chunkDeltas = new(new SqliteDatabase(factory));

            AuthoritativeWorld world = TestWorld.Create(new TestSinks(), d => d with
            {
                ChunkDeltaStore = chunkDeltas,
                CharacterStore = characters,
                WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: chunkDeltas),
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
            await world.InitializeFromStoreAsync().ConfigureAwait(true);

            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            StarterGameCatalog.GrantStarterLoadout(bag, startingClass: 0);
            CharacterRecord hero = new(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "ZeroAllocDirect",
                1,
                default,
                world.DefaultSpawnWorldPosition.X,
                world.DefaultSpawnWorldPosition.Y,
                100f,
                100f,
                0,
                InventoryBinaryCodec.Serialize(bag),
                ManualClock.DefaultStart);
            world.TryEnterWorld(702UL, hero).Status.Should().Be(OpStatus.Ok);

            AllocationResult window = AllocationProbe.Measure(500, warmupIterations: 1_000, i =>
            {
                _ = world.TrySelectHotbarSlot(702UL, 0);
                _ = world.TryMoveInventorySlot(702UL, PlayerInventoryLayout.ChestSlot, 20);
                _ = world.TryMoveInventorySlot(702UL, 20, PlayerInventoryLayout.ChestSlot);
                world.StepFixedTick();
            });

            output.WriteLine($"Direct TrySelectHotbarSlot + TryMoveInventorySlot(ChestSlot): {window}");
            window.Bytes.Should().Be(0, $"direct Try* handlers must snapshot via stack/pooled buffers with zero steady-state allocations ({window})");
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

    private sealed class LockProbingOutboundSink : TestSinks
    {
        private AuthoritativeWorld? _world;

        public int OutboundCallsObserved { get; private set; }

        public bool LockContentionDetected { get; private set; }

        public void AttachWorld(AuthoritativeWorld world) => _world = world;

        protected override void OnSend()
        {
            this.OutboundCallsObserved++;
            if (_world is null || this.LockContentionDetected)
            {
                return;
            }

            if (_world.IsLockHeldByCurrentThread)
            {
                this.LockContentionDetected = true;
            }
        }
    }
}
