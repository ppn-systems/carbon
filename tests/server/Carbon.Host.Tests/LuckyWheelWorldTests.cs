// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Config.Documents.C2S;
using Carbon.Contracts.Config.Documents.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Hosting.Composition.Steps;
using Carbon.Hosting.Configuration;
using Carbon.Host.Tests.ScriptedRun;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.LuckyWheel;
using Carbon.Progression.Actors;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// End-to-end authoritative world tests for the Fortune Teller's Lucky Wheel (ADR-082):
/// <c>1x</c> &amp; <c>10x</c> ticket spins, pre-roll bag capacity guarantee, P2P trade bag freeze refusal,
/// range checks, and Creative Mode free spins.
/// </summary>
public sealed class LuckyWheelWorldTests
{
    private const ulong HeroConn = 91UL;
    private const ulong PartnerConn = 92UL;
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    [Fact]
    public async Task ConfigSync_NeverAdvertisesOrServesLuckyWheelOdds_AndSyncedWheelContainsNoWeights()
    {
        string configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        GameConfigStore store = GameConfigStore.Load(configDir, ContentStep.ServerOnlyDocuments);

        using ConfigManifestChangedEvent manifest = store.CreateManifest();
        manifest.Documents.Select(static d => d.Name).Should().Contain("lucky_wheel");
        manifest.Documents.Select(static d => d.Name).Should().NotContain("lucky_wheel_odds", "server drop-rate weights must never be advertised to clients");

        List<string> leakedChunks = [];
        using FetchConfigDocuments forbiddenReq = new() { ManifestVersion = manifest.ManifestVersion, Names = ["lucky_wheel_odds"] };
        ConfigRequestStatus forbiddenStatus = await store.HandleFetchConfigDocumentsAsync(
            forbiddenReq,
            (chunk, ct) =>
            {
                _ = ct;
                leakedChunks.Add(chunk.Name);
                return ValueTask.CompletedTask;
            },
            CancellationToken.None).ConfigureAwait(true);

        forbiddenStatus.Should().Be(ConfigRequestStatus.UnknownName);
        leakedChunks.Should().BeEmpty();

        StringBuilder wheelPayload = new();
        using FetchConfigDocuments publicReq = new() { ManifestVersion = manifest.ManifestVersion, Names = ["lucky_wheel"] };
        ConfigRequestStatus publicStatus = await store.HandleFetchConfigDocumentsAsync(
            publicReq,
            (chunk, ct) =>
            {
                _ = ct;
                if (!chunk.IsTerminator)
                {
                    _ = wheelPayload.Append(Encoding.UTF8.GetString(chunk.Payload.Span));
                }

                return ValueTask.CompletedTask;
            },
            CancellationToken.None).ConfigureAwait(true);

        publicStatus.Should().Be(ConfigRequestStatus.Ok);
        wheelPayload.ToString().Should().NotContain("weight", "synced lucky_wheel.json must contain zero drop-rate fields");
    }

    [Fact]
    public async Task SubmitLuckyWheelSpinAsync_SingleAndMultiSpin_DeductTicketsAndGrantExactRolledRewards()
    {
        SkyhavenWheelFixture f = new(initialTickets: 15);
        ulong npcNetId = f.FortuneTellerNetworkId;
        npcNetId.Should().NotBe(0UL, "Skyhaven Sanctuary spawns the Fortune Teller at (0, 5)");

        ValueTask<LuckyWheelSpinReceipt> singleTask = f.World.SubmitLuckyWheelSpinAsync(HeroConn, npcNetId, spinCount: 1);
        f.World.StepFixedTick();
        LuckyWheelSpinReceipt single = await singleTask.ConfigureAwait(true);

        single.IsOk.Should().BeTrue();
        single.SpinCount.Should().Be(1);
        single.WedgeIndices.Length.Should().Be(1);
        f.HeroTicketCount().Should().Be(14, "1x spin consumes 1 Lucky Spin Ticket");

        ValueTask<LuckyWheelSpinReceipt> multiTask = f.World.SubmitLuckyWheelSpinAsync(HeroConn, npcNetId, spinCount: 10);
        f.World.StepFixedTick();
        LuckyWheelSpinReceipt multi = await multiTask.ConfigureAwait(true);

        multi.IsOk.Should().BeTrue();
        multi.SpinCount.Should().Be(10);
        multi.WedgeIndices.Length.Should().Be(10);
        f.HeroTicketCount().Should().Be(4, "10x spin consumes 10 Lucky Spin Tickets");

        // Verify wallet + bag reflect the exact 11 rolled wedges.
        LuckyWheelTable table = f.Rules.LuckyWheel;
        long expectedGold = 0L;
        long expectedDiamonds = 0L;
        ReadOnlySpan<byte> allWedges = [single.WedgeIndices.Span[0], .. multi.WedgeIndices.Span];
        foreach (byte wIdx in allWedges)
        {
            LuckyWheelWedge wedge = table.Wedges[wIdx];
            if (wedge.RewardKind == LuckyWheelRewardKind.Gold)
            {
                expectedGold += wedge.Amount;
            }
            else if (wedge.RewardKind == LuckyWheelRewardKind.Diamond)
            {
                expectedDiamonds += wedge.Amount;
            }
            else
            {
                f.HeroItemCount(wedge.ItemId).Should().BeGreaterThanOrEqualTo(wedge.Amount);
            }
        }

        f.World.TryGetPurse(HeroConn, out long gold, out long diamonds).Should().BeTrue();
        gold.Should().Be(expectedGold);
        diamonds.Should().Be(expectedDiamonds);
    }

