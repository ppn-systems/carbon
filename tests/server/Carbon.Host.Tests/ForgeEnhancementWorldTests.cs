// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Forge.S2C;
using Carbon.Handlers.Items;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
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
using Carbon.Items.Enhancement;
using Carbon.Economy.Enhancement;
using Carbon.Progression.Achievements;

namespace Carbon.Host.Tests;

/// <summary>
/// Forge enhancement through the authoritative world (ADR-024): the server rolls, applies the outcome to the inventory and
/// wallet together, persists both, tells the owner, and announces notable outcomes to everyone in the world.
/// </summary>
public sealed class ForgeEnhancementWorldTests
{
    private const ulong Smith = 501UL;
    private const ulong Watcher = 502UL;

    [Fact]
    public async Task TryEnhanceInventoryItem_BlessedAttemptsAtPlus7_PersistLevelGoldAndCostsAndAnnounceTheSuccess()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);
        AchievementProbe achievements = new();
        f.World.Shared.Achievements.Set(achievements.Ledger);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 200f, UpgradeLevel: 7));
        f.AddMaterials(bag, 99, 9, "mana_crystal", "iron_ingot", "stone_core");
        uint blessed = f.Economy.Items.ResolveId("blessed_forge_scroll");
        bag.SetSlot(20, new ItemSlot(blessed, 20));
        CharacterRecord smith = await f.CreateCharacterAsync("Smith", bag, gold: 100_000).ConfigureAwait(true);
        CharacterRecord watcher = await f.CreateCharacterAsync("Watcher", new InventoryContainer(PlayerInventoryLayout.TotalCapacity), gold: 0).ConfigureAwait(true);
        f.World.TryEnterWorld(Smith, smith).Status.Should().Be(OpStatus.Ok);
        f.World.TryEnterWorld(Watcher, watcher).Status.Should().Be(OpStatus.Ok);
        f.World.StepFixedTick();
        f.Sink.WalletSyncs.Clear();

        ForgeSeriesReport receipt = new();
        int attempts = 0;
        for (int roll = 0; roll < 199 && receipt.LastOutcome != EnhancementOutcome.Success; roll++)
        {
            f.World.TryEnhanceSeries(Smith, 0, (ushort)blessed, 1, receipt).Status.Should().Be(OpStatus.Ok);
            receipt.LastProtectionSpent.Should().BeTrue();
            receipt.LastOutcome.Should().BeOneOf([EnhancementOutcome.Success, EnhancementOutcome.NoChange], "a blessed scroll never loses a level or the item");
            attempts++;
        }

        receipt.LastOutcome.Should().Be(EnhancementOutcome.Success);
        receipt.LevelBefore.Should().Be(7);
        receipt.LevelAfter.Should().Be(8);
        receipt.ItemId.Should().Be(StarterGameCatalog.IronSword);

        long feePerAttempt = f.Economy.ItemRules.Enhancement.GetSteps(f.Economy.ItemRules.GetItemTier(StarterGameCatalog.IronSword))[7].Gold;
        long expectedGold = 100_000 - (feePerAttempt * attempts);
        f.World.StepFixedTick();
        f.Sink.WalletSyncs.Should().Contain(w => w.ConnectionId == Smith && w.Gold == expectedGold, "the next tick sends the wallet syncs");
        f.Sink.Announcements.Should().ContainSingle("only the +8 success is notable (announce.successMinLevel = 7) and it is sent on the next tick");
        int walletSyncCountBeforeTick = f.Sink.WalletSyncs.Count;

        f.World.StepFixedTick();
        f.Sink.WalletSyncs.Should().HaveCount(walletSyncCountBeforeTick, "a later tick must not send the wallet syncs again");
        f.Sink.Announcements.Should().ContainSingle("tick must not re-send non-tick announcements");
        (ulong[] recipients, string name, ushort itemId, EnhancementOutcome announced, byte level) = f.Sink.Announcements[0];
        recipients.Should().BeEquivalentTo([Smith, Watcher], "the announcement goes to the whole world");
        name.Should().Be("Smith");
        itemId.Should().Be((ushort)StarterGameCatalog.IronSword);
        announced.Should().Be(EnhancementOutcome.Success);
        level.Should().Be(8);

        // Persistence round-trip: the stored character carries the new level, the spent costs and the paid fee.
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        CharacterRecord? stored = await f.Characters.FindByIdAsync(smith.Id).ConfigureAwait(true);
        stored.Should().NotBeNull();
        stored!.Gold.Should().Be(expectedGold);
        InventoryContainer reloaded = new(PlayerInventoryLayout.TotalCapacity);
        InventoryBinaryCodec.TryDeserializeInto(stored.InventoryBlob, reloaded).Should().BeTrue();
        reloaded.GetSlot(0).ItemId.Should().Be(StarterGameCatalog.IronSword);
        ItemEnhancementPolicy.GetUpgradeLevel(reloaded.GetSlot(0)).Should().Be(8);
        reloaded.CountItem(blessed).Should().Be(20 - attempts, "one scroll per attempt");
        reloaded.CountItem(f.Economy.Items.ResolveId("iron_ingot")).Should().Be(99 - attempts, "+7 costs 1 iron ingot (the tier-2 ingot) per attempt");
        reloaded.CountItem(f.Economy.Items.ResolveId("stone_core")).Should().Be(99 - attempts, "and 1 stone core (the tier-2 catalyst)");
        (await achievements.CountAsync(smith.Id, AchievementCounter.Enhanced).ConfigureAwait(true)).Should().Be(1U);
    }

    [Fact]
    public async Task TryEnhanceInventoryItem_SameWorldSeedAndTicks_OutcomesFollowTheSecretNotTheSeed()
    {
        // ADR-026: both worlds share the public world seed (1337) and run the same attempts on the same ticks. Only the
        // server secret differs, and only the secret decides the outcomes.
        IReadOnlyList<EnhancementOutcome> first = await ForgeOutcomesAsync(secret: 11UL).ConfigureAwait(true);
        IReadOnlyList<EnhancementOutcome> replay = await ForgeOutcomesAsync(secret: 11UL).ConfigureAwait(true);
        IReadOnlyList<EnhancementOutcome> otherSecret = await ForgeOutcomesAsync(secret: 12UL).ConfigureAwait(true);

        replay.Should().Equal(first, "the same secret replays the same forge outcomes (deterministic tests and audits)");
        otherSecret.Should().NotEqual(first, "knowing the world seed and the tick is not enough to reproduce a forge outcome");
    }

    private static async Task<IReadOnlyList<EnhancementOutcome>> ForgeOutcomesAsync(ulong secret)
    {
        using WorldFixture f = await WorldFixture.CreateAsync(secret).ConfigureAwait(true);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        const int swords = 12;
        for (ushort s = 0; s < swords; s++)
        {
            bag.SetSlot(s, new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 200f, UpgradeLevel: 9));
        }

        f.AddMaterials(bag, 198, swords, "iron_ingot");
        f.AddMaterials(bag, 297, swords + 2, "mana_crystal");
        f.AddMaterials(bag, 100, swords + 5, "stone_core");
        CharacterRecord smith = await f.CreateCharacterAsync("Seer", bag, gold: 10_000_000).ConfigureAwait(true);
        f.World.TryEnterWorld(Smith, smith).Status.Should().Be(OpStatus.Ok);

        List<EnhancementOutcome> outcomes = [];
        for (ushort s = 0; s < swords; s++)
        {
            ForgeSeriesReport report = new();
            f.World.TryEnhanceSeries(Smith, s, 0, 1, report).Status.Should().Be(OpStatus.Ok);
            outcomes.Add(report.LastOutcome);
        }

        return outcomes;
    }

    [Fact]
    public async Task TryEnhanceInventoryItem_PlusNineWithoutProtection_EventuallyShattersAnItemAndAnnouncesIt()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        const int swords = 12;
        for (ushort s = 0; s < swords; s++)
        {
            bag.SetSlot(s, new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 200f, UpgradeLevel: 9));
        }

        f.AddMaterials(bag, 198, swords, "iron_ingot");
        f.AddMaterials(bag, 297, swords + 2, "mana_crystal");
        f.AddMaterials(bag, 100, swords + 5, "stone_core");
        CharacterRecord smith = await f.CreateCharacterAsync("Breaker", bag, gold: 10_000_000).ConfigureAwait(true);
        f.World.TryEnterWorld(Smith, smith).Status.Should().Be(OpStatus.Ok);

        ForgeSeriesReport destroyed = new();
        ushort destroyedSlot = 0;
        for (ushort s = 0; s < swords && destroyed.LastOutcome != EnhancementOutcome.Destroyed; s++)
        {
            do
            {
                f.World.TryEnhanceSeries(Smith, s, 0, 1, destroyed).Status.Should().Be(OpStatus.Ok);
            }
            while (destroyed.LastOutcome == EnhancementOutcome.NoChange);

            destroyedSlot = s;
        }

        f.World.StepFixedTick();
        destroyed.LastOutcome.Should().Be(EnhancementOutcome.Destroyed, "+9 destroys 15% of attempts; a dozen swords under a fixed test secret reach one");
        destroyed.LastPreviousLevel.Should().Be(9);
        List<(ushort SlotIndex, ItemSlot Slot)> snapshot = [];
        f.World.TryGetInventorySnapshot(Smith, snapshot).Should().BeTrue();
        snapshot.Should().NotContain(x => x.SlotIndex == destroyedSlot, "a destroyed item leaves its slot empty");
        f.Sink.SlotChanges.Should().Contain(c => c.ConnectionId == Smith && c.SlotIndex == destroyedSlot && c.ItemId == 0U);
        f.Sink.Announcements.Should().Contain(a => a.Outcome == EnhancementOutcome.Destroyed && a.Level == 9 && a.PlayerName == "Breaker");
    }

    [Fact]
    public async Task TryEnhanceInventoryItem_NotEnoughGold_IsAConflictAndChangesNothing()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 200f, UpgradeLevel: 6));
        f.AddMaterials(bag, 10, 9, "iron_ingot", "mana_crystal", "stone_core");
        CharacterRecord smith = await f.CreateCharacterAsync("Pauper", bag, gold: 1).ConfigureAwait(true);
        f.World.TryEnterWorld(Smith, smith).Status.Should().Be(OpStatus.Ok);
        List<(ushort SlotIndex, ItemSlot Slot)> before = [];
        f.World.TryGetInventorySnapshot(Smith, before).Should().BeTrue();

        f.World.TryEnhanceInventoryItem(Smith, 0, 0).Should().Be(new WorldMutationOutcome(OpStatus.Conflict, 0U));

        List<(ushort SlotIndex, ItemSlot Slot)> after = [];
        f.World.TryGetInventorySnapshot(Smith, after).Should().BeTrue();
        after.Should().Equal(before);
        f.Sink.Announcements.Should().BeEmpty();
    }

    [Fact]
    public async Task TryEnhanceSeries_ThatDropsAndClimbsBack_CountsEverySuccessAndAnnouncesTheEndOnce()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);
        AchievementProbe achievements = new();
        f.World.Shared.Achievements.Set(achievements.Ledger);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        const int swords = 12;
        for (ushort s = 0; s < swords; s++)
        {
            bag.SetSlot(s, new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 200f, UpgradeLevel: 7));
        }

        f.AddMaterials(bag, 495, swords, "iron_ingot", "stone_core");
        CharacterRecord smith = await f.CreateCharacterAsync("Climber", bag, gold: 100_000_000).ConfigureAwait(true);
        f.World.TryEnterWorld(Smith, smith).Status.Should().Be(OpStatus.Ok);
        f.World.StepFixedTick();

        ForgeSeriesReport report = new();
        uint successes = 0U;
        for (ushort s = 0; s < swords && !(report.Stop == SeriesStop.Reached && report.Successes >= 2); s++)
        {
            f.Sink.Announcements.Clear();
            f.World.TryEnhanceSeries(Smith, s, 0, 100, report).Status.Should().Be(OpStatus.Ok);
            f.World.StepFixedTick();
            successes += (uint)report.Successes;
        }

        report.Stop.Should().Be(SeriesStop.Reached, "a fixed test secret reaches a series that drops and climbs back within a dozen swords");
        report.Successes.Should().BeGreaterThanOrEqualTo(2);
        f.Sink.Announcements.Should().ContainSingle("the level won back on the way is not told, only the one the series ended at")
            .Which.Level.Should().Be(8);
        (await achievements.CountAsync(smith.Id, AchievementCounter.Enhanced).ConfigureAwait(true)).Should().Be(successes, "as for as many single presses");
    }

    [Fact]
    public async Task ForgeReplies_AfterASeriesAndAfterARefusal_TellWhatWasSpentAndNothingElse()
    {
        using WorldFixture f = await WorldFixture.CreateAsync().ConfigureAwait(true);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 200f, UpgradeLevel: 9));
        f.AddMaterials(bag, 3, 1, "iron_ingot", "stone_core");
        uint blessed = f.Economy.Items.ResolveId("blessed_forge_scroll");
        bag.SetSlot(20, new ItemSlot(blessed, 3));
        CharacterRecord smith = await f.CreateCharacterAsync("Ledger", bag, gold: 10_000_000).ConfigureAwait(true);
        f.World.TryEnterWorld(Smith, smith).Status.Should().Be(OpStatus.Ok);
        ForgeSeriesReport report = new();
        WorldMutationOutcome outcome = f.World.TryEnhanceSeries(Smith, 0, (ushort)blessed, 2, report);
        using UpgradeInventoryItemReply reply = new();

        ForgeReplies.Fill(reply, outcome.Status, report);

        reply.Status.Should().Be(OpStatus.Ok);
        reply.Attempts.Should().Be((byte)report.Attempts);
        reply.PreviousLevel.Should().Be(9);
        reply.ScrollsSpent.Should().Be((byte)report.Attempts);
        reply.GoldSpent.Should().Be(report.GoldSpent).And.BePositive();
        reply.MaterialIds.Should().HaveCount(2);
        reply.MaterialCounts.Should().OnlyContain(c => c == report.Attempts);

        ForgeReplies.Fill(reply, OpStatus.OutOfRange, report);

        reply.Status.Should().Be(OpStatus.OutOfRange);
        reply.Attempts.Should().Be(0);
        reply.GoldSpent.Should().Be(0L);
        reply.MaterialIds.Should().BeEmpty();
        reply.MaterialCounts.Should().BeEmpty();
        reply.Stop.Should().Be(SeriesStop.None);
    }

    private sealed class WorldFixture : IDisposable
    {
        private readonly string _dbPath;
        private readonly SqliteConnectionFactory _factory;
        private readonly SqlAccountStore _accounts;
        private readonly Guid _accountId = Guid.NewGuid();

        private WorldFixture(string dbPath, SqliteConnectionFactory factory, GameEconomy economy, ulong secret)
        {
            _dbPath = dbPath;
            _factory = factory;
            _accounts = new SqlAccountStore(new SqliteDatabase(factory));
            this.Economy = economy;
            this.Characters = new SqlCharacterStore(new SqliteDatabase(factory));
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(factory)),
                CharacterStore = this.Characters,
                WorldRows = new InMemoryWorldRowsStore(characters: this.Characters, chunks: new SqlChunkDeltaStore(new SqliteDatabase(factory))),
                Economy = economy,
                Entropy = TestGameplayEntropy.Create(secret),
            });
        }

        public GameEconomy Economy { get; }

        public SqlCharacterStore Characters { get; }

        public RecordingOutboundSink Sink { get; } = new();

        public AuthoritativeWorld World { get; }

        public static async Task<WorldFixture> CreateAsync(ulong secret = 1337UL)
        {
            string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-forge-test-{Guid.NewGuid():N}.db");
            SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
            WorldFixture fixture = new(dbPath, factory, economy, secret);
            await fixture.World.InitializeFromStoreAsync().ConfigureAwait(true);
            int spawnTx = (int)MathF.Floor(fixture.World.DefaultSpawnWorldPosition.X / 32f);
            int spawnTy = (int)MathF.Floor(fixture.World.DefaultSpawnWorldPosition.Y / 32f);
            fixture.World.Chunks.Buildings.ForcePlaceStructure(spawnTx + 1, spawnTy, StructureKind.ForgeAnvil);
            (await fixture._accounts.TryCreateAsync(new AccountRecord(fixture._accountId, "forger", "FORGER", new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false)).ConfigureAwait(true))
                .Should().BeTrue();
            return fixture;
        }

        public void AddMaterials(InventoryContainer bag, int quantity, int firstSlot, params string[] codes)
        {
            int slot = firstSlot;
            foreach (string code in codes)
            {
                uint id = this.Economy.Items.ResolveId(code);
                int remaining = quantity;
                while (remaining > 0)
                {
                    int stack = Math.Min(remaining, this.Economy.Items.GetMaxStack(id));
                    bag.SetSlot(slot++, new ItemSlot(id, stack));
                    remaining -= stack;
                }
            }
        }

        public async Task<CharacterRecord> CreateCharacterAsync(string name, InventoryContainer bag, long gold)
        {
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

        public void Dispose()
        {
            _factory.Dispose();
            SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath))
            {
                File.Delete(_dbPath);
            }
        }
    }
}
