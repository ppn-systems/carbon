// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Economy.Gems;
using Carbon.Economy.Gems.Drilling;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Items.Sockets;
using Carbon.Progression.Achievements;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Gem sockets through the authoritative world (ADR-093): the forge actions persist, and a socketed item keeps its gems on
/// the ground, through death, relogin and a server restart. Chest, trade and guild vault borders are in their own tests.
/// </summary>
public sealed class GemSocketWorldTests
{
    private const ulong Player = 601UL;
    private const ushort SwordSlot = 0;
    private const ushort GemSlot = 1;
    private const ushort BitSlot = 2;

    [Theory]
    [OnEachProvider]
    public async Task Socketing_AtAForge_MovesTheGemChargesTheFeeAndPersists(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using Fixture f = await Fixture.CreateAsync(database: database).ConfigureAwait(true);
        AchievementProbe achievements = new();
        f.World.Shared.Achievements.Set(achievements.Ledger);
        CharacterRecord smith = await f.CreateAsync("Jeweller", gold: 10_000, (SwordSlot, f.Saber()), (GemSlot, new ItemSlot(Ruby, 1))).ConfigureAwait(true);
        f.World.TryEnterWorld(Player, smith).Status.Should().Be(OpStatus.Ok);

        f.World.Players.TryGetByConnection(Player, out PlayerState? jeweller).Should().BeTrue();
        jeweller!.Quest = QuestWorldFixture.QuestAt("mastery_gem");

        ValueTask<WorldMutationOutcome> inserted = f.World.SubmitSocketItemAsync(Player, SocketAction.Insert, SwordSlot, 1, GemSlot);
        f.World.StepFixedTick();
        (await inserted.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

        jeweller.Quest.Progress.Should().Be(1L, "the socket quest counts it");
        f.Bag()[SwordSlot].Sockets[1].Should().Be(Gem.Of(GemKind.Ruby, 1));
        f.Bag().Should().NotContainKey(GemSlot);
        f.World.StepFixedTick();
        f.Sink.SlotChanges.Should().Contain(c => c.ConnectionId == Player && c.SlotIndex == SwordSlot);
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        CharacterRecord stored = (await f.Characters.FindByIdAsync(smith.Id).ConfigureAwait(true))!;
        stored.Gold.Should().Be(10_000 - 250, "a tier 5 insert costs 250 gold");

        ValueTask<WorldMutationOutcome> removed = f.World.SubmitSocketItemAsync(Player, SocketAction.Remove, SwordSlot, 1, 0);
        f.World.StepFixedTick();
        (await removed.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

        f.Bag()[SwordSlot].Sockets.Drilled.Should().Be(2, "taking a gem out leaves its socket open");
        f.Bag()[SwordSlot].Sockets[1].IsValid.Should().BeFalse();
        f.Bag().Values.Should().ContainSingle(s => s.ItemId == Ruby).Which.Quantity.Should().Be(1);
        (await achievements.CountAsync(smith.Id, AchievementCounter.Socketed).ConfigureAwait(true)).Should().Be(1U);
    }

    [Fact]
    public async Task SocketingACitrine_RaisesWhatTheWearersKillsPay_FromThatTickOn()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        uint citrine = f.Economy.ItemRules.Gems.ItemOf(Gem.Of(GemKind.Citrine, 3));
        CharacterRecord smith = await f.CreateAsync("Hunter", gold: 10_000, (SwordSlot, f.Saber()), (GemSlot, new ItemSlot(citrine, 1))).ConfigureAwait(true);
        f.World.TryEnterWorld(Player, smith).Status.Should().Be(OpStatus.Ok);
        f.World.Players.TryGetByConnection(Player, out PlayerState? hunter).Should().BeTrue();
        hunter!.Gains.Current.IsEmpty.Should().BeTrue();

        f.World.TrySocketItem(Player, SocketAction.Insert, SwordSlot, 0, GemSlot).Status.Should().Be(OpStatus.Ok);
        f.World.StepFixedTick();

        hunter.Gains.Current.PowerPercent.Should().Be(6f);
        hunter.Gains.Current.PotentialPercent.Should().Be(0f);
    }

    [Fact]
    public async Task Drilling_AtAForge_SpendsGoldAndBitsOpensOneSocketAndSurvivesRelogin()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        uint bit = f.Economy.ItemRules.Gems.Drill.BitItemId;
        CharacterRecord smith = await f.CreateAsync("Driller", gold: 1_000_000, (SwordSlot, f.Undrilled()), (GemSlot, new ItemSlot(Ruby, 1)), (BitSlot, new ItemSlot(bit, 99)))
            .ConfigureAwait(true);
        f.World.TryEnterWorld(Player, smith).Status.Should().Be(OpStatus.Ok);
        f.World.TrySocketItem(Player, SocketAction.Insert, SwordSlot, 0, GemSlot).Status.Should().Be(OpStatus.Conflict, "a socket not drilled takes no gem");

        DrillSeriesReport report = new();
        f.World.TryDrillSeries(Player, SwordSlot, 99, report).Status.Should().Be(OpStatus.Ok);
        f.World.StepFixedTick();

        report.Opened.Should().BeTrue("a tier 5 socket misses 99 times in a row about once in 10^30");
        report.GoldSpent.Should().Be(report.Attempts * 3_700L);
        ItemSlot drilled = f.Bag()[SwordSlot];
        drilled.Sockets.Drilled.Should().Be(1);
        drilled.Sockets[0].IsValid.Should().BeFalse();
        f.Bag()[BitSlot].Quantity.Should().Be(99 - report.Attempts);

        f.World.LeaveWorld(Player).Should().BeTrue();
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        CharacterRecord stored = (await f.Characters.FindByIdAsync(smith.Id).ConfigureAwait(true))!;
        stored.Gold.Should().Be(1_000_000 - report.GoldSpent);
        f.World.TryEnterWorld(Player, stored).Status.Should().Be(OpStatus.Ok);
        f.Bag()[SwordSlot].Should().Be(drilled);
    }

