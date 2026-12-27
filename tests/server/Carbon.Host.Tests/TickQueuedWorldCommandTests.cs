// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Growth;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using Carbon.Items.Serialization;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;
using Carbon.Progression.Serialization;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>ADR-017: map mutations submitted by handlers run inside the next fixed tick.</summary>
public sealed class TickQueuedWorldCommandTests
{
    private const ulong Seed = 1337UL;
    private const ulong ConnectionId = 901UL;

    [Fact]
    public async Task SubmitHarvestPropAsync_BeforeTick_CompletesOnlyAfterStepFixedTick()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);

        Task<WorldMutationOutcome> pending = f.World.SubmitHarvestPropAsync(ConnectionId, f.PropTileX, f.PropTileY).AsTask();

        pending.IsCompleted.Should().BeFalse("the command waits for the tick instead of mutating on the caller's thread");

        f.World.StepFixedTick();
        WorldMutationOutcome outcome = await Eventually.CompletesAsync(pending, "the queued world command is answered").ConfigureAwait(true);

        outcome.Status.Should().NotBe(OpStatus.RateLimited);
        outcome.Status.Should().NotBe(OpStatus.OutOfRange, "the hero stands next to the prop");
        f.World.TryHarvestProp(ConnectionId, f.PropTileX, f.PropTileY).Status
            .Should().Be(OpStatus.RateLimited, "the queued strike ran in the tick and started the shared attack cooldown");
    }

    [Fact]
    public async Task SubmitHarvestPropAsync_AfterTheWorldClosed_IsRefusedAtOnce()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);
        f.World.FailPendingCommands();

        Task<WorldMutationOutcome> late = f.World.SubmitHarvestPropAsync(ConnectionId, f.PropTileX, f.PropTileY).AsTask();

        WorldMutationOutcome outcome = await Eventually.CompletesAsync(late, "a closed world answers what reaches it").ConfigureAwait(true);
        outcome.Status.Should().Be(OpStatus.Conflict);
    }

    [Fact]
    public async Task SubmitToggleDoorAsync_MoreThanPerConnectionLimit_RejectsExtraWithRateLimited()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);

        Task<WorldMutationOutcome>[] accepted = new Task<WorldMutationOutcome>[16];
        for (int i = 0; i < accepted.Length; i++)
        {
            accepted[i] = f.World.SubmitToggleDoorAsync(ConnectionId, f.PropTileX, f.PropTileY).AsTask();
        }

        Task<WorldMutationOutcome> overflow = f.World.SubmitToggleDoorAsync(ConnectionId, f.PropTileX, f.PropTileY).AsTask();

        overflow.IsCompleted.Should().BeTrue("the 17th command is rejected without queueing");
        (await overflow.ConfigureAwait(true)).Status.Should().Be(OpStatus.RateLimited);
        accepted.Should().OnlyContain(t => !t.IsCompleted);

        f.World.StepFixedTick();
        foreach (Task<WorldMutationOutcome> task in accepted)
        {
            (await Eventually.CompletesAsync(task, "the queued world command is answered").ConfigureAwait(true)).Status.Should().NotBe(OpStatus.RateLimited);
        }

        Task<WorldMutationOutcome> afterDrain = f.World.SubmitToggleDoorAsync(ConnectionId, f.PropTileX, f.PropTileY).AsTask();
        afterDrain.IsCompleted.Should().BeFalse("the drained commands released their per-connection slots");
        f.World.StepFixedTick();
        _ = await Eventually.CompletesAsync(afterDrain, "the queued world command is answered").ConfigureAwait(true);
    }

    [Fact]
    public async Task SubmitSelectHotbarSlotAsync_BeforeTick_AppliesOnlyAfterStepFixedTick()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);

        Task<WorldMutationOutcome> pending = f.World.SubmitSelectHotbarSlotAsync(ConnectionId, 4).AsTask();

        pending.IsCompleted.Should().BeFalse();
        f.World.TryGetPendingCharacterSnapshot(f.HeroId, out CharacterRecord? before).Should().BeTrue();
        before!.SelectedHotbarSlot.Should().Be(0, "nothing changes until the tick processes the command");

        f.World.StepFixedTick();

        (await Eventually.CompletesAsync(pending, "the queued world command is answered").ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        f.World.TryGetPendingCharacterSnapshot(f.HeroId, out CharacterRecord? after).Should().BeTrue();
        after!.SelectedHotbarSlot.Should().Be(4);
    }

    [Fact]
    public async Task SubmitSplitInventorySlotAsync_BeforeTick_AppliesOnlyAfterStepFixedTickAndPersists()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);

        // Starter loadout: slot 7 holds 18 wood logs.
        Task<WorldMutationOutcome> pending = f.World
            .SubmitSplitInventorySlotAsync(ConnectionId, 7, 20, 6, (ushort)StarterGameCatalog.WoodLog)
            .AsTask();
        pending.IsCompleted.Should().BeFalse("splits run inside the tick (ADR-020, ADR-017)");

        f.World.StepFixedTick();

        (await Eventually.CompletesAsync(pending, "the queued world command is answered").ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        InventoryContainer saved = LoadSavedInventory(f);
        saved.GetSlot(7).Should().Be(new ItemSlot(StarterGameCatalog.WoodLog, 12));
        saved.GetSlot(20).Should().Be(new ItemSlot(StarterGameCatalog.WoodLog, 6));
    }

    [Fact]
    public async Task SubmitDestroyInventoryItemAsync_WithStaleExpectedItem_IsConflictAndKeepsTheItem()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);

        Task<WorldMutationOutcome> move = f.World.SubmitMoveInventorySlotAsync(ConnectionId, 3, 4, (ushort)StarterGameCatalog.BerryHerb).AsTask();
        Task<WorldMutationOutcome> destroy = f.World
            .SubmitDestroyInventoryItemAsync(ConnectionId, 3, -1, (ushort)StarterGameCatalog.BerryHerb)
            .AsTask();

        f.World.StepFixedTick();

        (await Eventually.CompletesAsync(move, "the queued world command is answered").ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        (await Eventually.CompletesAsync(destroy, "the queued world command is answered").ConfigureAwait(true)).Status
            .Should().Be(OpStatus.Conflict, "the move ran first in the same tick and swapped the hammer into slot 3");
        InventoryContainer saved = LoadSavedInventory(f);
        saved.GetSlot(3).ItemId.Should().Be(StarterGameCatalog.WoodHammer);
        saved.GetSlot(4).ItemId.Should().Be(StarterGameCatalog.BerryHerb);
    }

    [Fact]
    public async Task SubmitSortInventoryAsync_BeforeTick_CompletesAfterStepFixedTick()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);
        Task<WorldMutationOutcome> pending = f.World.SubmitSortInventoryAsync(ConnectionId).AsTask();

        pending.IsCompleted.Should().BeFalse();
        f.World.StepFixedTick();

        (await Eventually.CompletesAsync(pending, "the queued world command is answered").ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task SubmitAllocateCharacterPointAsync_BeforeTick_CompletesOnlyAfterStepFixedTick()
    {
        // 100 Potential covers step 0 (BaseCost = 100).
        using WorldFixture f = await WorldFixture.CreateAsync(potential: 100UL).ConfigureAwait(true);

        Task<WorldMutationOutcome> pending = f.World
            .SubmitAllocateCharacterPointAsync(ConnectionId, PointAllocationKind.Attribute, (ushort)PrimaryAttributeId.MaxHealth)
            .AsTask();

        pending.IsCompleted.Should().BeFalse("point allocation now runs inside the tick (ADR-017 part 3)");

        f.World.StepFixedTick();

        (await Eventually.CompletesAsync(pending, "the queued world command is answered").ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }

    [Fact]
    public async Task SubmitAllocateCharacterPointAsync_RetiredResetKind_IsRejectedAndKeepsPoints()
    {
        // The gold attribute reset (kind 2, ADR-021 D6) is retired by ADR-034: a respec scroll will replace it, so a
        // client must not be able to reset points over the wire any more.
        const PointAllocationKind retiredReset = (PointAllocationKind)2;
        using WorldFixture f = await WorldFixture.CreateAsync(potential: 2_000UL).ConfigureAwait(true);
        f.World.TryAllocateCharacterPoint(ConnectionId, PointAllocationKind.Attribute, (ushort)PrimaryAttributeId.Defense, 4).Should().Be(OpStatus.Ok);

        Task<WorldMutationOutcome> pending = f.World.SubmitAllocateCharacterPointAsync(ConnectionId, retiredReset, 0).AsTask();
        f.World.StepFixedTick();

        (await Eventually.CompletesAsync(pending, "the queued world command is answered").ConfigureAwait(true)).Status
            .Should().Be(OpStatus.Invalid, "the reset entry point is gone");
        f.World.TryGetPendingCharacterSnapshot(f.HeroId, out CharacterRecord? saved).Should().BeTrue();
        CharacterProgressionState prog = new();
        CharacterProgressionBinaryCodec.TryDeserializeInto(saved!.ProgressionBlob ?? [], prog).Should().BeTrue();
        prog.GetAttribute(PrimaryAttributeId.Defense).Should().Be(4, "the allocated points must stay spent");
    }

    [Fact]
    public async Task TryAllocateCharacterPoint_WithoutPotential_IsRejected()
    {
        using WorldFixture f = await WorldFixture.CreateAsync(potential: 0UL).ConfigureAwait(true);

        f.World.TryAllocateCharacterPoint(ConnectionId, PointAllocationKind.Attribute, (ushort)PrimaryAttributeId.Attack, 1)
            .Should().Be(OpStatus.Conflict, "the client cannot spend Potential the server never granted");
    }

    [Fact]
    public async Task TryAllocateCharacterPoint_WithSufficientPotential_AllocatesBatchAndPersists()
    {
        // 10 steps from 0 cost 10*100 + 35*45 + 2*285 = 3,145 Potential.
        using WorldFixture f = await WorldFixture.CreateAsync(potential: 3_145UL).ConfigureAwait(true);

        f.World.TryAllocateCharacterPoint(ConnectionId, PointAllocationKind.Attribute, (ushort)PrimaryAttributeId.MaxHealth, 10).Should().Be(OpStatus.Ok);

        f.World.TryGetPendingCharacterSnapshot(f.HeroId, out CharacterRecord? saved).Should().BeTrue("the allocation is persisted");
        saved!.Potential.Should().Be(0UL);
        CharacterProgressionState prog = new();
        CharacterProgressionBinaryCodec.TryDeserializeInto(saved.ProgressionBlob ?? [], prog).Should().BeTrue();
        prog.GetAttribute(PrimaryAttributeId.MaxHealth).Should().Be(10);
    }

    [Fact]
    public async Task FailPendingCommands_WithQueuedCommand_CompletesItWithConflict()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);
        Task<WorldMutationOutcome> pending = f.World.SubmitDemolishStructureAsync(ConnectionId, f.PropTileX, f.PropTileY).AsTask();

        f.World.FailPendingCommands();

        (await Eventually.CompletesAsync(pending, "the queued world command is answered").ConfigureAwait(true)).Status.Should().Be(OpStatus.Conflict);
    }

    [Fact]
    public async Task FailPendingCommands_WithQueuedTradeCommand_CompletesItWithConflict()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);
        Task<WorldMutationOutcome> pending = f.World.Trade.SubmitTraderOpenAsync(ConnectionId, 999UL).AsTask();

        f.World.FailPendingCommands();

        (await Eventually.CompletesAsync(pending, "the queued world command is answered").ConfigureAwait(true)).Status.Should().Be(OpStatus.Conflict);
    }

    private static InventoryContainer LoadSavedInventory(WorldFixture f)
    {
        f.World.TryGetPendingCharacterSnapshot(f.HeroId, out CharacterRecord? record).Should().BeTrue();
        InventoryContainer inventory = new(PlayerInventoryLayout.TotalCapacity);
        InventoryBinaryCodec.TryDeserializeInto(record!.InventoryBlob, inventory).Should().BeTrue();
        return inventory;
    }

    private sealed class WorldFixture : IDisposable
    {
        private readonly string _dbPath;
        private readonly SqliteConnectionFactory _factory;

        private WorldFixture(string dbPath, SqliteConnectionFactory factory, AuthoritativeWorld world, Guid heroId, int propTileX, int propTileY)
        {
            _dbPath = dbPath;
            _factory = factory;
            this.World = world;
            this.HeroId = heroId;
            this.PropTileX = propTileX;
            this.PropTileY = propTileY;
        }

        public AuthoritativeWorld World { get; }

        public Guid HeroId { get; }

        public int PropTileX { get; }

        public int PropTileY { get; }

        public static async Task<WorldFixture> CreateAsync(ulong power = 100UL, ulong potential = 0UL, byte[]? progressionBlob = null)
        {
            string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-tick-commands-{Guid.NewGuid():N}.db");
            SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(false);

            SqlAccountStore accounts = new(new SqliteDatabase(factory));
            SqlCharacterStore characters = new(new SqliteDatabase(factory));
            DateTimeOffset now = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
            Guid accountId = Guid.NewGuid();
            _ = await accounts.TryCreateAsync(new AccountRecord(accountId, "queuer", "QUEUER", new PasswordVerifier(string.Empty), now, false)).ConfigureAwait(false);

            AuthoritativeWorld world = TestWorld.Create(new RecordingOutboundSink(), d => d with
            {
                WorldSeed = Seed,
                ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(factory)),
                CharacterStore = characters,
                WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: new SqlChunkDeltaStore(new SqliteDatabase(factory))),
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
            await world.InitializeFromStoreAsync().ConfigureAwait(false);

            (int tx, int ty) = FindDestructibleProp(world);
            InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
            StarterGameCatalog.GrantStarterLoadout(inv, startingClass: 0);
            CharacterRecord hero = new(
                Guid.NewGuid(),
                accountId,
                "Queuer",
                Power: power,
                Look: default,
                PositionX: ((tx + 0.5f) * 32f) + 40f,
                PositionY: (ty + 0.5f) * 32f,
                CurrentHealth: 100f,
                MaxHealth: 100f,
                SelectedHotbarSlot: 0,
                InventoryBlob: InventoryBinaryCodec.Serialize(inv),
                UpdatedAtUtc: now,
                Potential: potential,
                Flags: CharacterTraits.StarterLoadoutGranted,
                ProgressionBlob: progressionBlob);
            _ = await characters.TryCreateAsync(hero).ConfigureAwait(false);
            world.TryEnterWorld(ConnectionId, hero).Status.Should().Be(OpStatus.Ok);

            return new WorldFixture(dbPath, factory, world, hero.Id, tx, ty);
        }

        public void Dispose()
        {
            _factory.Dispose();
            SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath))
            {
                File.Delete(_dbPath);
            }
        }

        private static (int X, int Y) FindDestructibleProp(AuthoritativeWorld world)
        {
            // Mirror the server's deterministic generator to find a destructible prop near spawn.
            ChunkWorld2D mirror = new(new ProceduralWorldGenerator(Seed), 32f, 0.0008f);
            int sx = (int)MathF.Floor(world.DefaultSpawnWorldPosition.X / 32f);
            int sy = (int)MathF.Floor(world.DefaultSpawnWorldPosition.Y / 32f);
            for (int r = 0; r <= 64; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == r &&
                            mirror.Props.TryGetPropAt(sx + dx, sy + dy, out MapProp prop) &&
                            prop.Destructibility.IsDestructible && !prop.Destructibility.IsDestroyed)
                        {
                            return (sx + dx, sy + dy);
                        }
                    }
                }
            }

            throw new InvalidOperationException("No destructible prop near spawn for the test seed.");
        }
    }
}