    [Fact]
    public async Task TrySpinLuckyWheel_InsufficientTickets_RefusesAndSpendsNothing()
    {
        SkyhavenWheelFixture f = new(initialTickets: 3);

        LuckyWheelSpinReceipt refused = await SpinAsync(f.World, HeroConn, f.FortuneTellerNetworkId, spinCount: 10).ConfigureAwait(true);
        refused.Status.Should().Be(OpStatus.Conflict);
        refused.Error.Should().Be(LuckyWheelError.InsufficientTickets);
        refused.WedgeIndices.IsEmpty.Should().BeTrue();
        f.HeroTicketCount().Should().Be(3);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public async Task Spin_MarksTheBagForSaving_OnlyWhenItIsPaid(int tickets, bool marked)
    {
        SkyhavenWheelFixture f = new(initialTickets: tickets);
        f.Hero().IsInventoryDirty = false;

        _ = await SpinAsync(f.World, HeroConn, f.FortuneTellerNetworkId, spinCount: 1).ConfigureAwait(true);

        f.Hero().IsInventoryDirty.Should().Be(marked);
    }

    [Fact]
    public async Task TrySpinLuckyWheel_BagCapacityPreCheck_RefusesWhenFull_AndSucceedsWhenTicketStackFreesNeededSlot()
    {
        // Fill 26 slots with wood_log + 1 slot with 10 tickets = 27 occupied, 9 empty out of 36.
        // Removing all 10 tickets frees that 1 ticket slot -> 9 + 1 = 10 empty slots -> 10x spin fits!
        SkyhavenWheelFixture exactFit = new(initialTickets: 10, occupiedWoodSlots: 26);
        LuckyWheelSpinReceipt ok = await SpinAsync(exactFit.World, exactFit.HeroConnectionId, exactFit.FortuneTellerNetworkId, spinCount: 10).ConfigureAwait(true);
        ok.IsOk.Should().BeTrue("consuming the entire 10-ticket stack frees the 10th bag slot before rolling");
        exactFit.HeroTicketCount().Should().Be(0);

        // With 11 tickets in that slot, removing 10 leaves 1 ticket -> only 9 empty slots < 10 needed: refused before rolling!
        SkyhavenWheelFixture oneShort = new(initialTickets: 11, occupiedWoodSlots: 26);
        LuckyWheelSpinReceipt full = await SpinAsync(oneShort.World, oneShort.HeroConnectionId, oneShort.FortuneTellerNetworkId, spinCount: 10).ConfigureAwait(true);
        full.Status.Should().Be(OpStatus.InventoryFull);
        full.Error.Should().Be(LuckyWheelError.InventoryFull);
        oneShort.HeroTicketCount().Should().Be(11, "refusal before rolling never consumes tickets");
    }

    [Fact]
    public async Task TrySpinLuckyWheel_WhilePlayerTradeIsOpen_RefusesWithBagFrozen()
    {
        SkyhavenWheelFixture f = new(initialTickets: 5, includeTradePartner: true);
        ValueTask<WorldMutationOutcome> reqTask = f.World.PlayerTrade.SubmitTradeRequestAsync(HeroConn, f.PartnerNetworkId);
        f.World.StepFixedTick();
        _ = await reqTask.ConfigureAwait(true);
        ValueTask<WorldMutationOutcome> respTask = f.World.PlayerTrade.SubmitTradeRespondAsync(PartnerConn, f.HeroNetworkId, accept: true);
        f.World.StepFixedTick();
        _ = await respTask.ConfigureAwait(true);

        f.World.IsBagFrozen(HeroConn).Should().BeTrue();
        ValueTask<LuckyWheelSpinReceipt> queued = f.World.SubmitLuckyWheelSpinAsync(HeroConn, f.FortuneTellerNetworkId, spinCount: 1);
        f.World.StepFixedTick();
        LuckyWheelSpinReceipt receipt = await queued.ConfigureAwait(true);
        receipt.Status.Should().Be(OpStatus.Forbidden);
        receipt.Error.Should().Be(LuckyWheelError.BagFrozen);
        f.HeroTicketCount().Should().Be(5);
    }

    [Fact]
    public async Task TrySpinLuckyWheel_OutOfRangeOrCreativeMode_EnforcesDistanceAndFreeCreativeSpins()
    {
        // Spawn hero at tile (0, 12) -> 224 px from Fortune Teller at (0, 5): inside AoI (768 px) so client knows the NPC, but > 175 px reach.
        SkyhavenWheelFixture far = new(initialTickets: 5, spawnTileX: 0, spawnTileY: 12);
        far.FortuneTellerNetworkId.Should().NotBe(0UL);
        LuckyWheelSpinReceipt outOfRange = await SpinAsync(far.World, HeroConn, far.FortuneTellerNetworkId, spinCount: 1).ConfigureAwait(true);
        outOfRange.Status.Should().Be(OpStatus.OutOfRange);
        outOfRange.Error.Should().Be(LuckyWheelError.OutOfRange);

        // Creative Mode near Fortune Teller spins 10x with 0 tickets.
        SkyhavenWheelFixture creative = new(initialTickets: 0, creative: true);
        LuckyWheelSpinReceipt freeSpin = await SpinAsync(creative.World, HeroConn, creative.FortuneTellerNetworkId, spinCount: 10).ConfigureAwait(true);
        freeSpin.IsOk.Should().BeTrue();
        freeSpin.SpinCount.Should().Be(10);
    }

    // What two things wrong at once answer, and that a refused spin changes nothing: the order is player, bag lock, wheel,
    // number of spins, fortune teller, tickets, bag, purse.
    [Fact]
    public async Task Spin_ByAnUnknownOrDeadPlayer_IsForbiddenBeforeEverythingElse()
    {
        SkyhavenWheelFixture f = new(initialTickets: 5, includeTradePartner: true);

        LuckyWheelSpinReceipt unknown = await SpinAsync(f.World, 777UL, f.FortuneTellerNetworkId, spinCount: 3).ConfigureAwait(true);
        AssertRefused(unknown, OpStatus.Forbidden, LuckyWheelError.InvalidRequest);

        await OpenTradeAsync(f).ConfigureAwait(true);
        f.Hero().IsDead = true;
        LuckyWheelSpinReceipt dead = await SpinAsync(f.World, HeroConn, f.FortuneTellerNetworkId, spinCount: 1).ConfigureAwait(true);
        AssertRefused(dead, OpStatus.Forbidden, LuckyWheelError.InvalidRequest);
    }

    [Fact]
    public async Task Spin_WithAFrozenBag_IsRefusedBeforeTheWheelIsAsked()
    {
        SkyhavenWheelFixture f = new(initialTickets: 5, includeTradePartner: true, economy: false);
        await OpenTradeAsync(f).ConfigureAwait(true);

        LuckyWheelSpinReceipt receipt = await SpinAsync(f.World, HeroConn, 0UL, spinCount: 3).ConfigureAwait(true);

        AssertRefused(receipt, OpStatus.Forbidden, LuckyWheelError.BagFrozen);
    }

    [Fact]
    public async Task Spin_InAWorldWithoutOdds_IsNotConfiguredBeforeTheRequestIsRead()
    {
        SkyhavenWheelFixture f = new(initialTickets: 5, economy: false);

        LuckyWheelSpinReceipt receipt = await SpinAsync(f.World, HeroConn, 0UL, spinCount: 3).ConfigureAwait(true);

        AssertRefused(receipt, OpStatus.NotFound, LuckyWheelError.NotConfigured);
        f.HeroTicketCount().Should().Be(5);
    }

    [Fact]
    public async Task Spin_OfAnUnsupportedCount_IsInvalidBeforeTheFortuneTellerIsLookedFor()
    {
        SkyhavenWheelFixture far = new(initialTickets: 5, spawnTileY: 12);

        LuckyWheelSpinReceipt receipt = await SpinAsync(far.World, HeroConn, far.FortuneTellerNetworkId, spinCount: 3).ConfigureAwait(true);

        AssertRefused(receipt, OpStatus.Invalid, LuckyWheelError.InvalidRequest);
    }

    [Fact]
    public async Task Spin_AtSomebodyWhoHasNoWheel_IsInvalid()
    {
        SkyhavenWheelFixture f = new(initialTickets: 5);
        ulong other = WorldProbe.Actors(f.World)
            .First(a => a.Value.Kind == EntityKind.Npc && a.Value.ArchetypeId != WorldActorCatalog.FortuneTeller).Key;

        AssertRefused(await SpinAsync(f.World, HeroConn, 0UL, spinCount: 1).ConfigureAwait(true), OpStatus.Invalid, LuckyWheelError.InvalidRequest);
        AssertRefused(await SpinAsync(f.World, HeroConn, other, spinCount: 1).ConfigureAwait(true), OpStatus.Invalid, LuckyWheelError.InvalidRequest);
        f.HeroTicketCount().Should().Be(5);
    }

    [Fact]
    public async Task Spin_AtAFortuneTellerWithNobodyStanding_IsNotFound()
    {
        const ulong Ghost = 987_654UL;
        SkyhavenWheelFixture f = new(initialTickets: 5);
        Dictionary<ulong, NpcActorProfile> actors = WorldProbe.Actors(f.World);
        actors[Ghost] = actors[f.FortuneTellerNetworkId];

        LuckyWheelSpinReceipt receipt = await SpinAsync(f.World, HeroConn, Ghost, spinCount: 1).ConfigureAwait(true);

        AssertRefused(receipt, OpStatus.NotFound, LuckyWheelError.OutOfRange);
    }

    [Fact]
    public async Task Spin_TooFarAndWithoutTickets_IsOutOfRange()
    {
        SkyhavenWheelFixture far = new(initialTickets: 0, spawnTileY: 12);

        LuckyWheelSpinReceipt receipt = await SpinAsync(far.World, HeroConn, far.FortuneTellerNetworkId, spinCount: 1).ConfigureAwait(true);

        AssertRefused(receipt, OpStatus.OutOfRange, LuckyWheelError.OutOfRange);
    }

    [Fact]
    public async Task Spin_WithoutTicketsAndWithAFullBag_MissesTheTickets()
    {
        SkyhavenWheelFixture f = new(initialTickets: 0, occupiedWoodSlots: PlayerInventoryLayout.BagLimit);

        LuckyWheelSpinReceipt receipt = await SpinAsync(f.World, HeroConn, f.FortuneTellerNetworkId, spinCount: 1).ConfigureAwait(true);

        AssertRefused(receipt, OpStatus.Conflict, LuckyWheelError.InsufficientTickets);
    }

    [Fact]
    public async Task Spin_WithAFullBagAndAFullPurse_AnswersTheBag()
    {
        SkyhavenWheelFixture f = new(initialTickets: 11, occupiedWoodSlots: PlayerInventoryLayout.BagLimit - 1);
        f.FillPurse(CurrencyKind.Gold, roomLeft: 0L);

        LuckyWheelSpinReceipt receipt = await SpinAsync(f.World, HeroConn, f.FortuneTellerNetworkId, spinCount: 10).ConfigureAwait(true);

        AssertRefused(receipt, OpStatus.InventoryFull, LuckyWheelError.InventoryFull);
        f.HeroTicketCount().Should().Be(11);
    }

    [Theory]
    [InlineData(CurrencyKind.Gold)]
    [InlineData(CurrencyKind.Diamond)]
    public async Task Spin_WithoutRoomForTheLargestPrize_ReachesTheWalletCap(CurrencyKind currency)
    {
        SkyhavenWheelFixture f = new(initialTickets: 5);
        LuckyWheelTable table = f.Rules.LuckyWheel;
        long largest = currency == CurrencyKind.Gold ? table.MaxGoldPerSpin : table.MaxDiamondsPerSpin;
        f.FillPurse(currency, roomLeft: largest - 1L);
        long before = f.Hero().Wallet.GetBalance(currency);

        LuckyWheelSpinReceipt receipt = await SpinAsync(f.World, HeroConn, f.FortuneTellerNetworkId, spinCount: 1).ConfigureAwait(true);

        AssertRefused(receipt, OpStatus.Conflict, LuckyWheelError.WalletCapReached);
        f.HeroTicketCount().Should().Be(5);
        f.Hero().Wallet.GetBalance(currency).Should().Be(before);
    }

    [Fact]
    public async Task Spin_BeyondTheWaitingLimit_IsRateLimitedAtOnce_AndTheOthersAreServed()
    {
        SkyhavenWheelFixture f = new(initialTickets: 40);
        List<Task<LuckyWheelSpinReceipt>> waiting = [];
        for (int i = 0; i < 16; i++)
        {
            waiting.Add(f.World.SubmitLuckyWheelSpinAsync(HeroConn, f.FortuneTellerNetworkId, spinCount: 1).AsTask());
        }

        ValueTask<LuckyWheelSpinReceipt> tooMany = f.World.SubmitLuckyWheelSpinAsync(HeroConn, f.FortuneTellerNetworkId, spinCount: 1);
        tooMany.IsCompleted.Should().BeTrue();
        AssertRefused(await tooMany.ConfigureAwait(true), OpStatus.RateLimited, LuckyWheelError.InvalidRequest);

        f.World.StepFixedTick();
        foreach (Task<LuckyWheelSpinReceipt> spin in waiting)
        {
            (await spin.ConfigureAwait(true)).IsOk.Should().BeTrue();
        }

        ValueTask<LuckyWheelSpinReceipt> after = f.World.SubmitLuckyWheelSpinAsync(HeroConn, f.FortuneTellerNetworkId, spinCount: 1);
        after.IsCompleted.Should().BeFalse("a served spin gives its place back");
        f.World.StepFixedTick();
        (await after.ConfigureAwait(true)).IsOk.Should().BeTrue();
    }

    [Fact]
    public async Task Spin_StillWaitingAtShutdown_IsAnsweredWithAConflict()
    {
        SkyhavenWheelFixture f = new(initialTickets: 5);
        ValueTask<LuckyWheelSpinReceipt> waiting = f.World.SubmitLuckyWheelSpinAsync(HeroConn, f.FortuneTellerNetworkId, spinCount: 1);

        f.World.FailPendingCommands();

        AssertRefused(await waiting.ConfigureAwait(true), OpStatus.Conflict, LuckyWheelError.InvalidRequest);
    }

    [Fact]
    public async Task Spins_WithAFixedKeyAndNonce_DrawFixedWedges_AndTellBagAndPurse()
    {
        SkyhavenWheelFixture f = new(initialTickets: 30);
        List<byte> drawn = [];
        f.Sink.SlotChanges.Clear();

        for (int i = 0; i < 3; i++)
        {
            LuckyWheelSpinReceipt spin = await SpinAsync(f.World, HeroConn, f.FortuneTellerNetworkId, spinCount: 10).ConfigureAwait(true);
            drawn.AddRange(spin.WedgeIndices.ToArray());
        }

        drawn.Should().Equal(9, 7, 0, 10, 8, 10, 1, 2, 9, 0, 3, 10, 7, 7, 15, 14, 1, 1, 0, 0, 0, 1, 12, 8, 6, 1, 1, 6, 2, 3);
        f.Sink.SlotChanges.Select(c => $"{c.SlotIndex}:{c.ItemId}x{c.Quantity}").Should().Equal(
            "0:369x20", "1:206x4", "2:263x2", "3:161x8", "4:261x2", "5:264x2", "6:359x2",
            "0:369x10", "2:263x6", "3:161x16", "4:261x3", "7:205x2", "8:262x1", "9:253x3",
            "0:109x6", "3:161x20", "5:264x4", "6:359x4", "7:205x4");
        f.Sink.WalletSyncs.Select(w => (w.Gold, w.Diamonds, w.Sequence)).Should().Equal(
            (0L, 0L, 0UL), (1000L, 0L, 1UL), (3000L, 0L, 2UL), (6000L, 30L, 4UL));
        f.HeroTicketCount().Should().Be(0);
    }

    [Fact]
    public async Task Spin_ThatIsRefused_DoesNotStepTheNonce()
    {
        SkyhavenWheelFixture plain = new(initialTickets: 30, includeTradePartner: true);
        SkyhavenWheelFixture refusedFirst = new(initialTickets: 30, includeTradePartner: true);

        LuckyWheelSpinReceipt expected = await SpinAsync(plain.World, HeroConn, plain.FortuneTellerNetworkId, spinCount: 10).ConfigureAwait(true);
        // The partner stands at the fortune teller without a ticket: refused at the payment, where the draw is.
        ValueTask<LuckyWheelSpinReceipt> refused =
            refusedFirst.World.SubmitLuckyWheelSpinAsync(PartnerConn, refusedFirst.FortuneTellerNetworkId, spinCount: 1);
        LuckyWheelSpinReceipt actual = await SpinAsync(refusedFirst.World, HeroConn, refusedFirst.FortuneTellerNetworkId, spinCount: 10).ConfigureAwait(true);

        (await refused.ConfigureAwait(true)).Error.Should().Be(LuckyWheelError.InsufficientTickets);
        actual.WedgeIndices.ToArray().Should().Equal(expected.WedgeIndices.ToArray());
    }

    private static void AssertRefused(LuckyWheelSpinReceipt receipt, OpStatus status, LuckyWheelError error)
    {
        (receipt.Status, receipt.Error).Should().Be((status, error));
        receipt.WedgeIndices.IsEmpty.Should().BeTrue();
    }

    private static async Task OpenTradeAsync(SkyhavenWheelFixture f)
    {
        ValueTask<WorldMutationOutcome> request = f.World.PlayerTrade.SubmitTradeRequestAsync(HeroConn, f.PartnerNetworkId);
        f.World.StepFixedTick();
        _ = await request.ConfigureAwait(true);
        ValueTask<WorldMutationOutcome> response = f.World.PlayerTrade.SubmitTradeRespondAsync(PartnerConn, f.HeroNetworkId, accept: true);
        f.World.StepFixedTick();
        _ = await response.ConfigureAwait(true);
        f.World.IsBagFrozen(HeroConn).Should().BeTrue();
    }

    // A spin runs on the tick, like every request of a player (ADR-017).
    private static async Task<LuckyWheelSpinReceipt> SpinAsync(AuthoritativeWorld world, ulong connectionId, ulong npcNetworkId, byte spinCount)
    {
        ValueTask<LuckyWheelSpinReceipt> spin = world.SubmitLuckyWheelSpinAsync(connectionId, npcNetworkId, spinCount);
        world.StepFixedTick();
        return await spin.ConfigureAwait(true);
    }

    private sealed class SkyhavenWheelFixture
    {
        private readonly Guid _heroId = Guid.NewGuid();
        private readonly uint _ticketId;

        public SkyhavenWheelFixture(
            int initialTickets,
            int occupiedWoodSlots = 0,
            bool includeTradePartner = false,
            int spawnTileX = 0,
            int spawnTileY = 2,
            bool creative = false,
            bool economy = true)
        {
            this.Rules = s_economy.ItemRules;
            _ticketId = this.Rules.LuckyWheel.TicketItemId;
            uint woodId = this.Rules.ItemCatalog.ResolveId("wood_log");

            this.Sink = new RecordingOutboundSink();
            ISingleplayerCheatsOverride? cheats = null;
            if (creative)
            {
                cheats = Substitute.For<ISingleplayerCheatsOverride>();
                cheats.IsOwner(Arg.Any<ulong>()).Returns(true);
                cheats.IsSingleplayerAllowCheatsEnabled.Returns(true);
            }

            this.World = TestWorld.Create(this.Sink, d => d with
            {
                WorldSeed = 0UL,
                WorldId = "skyhaven",
                WorldKind = WorldKind.TownHub,
                GeneratorKind = "skyhaven",
                Economy = economy ? s_economy : null,
                Entropy = TestGameplayEntropy.Create(2026082UL),
                SingleplayerMode = creative,
                SingleplayerDefaultGameMode = creative ? GameMode.Creative : GameMode.Survival,
                SingleplayerCheatsOverride = cheats,
            });

            InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
            int slotCursor = 0;
            for (int i = 0; i < occupiedWoodSlots && slotCursor < PlayerInventoryLayout.BagLimit; i++)
            {
                inv.SetSlot(slotCursor++, new ItemSlot(woodId, 1));
            }

            if (initialTickets > 0 && slotCursor < PlayerInventoryLayout.BagLimit)
            {
                inv.SetSlot(slotCursor, new ItemSlot(_ticketId, initialTickets));
            }

            float posX = (spawnTileX + 0.5f) * 32f;
            float posY = (spawnTileY + 0.5f) * 32f;
            CharacterRecord hero = new(
                _heroId,
                Guid.NewGuid(),
                "Spinner",
                Power: 500UL,
                Look: default,
                PositionX: posX,
                PositionY: posY,
                CurrentHealth: 100f,
                MaxHealth: 100f,
                SelectedHotbarSlot: 0,
                InventoryBlob: InventoryBinaryCodec.Serialize(inv),
                UpdatedAtUtc: ManualClock.DefaultStart,
                Flags: creative
                    ? CharacterTraits.StarterLoadoutGranted | CharacterTraits.CreativeMode
                    : CharacterTraits.StarterLoadoutGranted,
                WorldId: "skyhaven");

            EnterWorldOutcome entered = this.World.TryEnterWorld(HeroConn, hero);
            entered.Status.Should().Be(OpStatus.Ok);
            this.HeroNetworkId = entered.PlayerNetworkId;

            if (includeTradePartner)
            {
                CharacterRecord partner = new(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    "Partner",
                    Power: 500UL,
                    Look: default,
                    PositionX: posX + 16f,
                    PositionY: posY,
                    CurrentHealth: 100f,
                    MaxHealth: 100f,
                    SelectedHotbarSlot: 0,
                    InventoryBlob: InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)),
                    UpdatedAtUtc: ManualClock.DefaultStart,
                    WorldId: "skyhaven");
                EnterWorldOutcome pEntered = this.World.TryEnterWorld(PartnerConn, partner);
                pEntered.Status.Should().Be(OpStatus.Ok);
                this.PartnerNetworkId = pEntered.PlayerNetworkId;
            }

            this.World.StepFixedTick();
            for (int i = 0; i < this.Sink.Spawns.Count; i++)
            {
                if (this.Sink.Spawns[i].Snapshot.Kind == EntityKind.Npc &&
                    this.Sink.Spawns[i].Snapshot.ArchetypeId == WorldActorCatalog.FortuneTeller)
                {
                    this.FortuneTellerNetworkId = this.Sink.Spawns[i].Snapshot.NetworkId;
                    break;
                }
            }
        }