    [Fact]
    public async Task Drilling_WithoutAForgeInReach_IsRefusedAndChangesNothing()
    {
        using Fixture f = await Fixture.CreateAsync(forge: false).ConfigureAwait(true);
        uint bit = f.Economy.ItemRules.Gems.Drill.BitItemId;
        CharacterRecord smith = await f.CreateAsync("Outside", gold: 10_000, (SwordSlot, f.Undrilled()), (BitSlot, new ItemSlot(bit, 5))).ConfigureAwait(true);
        f.World.TryEnterWorld(Player, smith).Status.Should().Be(OpStatus.Ok);
        Dictionary<ushort, ItemSlot> before = f.Bag();

        f.World.TryDrillSeries(Player, SwordSlot, 1, new DrillSeriesReport()).Status.Should().Be(OpStatus.OutOfRange);

        f.Bag().Should().Equal(before);
    }

    [Fact]
    public async Task Socketing_WithoutAForgeInReach_IsRefusedAndChangesNothing()
    {
        using Fixture f = await Fixture.CreateAsync(forge: false).ConfigureAwait(true);
        CharacterRecord smith = await f.CreateAsync("Wanderer", gold: 10_000, (SwordSlot, f.Saber()), (GemSlot, new ItemSlot(Ruby, 1))).ConfigureAwait(true);
        f.World.TryEnterWorld(Player, smith).Status.Should().Be(OpStatus.Ok);
        Dictionary<ushort, ItemSlot> before = f.Bag();

        f.World.TrySocketItem(Player, SocketAction.Insert, SwordSlot, 0, GemSlot).Status.Should().Be(OpStatus.OutOfRange);

        f.Bag().Should().Equal(before);
    }

    [Fact]
    public async Task SocketedItem_DroppedOnTheGroundAndPickedUp_KeepsItsGems()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        ItemSlot saber = f.Socketed();
        f.World.TryEnterWorld(Player, await f.CreateAsync("Dropper", 0, (SwordSlot, saber)).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        f.Sink.Spawns.Clear();

        f.World.TryDropInventoryItem(Player, SwordSlot, 1).Should().Be(OpStatus.Ok);
        f.World.StepFixedTick();
        ulong loot = f.Sink.Spawns.Select(s => s.Snapshot).First(s => s.Kind == EntityKind.LootDrop).NetworkId;
        f.Bag().Should().BeEmpty();
        for (int tick = 0; tick < 90 && f.Bag().Count == 0; tick++)
        {
            _ = f.World.EnqueuePickupLoot(Player, loot);
            f.World.StepFixedTick();
        }

        f.Bag().Values.Should().ContainSingle().Which.Should().Be(saber);
    }

