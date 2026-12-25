// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Bounties;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.StatusEffects;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Items;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Worlds;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Primitives;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class BountyAndWaystoneTests
{
    private sealed class FakeWaystoneWorld(
        string id,
        (int TileX, int TileY)? bed,
        IReadOnlyList<(int TileX, int TileY)> waystones) : IWaystoneWorldEndpoint
    {
        public string Id => id;

        public bool TryFindOwnedBed(ulong ownerId, out int tileX, out int tileY)
        {
            if (bed is { } b)
            {
                tileX = b.TileX;
                tileY = b.TileY;
                return true;
            }

            tileX = 0;
            tileY = 0;
            return false;
        }

        public void CollectWaystones(ulong ownerId, List<(int TileX, int TileY)> results) =>
            results.AddRange(waystones);

        public string WaystoneNameAt(int tileX, int tileY) => string.Empty;

        public byte BiomeAt(int tileX, int tileY) => 0;
    }

    [Fact]
    public async Task BountyBoard_EightTierRepeatableContracts_EnforcesTenTurnLimit_AndExclusiveMysteryRewards()
    {
        Board board = new();
        BountyTierSpec woodSpec = BountyTierCatalog.ForSlot(0);

        // Query while Available: all 8 tiers must mask TargetId and RequiredCount to 0.
        WorldBountyOutcome initial = await board.ActAsync(BountyActionKind.Query);
        initial.DailyTurnsUsed.Should().Be(0);
        initial.Entries.Should().HaveCount(8);
        foreach (BountyContractEntry entry in initial.Entries)
        {
            entry.State.Should().Be(BountySlotState.Available);
            entry.TargetId.Should().Be(0);
            entry.RequiredCount.Should().Be(0);
        }

        // Accepting slot 0 (Wood) unseals its randomized monster and count within Wood range, consuming turn 1.
        WorldBountyOutcome accepted = await board.ActAsync(BountyActionKind.Accept, 0);
        accepted.Status.Should().Be(OpStatus.Ok);
        accepted.Entries[0].State.Should().Be(BountySlotState.Accepted);
        accepted.Entries[0].TargetId.Should().NotBe(0);
        accepted.Entries[0].RequiredCount.Should().BeInRange(woodSpec.MinCount, woodSpec.MaxCount);

        // Attempting to accept a second contract (slot 1) while slot 0 is active is refused.
        (await board.ActAsync(BountyActionKind.Accept, 1)).Status.Should().Be(OpStatus.Conflict);

        // Every kill of the unsealed target counts; the last completes slot 0, still blocking slot 1 until claimed.
        ushort targetId = accepted.Entries[0].TargetId;
        ushort reqCount = accepted.Entries[0].RequiredCount;
        for (int i = 1; i <= reqCount; i++)
        {
            board.Kill(targetId, accepted.DayNumber);
            BountyContractEntry after = (await board.ActAsync(BountyActionKind.Query)).Entries[0];
            after.CurrentCount.Should().Be((ushort)i);
            after.State.Should().Be(i < reqCount ? BountySlotState.Accepted : BountySlotState.Completed);
        }

        (await board.ActAsync(BountyActionKind.Accept, 1)).Status.Should().Be(OpStatus.Conflict);

        WorldBountyOutcome claimed = await board.ActAsync(BountyActionKind.Claim, 0);
        claimed.Status.Should().Be(OpStatus.Ok);
        claimed.Entries[0].State.Should().Be(BountySlotState.Available, "claimed slot resets to Available so any rank can be repeated");
        AssertExclusiveMysteryReward(woodSpec, board.Service.GetCharacterContracts(board.HeroId, accepted.DayNumber, turnNumber: 1)[0]);

        // Slot 0 can be accepted again (turn 2), and abandoning consumes the turn without refunding it.
        (await board.ActAsync(BountyActionKind.Accept, 0)).Status.Should().Be(OpStatus.Ok);
        (await board.ActAsync(BountyActionKind.Abandon, 0)).Status.Should().Be(OpStatus.Ok);

        // Consume remaining turns (turns 3..10) via accept + abandon; 11th accept must be rejected.
        for (int turn = 3; turn <= BountyService.MaxDailyTurns; turn++)
        {
            byte slot = (byte)(turn % BountyService.DailySlotCount);
            (await board.ActAsync(BountyActionKind.Accept, slot)).Status.Should().Be(OpStatus.Ok);
            (await board.ActAsync(BountyActionKind.Abandon, slot)).Status.Should().Be(OpStatus.Ok);
        }

        (await board.ActAsync(BountyActionKind.Query)).DailyTurnsUsed.Should().Be(BountyService.MaxDailyTurns);
        (await board.ActAsync(BountyActionKind.Accept, 0)).Status.Should().Be(OpStatus.Conflict);
    }

    [Fact]
    public async Task BountyGold_OfALowStageHero_IsCappedPerStage_OnTheBoardAndAtTheClaim()
    {
        GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
        Board board = new(economy: economy);
        long cap = economy.Config.Bounty.GetGoldCap(1);
        BountyTierSpec spec = BountyTierCatalog.ForSlot(0);
        cap.Should().BeLessThan(spec.MinGold, "the case must cap the roll");

        WorldBountyOutcome initial = await board.ActAsync(BountyActionKind.Query);
        initial.Entries[0].RewardGold.Should().Be((int)cap);

        int turn = 1;
        while (board.Service.GetCharacterContracts(board.HeroId, initial.DayNumber, turn)[0].RewardGold == 0)
        {
            (await board.ActAsync(BountyActionKind.Accept, 0)).Status.Should().Be(OpStatus.Ok);
            (await board.ActAsync(BountyActionKind.Abandon, 0)).Status.Should().Be(OpStatus.Ok);
            turn++;
        }

        BountyContractEntry accepted = (await board.ActAsync(BountyActionKind.Accept, 0)).Entries[0];
        for (int i = 0; i < accepted.RequiredCount; i++)
        {
            board.Kill(accepted.TargetId, initial.DayNumber);
        }

        long before = board.Hero.Wallet.Gold;
        (await board.ActAsync(BountyActionKind.Claim, 0)).Status.Should().Be(OpStatus.Ok);

        (board.Hero.Wallet.Gold - before).Should().Be(cap);
    }

    [Fact]
    public async Task BountyGold_OfAnOpenSlot_IsTheMostItsRankPays()
    {
        WorldBountyOutcome outcome = await new Board().ActAsync(BountyActionKind.Query);

        outcome.Entries[0].RewardGold.Should().Be(BountyTierCatalog.ForSlot(0).MaxGold);
    }

    private static void AssertExclusiveMysteryReward(in BountyTierSpec spec, in BountyContractTemplate template)
    {
        int rewardKinds =
            (template.RewardGold > 0 ? 1 : 0) +
            (template.RewardDiamonds > 0 ? 1 : 0) +
            (template.RewardItemId != 0 ? 1 : 0);
        rewardKinds.Should().Be(1, "each completed bounty rolls exclusively Gold, Diamonds, or Lucky Spin Tickets");
        if (template.RewardGold > 0)
        {
            template.RewardGold.Should().BeInRange(spec.MinGold, spec.MaxGold);
        }
        else if (template.RewardDiamonds > 0)
        {
            template.RewardDiamonds.Should().BeInRange(spec.MinDiamonds, spec.MaxDiamonds);
        }
        else
        {
            template.RewardItemId.Should().Be(369);
            template.RewardItemCount.Should().BeInRange(spec.MinTickets, spec.MaxTickets);
        }
    }

    [Fact]
    public void WaystoneTravelService_HomeRecallPrefersTheBed()
    {
        FakeWaystoneWorld skyhaven = new("skyhaven", null, []);
        FakeWaystoneWorld overworld = new("overworld", (120, 80), [(50, 50), (200, 150)]);
        IWaystoneWorldEndpoint[] worlds = [skyhaven, overworld];

        WaystoneTravelService.TryResolveHomeRecall(worlds, 1UL, "skyhaven", (10, 10), out WaystoneDestination home).Should().BeTrue();
        home.Kind.Should().Be(WaystoneDestinationKind.HomeBed);
        home.WorldId.Should().Be("overworld");
        (home.TileX, home.TileY).Should().Be((120, 80));
    }

    [Fact]
    public void CollectDestinations_ListsSortedWaystones_ThenTheBedAndSkyhaven_AndCapsTheWaystones()
    {
        (int TileX, int TileY)[] many = new (int, int)[WaystoneLimits.MaxListedWaystones + 3];
        for (int i = 0; i < many.Length; i++)
        {
            many[i] = (many.Length - i, -i);
        }

        IWaystoneWorldEndpoint[] worlds = [new FakeWaystoneWorld("skyhaven", null, []), new FakeWaystoneWorld("overworld", (-5, 7), many)];
        List<WaystoneDestination> destinations = [];

        WaystoneTravelService.CollectDestinations(worlds, 1UL, "skyhaven", (10, 11), destinations);

        destinations.Count.Should().Be(WaystoneLimits.MaxListedWaystones + 2);
        destinations.FindAll(d => d.Kind == WaystoneDestinationKind.Waystone).Count.Should().Be(WaystoneLimits.MaxListedWaystones);
        destinations[0].TileX.Should().Be(1);
        destinations[1].TileX.Should().Be(2);
        destinations[^2].Should().Be(new WaystoneDestination("overworld", -5, 7, WaystoneDestinationKind.HomeBed));
        destinations[^1].Should().Be(new WaystoneDestination("skyhaven", 10, 11, WaystoneDestinationKind.Skyhaven));
        HashSet<ulong> ids = [];
        foreach (WaystoneDestination destination in destinations)
        {
            ids.Add(WaystoneTravelService.IdOf(worlds, in destination)).Should().BeTrue("each destination has its own id");
        }
    }

    [Fact]
    public async Task BountyTickets_WithAFullBag_NeverFillTheWornSlots_AndLieThereForTheirOwner()
    {
        Board board = new(fullBag: true);
        BountyContractEntry accepted = (await board.ActAsync(BountyActionKind.Accept, 0)).Entries[0];
        int day = (await board.ActAsync(BountyActionKind.Query)).DayNumber;
        for (int i = 0; i < accepted.RequiredCount; i++)
        {
            board.Kill(accepted.TargetId, day);
        }

        (await board.ActAsync(BountyActionKind.Claim, 0)).Status.Should().Be(OpStatus.Ok);

        board.Loot.Count.Should().BePositive("the first contract of this hero pays a ticket");
        board.Loot.Entries.Should().OnlyContain(e => e.OwnerCharacterId == board.HeroId && e.ProtectedUntilTick > 0UL);
        board.Hero.Inventory.Slots[PlayerInventoryLayout.BagLimit..].ToArray().Should().OnlyContain(s => s.IsEmpty);
    }

    [Fact]
    public void StatusDurationWard_DungeonWardHalvesDebuffs()
    {
        StatusDurationWard ward = new() { HasDungeonWard = true, Blindness = 0.55f };
        ward.ScaleFor("poisoned").Should().BeApproximately(0.5f, 0.001f);
        ward.ScaleFor("bleeding").Should().BeApproximately(0.5f, 0.001f);
        ward.ScaleFor("weakness").Should().BeApproximately(0.5f, 0.001f);
        ward.ScaleFor("blindness").Should().BeApproximately(0.225f, 0.001f);
    }

    [Fact]
    public void ItemCatalog_LoadsAdr077PotionsAndMeals()
    {
        ItemCatalog catalog = ItemRules.LoadShippedDefaults().ItemCatalog;
        catalog.TryGetByCode("night_vision_potion", out ItemCatalogEntry? nv).Should().BeTrue();
        nv!.GrantsStatusEffect.Should().Be("night_vision");

        catalog.TryGetByCode("antidote_tonic", out ItemCatalogEntry? antidote).Should().BeTrue();
        antidote!.CleansesStatusEffects.Should().Contain("poisoned");

        catalog.TryGetByCode("home_recall_scroll", out ItemCatalogEntry? recall).Should().BeTrue();
        recall!.Id.Should().Be(362U);

        catalog.TryGetByCode("lucky_spin_ticket", out ItemCatalogEntry? ticket).Should().BeTrue();
        ticket!.Id.Should().Be(369U);
    }

    [Fact]
    public async Task BountyBoard_PerCharacterRandomization_AndAbandonUnlocksOtherTiers()
    {
        Board board = new();
        BountyContractTemplate[] templatesA = board.Service.GetCharacterContracts(Guid.NewGuid(), 3);
        BountyContractTemplate[] templatesB = board.Service.GetCharacterContracts(Guid.NewGuid(), 3);
        templatesA.Should().HaveCount(8);
        templatesB.Should().HaveCount(8);
        templatesA.Should().NotEqual(templatesB);

        for (int i = 0; i < 8; i++)
        {
            BountyTierSpec spec = BountyTierCatalog.ForSlot(i);
            templatesA[i].RequiredCount.Should().BeInRange(spec.MinCount, spec.MaxCount);
            AssertExclusiveMysteryReward(spec, templatesA[i]);
        }

        (await board.ActAsync(BountyActionKind.Accept, 2)).Status.Should().Be(OpStatus.Ok);

        WorldBountyOutcome abandoned = await board.ActAsync(BountyActionKind.Abandon, 2);
        abandoned.Status.Should().Be(OpStatus.Ok);
        abandoned.Entries[2].State.Should().Be(BountySlotState.Available);
        abandoned.Entries[2].TargetId.Should().Be(0);

        WorldBountyOutcome other = await board.ActAsync(BountyActionKind.Accept, 3);
        other.Status.Should().Be(OpStatus.Ok);
        other.Entries[3].State.Should().Be(BountySlotState.Accepted);
        other.Entries[3].TargetId.Should().NotBe(0);
    }

    /// <summary>A world with a bounty board next to one hero.</summary>
    private sealed class Board
    {
        private const ulong Connection = 9UL;

        // The contracts are rolled per character, day and turn. With the constant key below, this hero's first one on
        // day 1 is a kill contract that pays a ticket.
        private static readonly Guid s_heroId = new("0000000e-0000-0000-0000-000000000000");

        private readonly AuthoritativeWorld _world;
        private readonly int _tileX;
        private readonly int _tileY;

        public Board(bool fullBag = false, GameEconomy? economy = null)
        {
            this.Service = new BountyService(
                new GameplayEntropy(GameplayKey.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]), bootSalt: 1UL, tickRate: 30),
                new InMemoryBountyStore());
            _world = new AuthoritativeWorld(
                1337UL,
                32f,
                0.0008f,
                30,
                Substitute.For<IChunkDeltaStore>(),
                Substitute.For<ICharacterStore>(),
                new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
                economy: economy,
                entropy: TestGameplayEntropy.Create(1UL), time: new ManualClock());
            _world.BountyCoordinator.SetBountyService(this.Service);

            Vector2 spawn = _world.DefaultSpawnWorldPosition;
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            for (int i = 0; fullBag && i < PlayerInventoryLayout.BagLimit; i++)
            {
                bag.SetSlot(i, new ItemSlot(362U, 1));
            }

            CharacterRecord hero = new(
                this.HeroId, Guid.NewGuid(), "Hunter", 1, default, spawn.X, spawn.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch,
                Flags: CharacterTraits.StarterLoadoutGranted);
            _world.TryEnterWorld(Connection, hero).Status.Should().Be(OpStatus.Ok);
            _tileX = (int)MathF.Floor(spawn.X / 32f) + 1;
            _tileY = (int)MathF.Floor(spawn.Y / 32f);
            _world.Chunks.Buildings.ForcePlaceStructure(_tileX, _tileY, StructureKind.BountyBoard);
        }

        public Guid HeroId { get; } = s_heroId;

        public BountyService Service { get; }

        public Carbon.Application.World.Loot.GroundLootService Loot => _world.GroundLoot;

        public PlayerState Hero
        {
            get
            {
                _world.Players.TryGetByConnection(Connection, out PlayerState? hunter).Should().BeTrue();
                return hunter!;
            }
        }

        public ValueTask<WorldBountyOutcome> ActAsync(BountyActionKind action, byte slot = 0) =>
            _world.Bounties.SubmitBountyActionAsync(Connection, action, slot, _tileX, _tileY);

        public void Kill(ushort archetypeId, int dayNumber)
        {
            _world.Players.TryGetByConnection(Connection, out PlayerState? hunter).Should().BeTrue();
            _world.BountyCoordinator.OnMonsterKilledLocked(hunter!, archetypeId, dayNumber);
        }
    }

    [Fact]
    public void StatusDurationWard_OfPlayer_UsesDataDrivenBlindnessWard()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        rules.ItemCatalog.TryGetByCode("soul_lantern", out ItemCatalogEntry? soulLantern).Should().BeTrue();
        soulLantern!.BlindnessWard.Should().BeGreaterThan(0f);

        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(0, new ItemSlot((ushort)soulLantern.Id, 1));
        StatusDurationWard ward = StatusDurationWard.Of(default, inv, 0, rules.Items, hasDungeonWard: false);
        ward.Blindness.Should().BeApproximately(soulLantern.BlindnessWard, 0.0001f);
        ward.ScaleFor(StatusEffectKeys.Blindness).Should().BeApproximately(1f - soulLantern.BlindnessWard, 0.0001f);
    }

    [Fact]
    public async Task WorldDirectory_HomeRecallScroll_ConsumesScrollAndRecallsPostTickWithoutException()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon_home_recall_{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchema(factory).EnsureAsync();

            SqliteAccountStore accounts = new(factory);
            SqliteCharacterStore characters = new(factory);
            SqliteChunkDeltaStore chunkDeltas = new(factory);
            InMemoryBountyStore bountyStore = new();

            Guid accountId = Guid.NewGuid();
            _ = await accounts.TryCreateAsync(new AccountRecord(
                accountId,
                "recalluser",
                "RECALLUSER",
                Bytes32.Zero,
                [1, 2, 3, 4],
                ManualClock.DefaultStart,
                false));

            InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
            inv.SetSlot(0, new ItemSlot(362, 1));
            byte[] blob = InventoryBinaryCodec.Serialize(inv);

            Guid charId = Guid.NewGuid();
            CharacterRecord starter = new(
                charId,
                accountId,
                "RecallHero",
                1,
                new CharacterLook(1, 0, []),
                0f,
                0f,
                100f,
                100f,
                0,
                blob,
                ManualClock.DefaultStart,
                WorldId: "overworld");
            _ = await characters.TryCreateAsync(starter);

            WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
            {
                WorldId = template.WorldId,
                WorldKind = template.WorldKind,
                GeneratorKind = template.GeneratorKind,
                WorldSeed = template.WorldSeed,
                TileSize = template.TileSize,
                Frequency = template.Frequency,
                TickRate = 30,
                ChunkDeltaStore = chunkDeltas,
                CharacterStore = characters,
                BountyStore = bountyStore,
                OutboundSink = new NullOutboundSink(),
                Logger = NullLogger.Instance,
                Time = new ManualClock(),
            });

            await directory.InitializeAllFromStoreAsync();

            const ulong connId = 77UL;
            directory.TryEnterWorld(connId, starter).Status.Should().Be(OpStatus.Ok);
            directory.TryGetPlayerContext(connId, out string initialWorld, out _).Should().BeTrue();
            initialWorld.Should().Be("overworld");

            directory.EnqueueAttackInput(connId, 0UL, Vector2.Zero, 0);
            Action stepAction = directory.StepFixedTick;
            stepAction.Should().NotThrow();

            List<(ushort SlotIndex, ItemSlot Slot)> bagAfter = [];
            directory.TryGetInventorySnapshot(connId, bagAfter).Should().BeTrue();
            bagAfter.Should().NotContain(s => s.SlotIndex == 0 && s.Slot.ItemId == 362);

            string currentWorld = initialWorld;
            await Eventually.UntilAsync(
                () =>
                {
                    _ = directory.TryGetPlayerContext(connId, out currentWorld, out _);
                    return string.Equals(currentWorld, "skyhaven", StringComparison.Ordinal);
                },
                "the player is moved to skyhaven").ConfigureAwait(true);

            currentWorld.Should().Be("skyhaven");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }
}