        public ulong HeroConnectionId => HeroConn;

        public PlayerState Hero() => ScriptStage.State(this.World, HeroConn);

        public void FillPurse(CurrencyKind currency, long roomLeft)
        {
            Wallet purse = this.Hero().Wallet;
            long cap = currency == CurrencyKind.Gold ? s_economy.Config.Currencies.GoldCap : s_economy.Config.Currencies.DiamondCap;
            long amount = cap - purse.GetBalance(currency) - roomLeft;
            purse.TryCredit(currency, amount, CurrencyReason.LuckyWheel).IsOk.Should().BeTrue();
        }

        public ItemRules Rules { get; }

        public AuthoritativeWorld World { get; }

        public RecordingOutboundSink Sink { get; }

        public ulong HeroNetworkId { get; }

        public ulong PartnerNetworkId { get; }

        public ulong FortuneTellerNetworkId { get; }

        public int HeroTicketCount() => this.HeroItemCount(_ticketId);

        public int HeroItemCount(uint itemId)
        {
            this.World.TryGetPendingCharacterSnapshot(_heroId, out CharacterRecord? saved).Should().BeTrue();
            InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
            InventoryBinaryCodec.TryDeserializeInto(saved!.InventoryBlob, inv).Should().BeTrue();
            return inv.CountItem(itemId);
        }
    }
}