    [Fact]
    public async Task SocketedItem_SurvivesDeathAndRespawn()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        ItemSlot saber = f.Socketed();
        CharacterRecord record = await f.CreateAsync("Fallen", 0, (SwordSlot, saber)).ConfigureAwait(true);
        EntitySpawnSnapshot mob = await FindMonsterAsync(f).ConfigureAwait(true);
        EnterWorldOutcome entered = f.World.TryEnterWorld(Player, record with { PositionX = mob.PositionX + 12f, PositionY = mob.PositionY, CurrentHealth = 1f });
        entered.Status.Should().Be(OpStatus.Ok);
        for (int tick = 0; tick < 1_200 && !f.World.IsPlayerDead(Player); tick++)
        {
            f.World.StepFixedTick();
        }

        f.World.IsPlayerDead(Player).Should().BeTrue("a 1 HP player standing next to a monster must eventually be killed");
        ValueTask<WorldMutationOutcome> respawn = f.World.SubmitRespawnAsync(Player);
        f.World.StepFixedTick();
        (await respawn.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

        f.Bag()[SwordSlot].Should().Be(saber with { Durability = f.Bag()[SwordSlot].Durability });
    }

    [Fact]
    public async Task SocketedItem_KeepsItsGemsAcrossRelogin()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        CharacterRecord record = await f.CreateAsync("Returner", 10_000, (SwordSlot, f.Saber()), (GemSlot, new ItemSlot(Ruby, 1))).ConfigureAwait(true);
        f.World.TryEnterWorld(Player, record).Status.Should().Be(OpStatus.Ok);
        f.World.TrySocketItem(Player, SocketAction.Insert, SwordSlot, 0, GemSlot).Status.Should().Be(OpStatus.Ok);
        ItemSlot socketed = f.Bag()[SwordSlot];

        f.World.LeaveWorld(Player).Should().BeTrue();
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.World.TryEnterWorld(Player, (await f.Characters.FindByIdAsync(record.Id).ConfigureAwait(true))!).Status.Should().Be(OpStatus.Ok);

