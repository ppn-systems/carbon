// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Maps.Travel;
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World;
using Carbon.Application.World.FastTravel;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Xunit;
using Carbon.Testing;
using Carbon.Economy.Bounties;

namespace Carbon.Host.Tests;

public sealed class BountyAndWaystoneTests
{
    private sealed class FakeWaystoneWorld(
        string id,
        (int TileX, int TileY)? bed,
        IReadOnlyList<(int TileX, int TileY)> waystones) : IWaystoneWorldEndpoint
    {
        public string Id => id;

        public bool IsHomeBed(ulong ownerId, int tileX, int tileY) => bed == (tileX, tileY);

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
        BountyBoardFixture board = new();
        BountyTierSpec woodSpec = BountyTierCatalog.ForSlot(0);

        // Query while Available: all 8 tiers must mask TargetId and RequiredCount to 0.
        WorldBountyOutcome initial = await board.ActAsync(WorldAsks.Bounty.Query);
        initial.DailyTurnsUsed.Should().Be(0);
        initial.Entries.Should().HaveCount(8);
        foreach (BountyContractEntry entry in initial.Entries)
        {
            entry.State.Should().Be(BountySlotState.Available);
            entry.TargetId.Should().Be(0);
            entry.RequiredCount.Should().Be(0);
        }

        // Accepting slot 0 (Wood) unseals its randomized monster and count within Wood range, consuming turn 1.
        WorldBountyOutcome accepted = await board.ActAsync(WorldAsks.Bounty.Accept, 0);
        accepted.Status.Should().Be(OpStatus.Ok);
        accepted.Entries[0].State.Should().Be(BountySlotState.Accepted);
        accepted.Entries[0].TargetId.Should().NotBe(0);
        accepted.Entries[0].RequiredCount.Should().BeInRange(woodSpec.MinCount, woodSpec.MaxCount);

        // Attempting to accept a second contract (slot 1) while slot 0 is active is refused.
        (await board.ActAsync(WorldAsks.Bounty.Accept, 1)).Status.Should().Be(OpStatus.Conflict);

        // Every kill of the unsealed target counts; the last completes slot 0, still blocking slot 1 until claimed.
        ushort targetId = accepted.Entries[0].TargetId;
        ushort reqCount = accepted.Entries[0].RequiredCount;
        for (int i = 1; i <= reqCount; i++)
        {
            board.Kill(targetId);
            BountyContractEntry after = (await board.ActAsync(WorldAsks.Bounty.Query)).Entries[0];
            after.CurrentCount.Should().Be((ushort)i);
            after.State.Should().Be(i < reqCount ? BountySlotState.Accepted : BountySlotState.Completed);
        }

        (await board.ActAsync(WorldAsks.Bounty.Accept, 1)).Status.Should().Be(OpStatus.Conflict);

        WorldBountyOutcome claimed = await board.ActAsync(WorldAsks.Bounty.Claim, 0);
        claimed.Status.Should().Be(OpStatus.Ok);
        claimed.Entries[0].State.Should().Be(BountySlotState.Available, "claimed slot resets to Available so any rank can be repeated");
        AssertExclusiveMysteryReward(woodSpec, board.Service.GetCharacterContracts(board.HeroId, accepted.DayNumber, turnNumber: 1)[0]);

        // Slot 0 can be accepted again (turn 2), and abandoning consumes the turn without refunding it.
        (await board.ActAsync(WorldAsks.Bounty.Accept, 0)).Status.Should().Be(OpStatus.Ok);
        (await board.ActAsync(WorldAsks.Bounty.Abandon, 0)).Status.Should().Be(OpStatus.Ok);

        // Consume remaining turns (turns 3..10) via accept + abandon; 11th accept must be rejected.
        for (int turn = 3; turn <= BountyDay.MaxTurns; turn++)
        {
            byte slot = (byte)(turn % BountyDay.SlotCount);
            (await board.ActAsync(WorldAsks.Bounty.Accept, slot)).Status.Should().Be(OpStatus.Ok);
            (await board.ActAsync(WorldAsks.Bounty.Abandon, slot)).Status.Should().Be(OpStatus.Ok);
        }

        (await board.ActAsync(WorldAsks.Bounty.Query)).DailyTurnsUsed.Should().Be(BountyDay.MaxTurns);
        (await board.ActAsync(WorldAsks.Bounty.Accept, 0)).Status.Should().Be(OpStatus.Conflict);
    }