        socketed.Sockets[0].Should().Be(Gem.Of(GemKind.Ruby, 1));
        f.Bag()[SwordSlot].Should().Be(socketed);
    }

    [Theory]
    [OnEachProvider]
    public async Task SocketedItem_KeepsItsGemsAcrossAServerRestart(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using Fixture first = await Fixture.CreateAsync(database: database).ConfigureAwait(true);
        CharacterRecord record = await first.CreateAsync("Sleeper", 10_000, (SwordSlot, first.Saber()), (GemSlot, new ItemSlot(Ruby, 1))).ConfigureAwait(true);
        first.World.TryEnterWorld(Player, record).Status.Should().Be(OpStatus.Ok);
        first.World.TrySocketItem(Player, SocketAction.Insert, SwordSlot, 0, GemSlot).Status.Should().Be(OpStatus.Ok);
        ItemSlot socketed = first.Bag()[SwordSlot];
        await first.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);

        using Fixture second = await Fixture.CreateAsync(database: database).ConfigureAwait(true);
        second.World.TryEnterWorld(Player, (await second.Characters.FindByIdAsync(record.Id).ConfigureAwait(true))!).Status.Should().Be(OpStatus.Ok);

        second.Bag()[SwordSlot].Should().Be(socketed);
    }

    private static uint Ruby => 388U;

    private static async Task<EntitySpawnSnapshot> FindMonsterAsync(Fixture f)
    {
        for (int probe = 1; probe <= 12; probe++)
        {
            ulong connection = 700UL + (ulong)probe;
            CharacterRecord record = await f.CreateAsync($"Probe{probe}", 0).ConfigureAwait(true);
            f.World.TryEnterWorld(connection, record with { PositionX = ((probe * 32) + 16) * 32f, PositionY = 16f * 32f }).Status.Should().Be(OpStatus.Ok);
            f.World.StepFixedTick();
            foreach ((ulong id, EntitySpawnSnapshot snapshot) in f.Sink.Spawns)
            {
                if (id == connection && snapshot.Kind == EntityKind.Monster)
                {
                    _ = f.World.LeaveWorld(connection);
                    return snapshot;
                }
            }
        }

        throw new InvalidOperationException("wilderness chunks should populate monsters");
    }

    private sealed class Fixture : IDisposable
    {
        private readonly PersistenceStores _stores;
        private readonly Guid _accountId = Guid.NewGuid();
        private readonly bool _ownsDatabase;

        private Fixture(TestDatabase database, bool ownsDatabase, PersistenceStores stores, GameEconomy economy)
        {
            this.Database = database;
            _ownsDatabase = ownsDatabase;
            _stores = stores;
            this.Economy = economy;
            this.Characters = database.Characters;
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                ChunkDeltaStore = stores.ChunkDeltas,
                CharacterStore = this.Characters,
                WorldRows = new InMemoryWorldRowsStore(characters: this.Characters, chunks: stores.ChunkDeltas),
                Economy = economy,
                Entropy = TestGameplayEntropy.Create(1UL),
            });
        }

        public TestDatabase Database { get; }

        public GameEconomy Economy { get; }

        public ICharacterStore Characters { get; }

        public RecordingOutboundSink Sink { get; } = new();

        public AuthoritativeWorld World { get; }

        public static async Task<Fixture> CreateAsync(bool forge = true, TestDatabase? database = null)
        {
            bool ownsDatabase = database is null;
            database ??= TestDatabase.Create(DatabaseProvider.Sqlite);
            PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
            GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
            Fixture fixture = new(database, ownsDatabase, stores, economy);
            await fixture.World.InitializeFromStoreAsync().ConfigureAwait(true);
            if (forge)
            {
                int tx = (int)MathF.Floor(fixture.World.DefaultSpawnWorldPosition.X / 32f);
                int ty = (int)MathF.Floor(fixture.World.DefaultSpawnWorldPosition.Y / 32f);
                fixture.World.Chunks.Buildings.ForcePlaceStructure(tx + 1, ty, StructureKind.ForgeAnvil);
            }

            (await database.Accounts.TryCreateAsync(new AccountRecord(
                fixture._accountId, $"gem-{fixture._accountId:N}"[..24], $"GEM-{fixture._accountId:N}"[..24], new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false)).ConfigureAwait(true))
                .Should().BeTrue();
            return fixture;
        }

        public ItemSlot Undrilled() => new(this.Economy.Items.ResolveId("emberite_saber"), 1, InstanceId: 31UL, Durability: 200f);

        public ItemSlot Saber() => this.Undrilled() with { Sockets = default(ItemSockets).DrillNext().DrillNext() };

        public ItemSlot Socketed() =>
            this.Saber() with { Sockets = default(ItemSockets).With(0, Gem.Of(GemKind.Ruby, 3)).With(1, Gem.Of(GemKind.Topaz, 2)) };

        public async Task<CharacterRecord> CreateAsync(string name, long gold, params (ushort Slot, ItemSlot Item)[] items)
        {
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            foreach ((ushort slot, ItemSlot item) in items)
            {
                bag.SetSlot(slot, in item);
            }

            CharacterRecord record = new(
                Guid.NewGuid(),
                _accountId,
                name,
                1,
                default,
                this.World.DefaultSpawnWorldPosition.X,
                this.World.DefaultSpawnWorldPosition.Y,
                100f,
                100f,
                0,
                InventoryBinaryCodec.Serialize(bag),
                ManualClock.DefaultStart,
                Gold: gold);
            (await this.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
            return record;
        }

        public Dictionary<ushort, ItemSlot> Bag()
        {
            List<(ushort SlotIndex, ItemSlot Slot)> snapshot = [];
            this.World.TryGetInventorySnapshot(Player, snapshot).Should().BeTrue();
            return snapshot.Where(s => !s.Slot.IsEmpty).ToDictionary(s => s.SlotIndex, s => s.Slot);
        }

        public void Dispose()
        {
            _stores.Dispose();
            if (_ownsDatabase)
            {
                this.Database.Dispose();
            }
        }
    }
}