    [Fact]
    public async Task BountyGold_OfALowStageHero_IsCappedPerStage_OnTheBoardAndAtTheClaim()
    {
        GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
        BountyBoardFixture board = new(economy: economy);
        long cap = economy.Config.Bounty.GetGoldCap(1);
        BountyTierSpec spec = BountyTierCatalog.ForSlot(0);
        cap.Should().BeLessThan(spec.MinGold, "the case must cap the roll");

        WorldBountyOutcome initial = await board.ActAsync(WorldAsks.Bounty.Query);
        initial.Entries[0].RewardGold.Should().Be((int)cap);

        int turn = 1;
        while (board.Service.GetCharacterContracts(board.HeroId, initial.DayNumber, turn)[0].RewardGold == 0)
        {
            (await board.ActAsync(WorldAsks.Bounty.Accept, 0)).Status.Should().Be(OpStatus.Ok);
            (await board.ActAsync(WorldAsks.Bounty.Abandon, 0)).Status.Should().Be(OpStatus.Ok);
            turn++;
        }

        BountyContractEntry accepted = (await board.ActAsync(WorldAsks.Bounty.Accept, 0)).Entries[0];
        for (int i = 0; i < accepted.RequiredCount; i++)
        {
            board.Kill(accepted.TargetId);
        }

        long before = board.Hero.Wallet.Gold;
        (await board.ActAsync(WorldAsks.Bounty.Claim, 0)).Status.Should().Be(OpStatus.Ok);

        (board.Hero.Wallet.Gold - before).Should().Be(cap);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(34, false)]
    [InlineData(35, true)]
    public async Task BountyTickets_AreGatedByMinTicketStage(int stage, bool expectsTicket)
    {
        GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
        BountyBoardFixture board = new(economy: economy);
        board.Hero.Power = board.World.Progression.StagePower.GetStagePowerThreshold(stage);

        BountyContractTemplate ticketContract = board.Service.GetCharacterContracts(board.HeroId, 1, turnNumber: 1)[0];
        ticketContract.RewardItemId.Should().Be(369, "slot 0 of the fixture hero on day 1 rolls a ticket");

        BountyContractEntry accepted = (await board.ActAsync(WorldAsks.Bounty.Accept, 0)).Entries[0];
        for (int i = 0; i < accepted.RequiredCount; i++)
        {
            board.Kill(accepted.TargetId);
        }

        long goldBefore = board.Hero.Wallet.Gold;
        (await board.ActAsync(WorldAsks.Bounty.Claim, 0)).Status.Should().Be(OpStatus.Ok);

        int tickets = System.Linq.Enumerable.Sum(board.Hero.Inventory.Slots.ToArray(), s => s.ItemId == 369U ? s.Quantity : 0);
        long goldPaid = board.Hero.Wallet.Gold - goldBefore;
        (_, _, string[] noticeArgs) = board.Sink.SystemNotices.Should().ContainSingle(n => n.Kind == Carbon.Contracts.Social.Notices.SystemNoticeKind.BountyClaimed).Subject;

        if (expectsTicket)
        {
            tickets.Should().Be(ticketContract.RewardItemCount);
            goldPaid.Should().Be(0);
            noticeArgs.Should().Equal(["ticket", ticketContract.RewardItemCount.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
        }
        else
        {
            long expectedGold = Math.Min(ticketContract.TicketFallbackGold, economy.Config.Bounty.GetGoldCap(stage));
            tickets.Should().Be(0);
            goldPaid.Should().Be(expectedGold);
            noticeArgs.Should().Equal(["gold", expectedGold.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
        }
    }

    [Fact]
    public async Task BountyGold_OfAnOpenSlot_IsTheMostItsRankPays()
    {
        WorldBountyOutcome outcome = await new BountyBoardFixture().ActAsync(WorldAsks.Bounty.Query);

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

        WaystoneTravelService.TryResolveHomeRecall(worlds, 1UL, default, "skyhaven", (10, 10), out WaystoneDestination home).Should().BeTrue();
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

        WaystoneTravelService.CollectDestinations(worlds, 1UL, default, "skyhaven", (10, 11), destinations);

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
        BountyBoardFixture board = new(fullBag: true);
        BountyContractEntry accepted = (await board.ActAsync(WorldAsks.Bounty.Accept, 0)).Entries[0];
        int day = (await board.ActAsync(WorldAsks.Bounty.Query)).DayNumber;
        for (int i = 0; i < accepted.RequiredCount; i++)
        {
            board.Kill(accepted.TargetId);
        }

        (await board.ActAsync(WorldAsks.Bounty.Claim, 0)).Status.Should().Be(OpStatus.Ok);

        board.Loot.Count.Should().BePositive("the first contract of this hero pays a ticket");
        board.Loot.Entries.Should().OnlyContain(e => e.OwnerCharacterId == board.HeroId && e.ProtectedUntilTick > 0UL);
        board.Hero.Inventory.Slots[PlayerInventoryLayout.BagLimit..].ToArray().Should().OnlyContain(s => s.IsEmpty);
    }

    [Theory]
    [InlineData("free", "Ok slots[0:369x1] gold 0 diamonds 0 wallet 0 bag marked ground 0")]
    [InlineData("one", "Ok slots[35:369x1] gold 0 diamonds 0 wallet 0 bag marked ground 0")]
    [InlineData("full", "Ok slots[] gold 0 diamonds 0 wallet 0 bag marked ground 1")]
    [InlineData("cap", "Ok slots[0:369x1] gold 0 diamonds 0 wallet 0 bag marked ground 0")]
    [InlineData("locked", "Conflict slots[] gold 0 diamonds 0 wallet 0 bag unmarked ground 0")]
    public async Task Claim_Table(string bag, string expected)
    {
        BountyBoardFixture board = new();
        BountyContractEntry accepted = (await board.ActAsync(WorldAsks.Bounty.Accept, 0)).Entries[0];
        for (int i = 0; i < accepted.RequiredCount; i++)
        {
            board.Kill(accepted.TargetId);
        }

        await board.ActAsync(WorldAsks.Bounty.Query);
        if (bag == "locked")
        {
            PaymentPicture.Lock(board.World, board.Hero);
        }
        else if (bag == "cap")
        {
            PaymentPicture.FillPurse(board.Hero);
        }
        else if (bag != "free")
        {
            PaymentPicture.LeaveFree(board.Hero, bag == "one" ? 1 : 0);
        }

        PaymentPicture picture = PaymentPicture.Take(board.Hero, board.Sink);

        OpStatus status = (await board.ActAsync(WorldAsks.Bounty.Claim, 0)).Status;
        board.Step();

        $"{status} {picture.Read()} ground {board.Loot.Count}".Should().Be(expected);
    }

    // The second contract of the board pays money and no ticket.
    [Theory]
    [InlineData("free", "Ok slots[] gold 138 diamonds 0 wallet 1 bag marked ground 0")]
    [InlineData("cap", "Conflict slots[] gold 0 diamonds 0 wallet 0 bag unmarked ground 0")]
    public async Task ClaimOfMoney_Table(string purse, string expected)
    {
        BountyBoardFixture board = new();
        BountyContractEntry accepted = (await board.ActAsync(WorldAsks.Bounty.Accept, 1)).Entries[1];
        for (int i = 0; i < accepted.RequiredCount; i++)
        {
            board.Kill(accepted.TargetId);
        }

        await board.ActAsync(WorldAsks.Bounty.Query);
        if (purse == "cap")
        {
            PaymentPicture.FillPurse(board.Hero);
        }

        PaymentPicture picture = PaymentPicture.Take(board.Hero, board.Sink);

        OpStatus status = (await board.ActAsync(WorldAsks.Bounty.Claim, 1)).Status;
        board.Step();

        $"{status} {picture.Read()} ground {board.Loot.Count}".Should().Be(expected);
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
        BountyBoardFixture board = new();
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

        (await board.ActAsync(WorldAsks.Bounty.Accept, 2)).Status.Should().Be(OpStatus.Ok);

        WorldBountyOutcome abandoned = await board.ActAsync(WorldAsks.Bounty.Abandon, 2);
        abandoned.Status.Should().Be(OpStatus.Ok);
        abandoned.Entries[2].State.Should().Be(BountySlotState.Available);
        abandoned.Entries[2].TargetId.Should().Be(0);

        WorldBountyOutcome other = await board.ActAsync(WorldAsks.Bounty.Accept, 3);
        other.Status.Should().Be(OpStatus.Ok);
        other.Entries[3].State.Should().Be(BountySlotState.Accepted);
        other.Entries[3].TargetId.Should().NotBe(0);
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
            await new DatabaseSchema(factory).EnsureAsync();

            SqlAccountStore accounts = new(new SqliteDatabase(factory));
            SqlCharacterStore characters = new(new SqliteDatabase(factory));
            SqlChunkDeltaStore chunkDeltas = new(new SqliteDatabase(factory));
            InMemoryBountyStore bountyStore = new();

            Guid accountId = Guid.NewGuid();
            _ = await accounts.TryCreateAsync(new AccountRecord(
                accountId,
                "recalluser",
                "RECALLUSER",
                new PasswordVerifier(string.Empty),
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

            WorldDirectory directory = new(WorldTemplateCatalog.LoadEmbedded(), template => (TestWorld.Dependencies(template, new TestSinks()) with
            {
                ChunkDeltaStore = chunkDeltas,
                CharacterStore = characters,
                WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: chunkDeltas),
            }).WithBounties(bountyStore));

            await directory.InitializeAllFromStoreAsync();

            const ulong connId = 77UL;
            directory.TryEnterWorld(connId, starter).Status.Should().Be(OpStatus.Ok);
            directory.Operator.TryGetPlayerContext(connId, out string initialWorld, out _).Should().BeTrue();
            initialWorld.Should().Be("overworld");

            directory.EnqueueAttackInput(connId, 0UL, Vector2.Zero, 0);
            Action stepAction = directory.StepFixedTick;
            stepAction.Should().NotThrow();
            for (int tick = 0; tick < JourneySteps.LongestTicks; tick++)
            {
                directory.StepFixedTick();
            }

            List<(ushort SlotIndex, ItemSlot Slot)> bagAfter = [];
            directory.TryGetInventorySnapshot(connId, bagAfter).Should().BeTrue();
            bagAfter.Should().NotContain(s => s.SlotIndex == 0 && s.Slot.ItemId == 362);

            string currentWorld = initialWorld;
            await Eventually.UntilAsync(
                () =>
                {
                    _ = directory.Operator.TryGetPlayerContext(connId, out currentWorld, out _);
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
