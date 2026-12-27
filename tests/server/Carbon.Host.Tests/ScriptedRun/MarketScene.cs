// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Application.Auction;
using Carbon.Application.Chat;
using Carbon.Application.Mail;
using Carbon.Application.Social;
using Carbon.Application.World;
using Carbon.Application.World.PlayerTrade;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.Guilds;
using Carbon.Economy;
using Carbon.Economy.Auction;
using Carbon.Economy.Trading;
using Carbon.Economy.Vault;
using Carbon.Host.Tests.Fakes;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Progression.Actors;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// Buying, selling and keeping: a village trader, the auction house, mail, a guild vault and trades between two players,
/// all over one real database.
/// </summary>
internal sealed partial class MarketScene(TranscriptSink text, ManualClock clock, GameEconomy economy)
{
    private readonly ScriptCast _cast = new(clock, economy, scene: 1);
    private readonly ServiceTranscriptSink _services = new(text);
    private ScriptNotices? _notices;

    public async Task PlayAsync(ICollection<string> marks)
    {
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(false);
        WorldDirectory directory = TestWorld.CreateDirectory(text, d => d with
        {
            RiftStore = new InMemoryRiftStore(),
            ChunkDeltaStore = stores.ChunkDeltas,
            CharacterStore = stores.Characters,
            FarmPlots = stores.FarmPlots,
            WorldRows = stores.WorldRows,
            TraderStock = stores.TraderStocks,
            Economy = economy,
            Entropy = TestGameplayEntropy.Create(161UL),
            Time = clock,
        });
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(false);
        _notices = new ScriptNotices(_services);
        directory.Shared.Notices.Set(_notices);
        ScriptStage stage = new(clock, directory.StepFixedTick, () => directory.Worlds.Any(WorldProbe.HasWaitingWork), _services.Flush);

        await this.VisitTraderAsync(directory, stores, stage).ConfigureAwait(false);
        await this.AuctionAsync(directory, stores, stage).ConfigureAwait(false);
        await this.MailAsync(directory, stores, stage).ConfigureAwait(false);
        await this.VaultAsync(directory, stores, stage).ConfigureAwait(false);
        await this.TradeAsync(directory, stores, stage).ConfigureAwait(false);

        await directory.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        foreach (string mark in (string[])
            [
                "SendOpenTraderReply", "trader Buy Ok", "trader Sell Ok", "SendAuctionOutcomeReply 1101 Create Ok", "SendAuctionOutcomeReply 1102 Buy Ok",
                "SendAuctionOutcomeReply 1101 Claim Ok", "SendAuctionOutcomeReply 1101 Cancel Ok", "SendMailNoticeEvent 1201 Send Ok",
                "SendMailNoticeEvent 1202 Claim Ok", "SendMailNoticeEvent 1202 Delete Ok", "Result=Ok;Action=Deposit", "Result=Ok;Action=Withdraw",
                "Result=Ok;Action=Donate", "SendGuildVaultLogChangedEvent", "Phase=Closed;Result=Completed", "Phase=Closed;Result=OfferChanged", "Result=NoSpace",
                "offered 1402 TradeInvite",
            ])
        {
            marks.Add(mark);
        }
    }

    // The tile in front of the market stall of the river village nearest the origin, beside its merchant.
    private static (int X, int Y) StallFrontTile()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        for (int ring = 0; ring < 6; ring++)
        {
            for (int sy = -ring; sy <= ring; sy++)
            {
                for (int sx = -ring; sx <= ring; sx++)
                {
                    if (generator.Landmarks.GetSite(sx, sy).Type != PointOfInterestKind.RiverVillage)
                    {
                        continue;
                    }

                    foreach (VillagePlot plot in generator.Landmarks.GetLayout(sx, sy).Plots)
                    {
                        if (plot.Role == VillageBuildingRole.Stall)
                        {
                            return VillageBlueprint.FrontTile(plot);
                        }
                    }
                }
            }
        }

        throw new InvalidOperationException("No river village with a stall near the origin.");
    }

    [GeneratedRegex(@";Epoch=(?<epoch>\d+);.*?;ItemIds=\[(?<items>[\d,]*)\];UnitPrices=\[(?<prices>[\d,]*)\];")]
    private static partial Regex StockPattern();

    [GeneratedRegex(@";Result=(?<result>\w+);")]
    private static partial Regex ResultPattern();

    private static int[] Numbers(Group list) =>
        [.. list.Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(n => int.Parse(n, CultureInfo.InvariantCulture))];

    // Accounts and characters are rows of their own: the auction house and the mail keep them apart.
    private async Task<CharacterRecord> JoinAsync(
        WorldDirectory directory, PersistenceStores stores, ScriptStage stage, ulong connection, string name, string worldId, Vector2 at,
        long gold, params (int Slot, ItemSlot Item)[] bag)
    {
        CharacterRecord record = _cast.Character(name, worldId, at, gold, bag);
        (await stores.Accounts.TryCreateAsync(new AccountRecord(record.AccountId, name, name, new PasswordVerifier(string.Empty), clock.Now, false))
            .ConfigureAwait(false)).Should().BeTrue();
        (await stores.Characters.TryCreateAsync(record).ConfigureAwait(false)).Should().BeTrue();
        text.Note("enter", directory.TryEnterWorld(connection, record));
        stage.Step(4);
        return record;
    }

    private void NoteBag(WorldDirectory directory, ulong connection)
    {
        List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
        text.Note("bag", connection, directory.TryGetInventorySnapshot(connection, slots), slots.Where(s => !s.Slot.IsEmpty).ToArray());
    }

    private async Task VisitTraderAsync(WorldDirectory directory, PersistenceStores stores, ScriptStage stage)
    {
        const ulong Shopper = 1001UL;
        _ = directory.TryGetWorld("overworld", out AuthoritativeWorld? found);
        AuthoritativeWorld wild = found!;
        (int x, int y) = StallFrontTile();
        await this.JoinAsync(directory, stores, stage, Shopper, "Shopper", "overworld", ScriptStage.Centre(x, y), 5_000L, (0, _cast.Item("slime_gel", 40)))
            .ConfigureAwait(false);
        stage.Step(12);
        ulong merchant = WorldProbe.Actors(wild)
            .Where(a => a.Value.Kind == EntityKind.Npc && a.Value.ArchetypeId == WorldActorCatalog.VillageMerchant)
            .Select(a => a.Key).Order().First();

        text.Note("trader open", await stage.AnswerAsync(wild.Trade.SubmitTraderOpenAsync(Shopper, merchant)).ConfigureAwait(false));
        stage.Step(1);
        string sent = text.Text;
        int from = sent.LastIndexOf("SendOpenTraderReply ", StringComparison.Ordinal);
        Match stock = StockPattern().Match(sent, from, sent.IndexOf('\n', from) - from);
        stock.Success.Should().BeTrue("the trader sends its stock");
        long epoch = long.Parse(stock.Groups["epoch"].Value, CultureInfo.InvariantCulture);
        int[] items = Numbers(stock.Groups["items"]);
        int[] prices = Numbers(stock.Groups["prices"]);
        int slot = Enumerable.Range(0, prices.Length).First(i => prices[i] > 0 && prices[i] <= 1_000);

        WorldMutationOutcome bought = await stage.AnswerAsync(
            wild.Trade.SubmitTraderBuyBatchAsync(Shopper, merchant, epoch, [(byte)slot], [(ushort)items[slot]], [1], prices[slot])).ConfigureAwait(false);
        text.Note($"trader Buy {bought.Status}", bought);

        economy.Traders!.TryGet("merchant", out TraderProfile profile).Should().BeTrue();
        uint gel = _cast.Id("slime_gel");
        WorldMutationOutcome sold = await stage.AnswerAsync(wild.Trade.SubmitTraderSellBatchAsync(
            Shopper, merchant, [0], [(ushort)gel], [10], 10L * economy.Prices.GetSellPrice((ushort)gel, profile))).ConfigureAwait(false);
        text.Note($"trader Sell {sold.Status}", sold);
        this.NoteBag(directory, Shopper);
        text.Note("leave", directory.LeaveWorld(Shopper));
        stage.Step(2);
    }

    private async Task AuctionAsync(WorldDirectory directory, PersistenceStores stores, ScriptStage stage)
    {
        const ulong Seller = 1101UL;
        const ulong Buyer = 1102UL;
        Vector2 house = ScriptStage.Centre(AuctionSite.TileX, AuctionSite.TileY + 1);
        await this.JoinAsync(directory, stores, stage, Seller, "Seller", "skyhaven", house, 1_000L, (0, _cast.Item("wood_sword")), (1, _cast.Item("wood_log", 20)))
            .ConfigureAwait(false);
        await this.JoinAsync(directory, stores, stage, Buyer, "Buyer", "skyhaven", house + new Vector2(32f, 0f), 5_000L).ConfigureAwait(false);
        AuctionService auction = new(stores.Auction, directory.AuctionSteps, _services, () => economy.Config.Auction, NullLogger.Instance, clock);
        AuctionFilter everything = new(0, ItemCategory.None, AuctionLimits.Any, AuctionSort.EndingSoon, []);

        async Task<long> ListingOfAsync(string item)
        {
            AuctionSearchResult found = await stores.Auction.SearchAsync(everything, clock.Now.ToUnixTimeMilliseconds()).ConfigureAwait(false);
            return found.Listings.Single(l => l.Item.ItemId == _cast.Id(item)).ListingId;
        }

        await stage.ServeAsync(auction.CreateAsync(Seller, 0, (ushort)_cast.Id("wood_sword"), 1, 500L).AsTask()).ConfigureAwait(false);
        stage.Step(30);
        await stage.ServeAsync(auction.CreateAsync(Seller, 1, (ushort)_cast.Id("wood_log"), 20, 300L).AsTask()).ConfigureAwait(false);
        await stage.ServeAsync(auction.QueryAsync(Buyer, everything).AsTask()).ConfigureAwait(false);
        long sword = await ListingOfAsync("wood_sword").ConfigureAwait(false);
        await stage.ServeAsync(auction.CommandAsync(Buyer, AuctionRequestKind.Buy, sword, 500L).AsTask()).ConfigureAwait(false);
        await stage.ServeAsync(auction.CommandAsync(Buyer, AuctionRequestKind.Buy, sword, 500L).AsTask()).ConfigureAwait(false);
        await stage.ServeAsync(auction.CommandAsync(Seller, AuctionRequestKind.Claim, sword, 0L).AsTask()).ConfigureAwait(false);
        long logs = await ListingOfAsync("wood_log").ConfigureAwait(false);
        await stage.ServeAsync(auction.CommandAsync(Seller, AuctionRequestKind.Cancel, logs, 0L).AsTask()).ConfigureAwait(false);
        await stage.ServeAsync(auction.CommandAsync(Seller, AuctionRequestKind.Claim, logs, 0L).AsTask()).ConfigureAwait(false);
        await stage.ServeAsync(auction.QueryAsync(Seller, everything).AsTask()).ConfigureAwait(false);
        this.NoteBag(directory, Seller);
        this.NoteBag(directory, Buyer);
        text.Note("leave", directory.LeaveWorld(Seller), directory.LeaveWorld(Buyer));
        stage.Step(2);
    }

    private async Task MailAsync(WorldDirectory directory, PersistenceStores stores, ScriptStage stage)
    {
        const ulong Sender = 1201UL;
        const ulong Reader = 1202UL;
        Vector2 box = ScriptStage.Centre(-5, 3);
        await this.JoinAsync(directory, stores, stage, Sender, "Sender", "skyhaven", box, 1_000L, (0, _cast.Item("wood_sword")), (1, _cast.Item("wood_log", 30)))
            .ConfigureAwait(false);
        await this.JoinAsync(directory, stores, stage, Reader, "Reader", "skyhaven", box + new Vector2(32f, 0f), 100L).ConfigureAwait(false);
        Dictionary<string, ulong> online = new(StringComparer.OrdinalIgnoreCase) { ["Sender"] = Sender, ["Reader"] = Reader };
        MailService mail = new(
            stores.Mail, directory.MailSteps, new MailPost(_services, name => online.GetValueOrDefault(name)),
            new MailChatRules(new ChatParts(new ChatRules(), new SocialDesk.Recorder(), stores.ChatModeration, () => 0UL, clock).Moderation, ["darn"]),
            () => economy.Config.Mail, NullLogger.Instance, clock);

        await stage.ServeAsync(mail.SendAsync(
            Sender, "Reader", "Keep these, darn it", 200L, [new MailLine(1, (ushort)_cast.Id("wood_log"), 30)]).AsTask()).ConfigureAwait(false);
        stage.Step(30);
        await stage.ServeAsync(mail.SendAsync(Sender, "Nobody", "lost", 0L, []).AsTask()).ConfigureAwait(false);
        await stage.ServeAsync(mail.QueryAsync(Reader, open: true, 0).AsTask()).ConfigureAwait(false);
        Guid readerId = ScriptStage.State(directory.ResolveForConnection(Reader), Reader).SourceCharacter.Id;
        MailInbox inbox = await stores.Mail.ListAsync(readerId, 0, 20, clock.Now.ToUnixTimeMilliseconds()).ConfigureAwait(false);
        long letter = inbox.Mails.Single().MailId;
        await stage.ServeAsync(mail.CommandAsync(Reader, MailRequestKind.Read, letter).AsTask()).ConfigureAwait(false);
        await stage.ServeAsync(mail.CommandAsync(Reader, MailRequestKind.Claim, letter).AsTask()).ConfigureAwait(false);
        await stage.ServeAsync(mail.CommandAsync(Reader, MailRequestKind.Delete, letter).AsTask()).ConfigureAwait(false);
        this.NoteBag(directory, Sender);
        this.NoteBag(directory, Reader);
        text.Note("leave", directory.LeaveWorld(Sender), directory.LeaveWorld(Reader));
        stage.Step(2);
    }

    private async Task VaultAsync(WorldDirectory directory, PersistenceStores stores, ScriptStage stage)
    {
        const ulong Leader = 1301UL;
        const ulong Member = 1302UL;
        (int x, int y) = GuildVaultSite.Tile;
        Vector2 chest = ScriptStage.Centre(x, y + 1);
        CharacterRecord leader = await this.JoinAsync(
            directory, stores, stage, Leader, "Leader", "skyhaven", chest, 200_000L, (0, _cast.Item("wood_log", 50))).ConfigureAwait(false);
        CharacterRecord member = await this.JoinAsync(directory, stores, stage, Member, "Member", "skyhaven", chest + new Vector2(32f, 0f), 500L)
            .ConfigureAwait(false);
        ScriptNotices notices = _notices!;
        using SocialParts social = new(
            new SocialRules(), _services, notices, new ChatProfanityMask([]), stores.Social, () => 100L, time: clock,
            vault: stores.GuildVault, vaultWorld: directory.VaultSteps, vaultConfig: () => economy.Config.Guild, gold: directory.SendersChat);
        social.Load(await stores.Social.Guilds.LoadGuildsAsync().ConfigureAwait(false));
        foreach ((ulong connection, CharacterRecord record) in new[] { (Leader, leader), (Member, member) })
        {
            social.Presence.OnPlayerEntered(connection, record.Id, record.Name, connection);
            _services.Flush();
        }

        await stage.ServeAsync(social.Requests.GuildAsync(Leader, GuildAction.Create, null, "Iron Oath", "IO").AsTask()).ConfigureAwait(false);
        await stage.ServeAsync(social.Requests.GuildAsync(Leader, GuildAction.Invite, "Member").AsTask()).ConfigureAwait(false);
        notices.Answer(Member, accept: true);
        await social.Flushing.FlushAsync().ConfigureAwait(false);
        _services.Flush();

        async Task VaultAsync(ulong connection, GuildVaultAction action, byte vaultSlot, ushort bagSlot, ushort quantity, long gold, ushort item) =>
            await stage.ServeAsync(social.Requests.GuildVaultAsync(connection, new GuildVaultRequest(action, vaultSlot, bagSlot, quantity, item, gold)).AsTask())
                .ConfigureAwait(false);

        ushort log = (ushort)_cast.Id("wood_log");
        await VaultAsync(Leader, GuildVaultAction.Open, byte.MaxValue, ushort.MaxValue, 0, 0L, 0).ConfigureAwait(false);
        await VaultAsync(Leader, GuildVaultAction.Deposit, 0, 0, 30, 0L, log).ConfigureAwait(false);
        await VaultAsync(Leader, GuildVaultAction.Donate, byte.MaxValue, ushort.MaxValue, 0, 5_000L, 0).ConfigureAwait(false);
        stage.Step(30);
        await VaultAsync(Member, GuildVaultAction.Withdraw, 0, ushort.MaxValue, 5, 0L, log).ConfigureAwait(false);
        await VaultAsync(Leader, GuildVaultAction.Withdraw, 0, ushort.MaxValue, 10, 0L, log).ConfigureAwait(false);
        await VaultAsync(Leader, GuildVaultAction.Open, byte.MaxValue, ushort.MaxValue, 0, 0L, 0).ConfigureAwait(false);
        this.NoteBag(directory, Leader);
        this.NoteBag(directory, Member);
        await social.Flushing.FlushAsync().ConfigureAwait(false);
        _services.Flush();
        text.Note("leave", directory.LeaveWorld(Leader), directory.LeaveWorld(Member));
        stage.Step(2);
    }

    private async Task TradeAsync(WorldDirectory directory, PersistenceStores stores, ScriptStage stage)
    {
        const ulong Ann = 1401UL;
        const ulong Bo = 1402UL;
        _ = directory.TryGetWorld("overworld", out AuthoritativeWorld? found);
        AuthoritativeWorld wild = found!;
        Vector2 spawn = wild.DefaultSpawnWorldPosition;
        (int, ItemSlot)[] full = [.. Enumerable.Range(0, PlayerInventoryLayout.BagLimit).Select(i => (i, _cast.Item("wood_sword")))];
        await this.JoinAsync(directory, stores, stage, Ann, "Ann", "overworld", spawn, 500L, (0, _cast.Item("wood_log", 40)))
            .ConfigureAwait(false);
        await this.JoinAsync(directory, stores, stage, Bo, "Bo", "overworld", spawn + new Vector2(32f, 0f), 500L, full).ConfigureAwait(false);

        ulong IdOf(ulong connection) => ScriptStage.State(wild, connection).Session.PlayerNetworkId;
        uint Session() => wild.TradeTable.TryGet(Ann, out ActivePlayerTrade? session) ? session.Id : 0U;
        uint Revision() => wild.TradeTable.TryGet(Ann, out ActivePlayerTrade? session) ? session.Agreement.Revision : 0U;

        async Task<PlayerTradeResult> RunAsync(ValueTask<WorldMutationOutcome> pending)
        {
            WorldMutationOutcome outcome = await stage.AnswerAsync(pending).ConfigureAwait(false);
            PlayerTradeResult result = (PlayerTradeResult)outcome.Revision;
            text.Note($"trade {result}", outcome.Status);
            return result;
        }

        async Task OpenAsync()
        {
            stage.Step(61 * TestWorld.TickRate); // the request limit of a minute
            await RunAsync(wild.PlayerTrade.SubmitTradeRequestAsync(Ann, IdOf(Bo))).ConfigureAwait(false);
            await RunAsync(wild.PlayerTrade.SubmitTradeRespondAsync(Bo, IdOf(Ann), accept: true)).ConfigureAwait(false);
        }

        // Both lock, wait out the countdown and confirm; the next tick swaps or refuses, and tells both how it ended.
        async Task<PlayerTradeResult> SettleAsync(uint id, Action? duringCountdown = null)
        {
            await RunAsync(wild.PlayerTrade.SubmitTradeCommandAsync(Ann, id, PlayerTradeAction.Lock, Revision())).ConfigureAwait(false);
            await RunAsync(wild.PlayerTrade.SubmitTradeCommandAsync(Bo, id, PlayerTradeAction.Lock, Revision())).ConfigureAwait(false);
            stage.Step(3 * TestWorld.TickRate);
            duringCountdown?.Invoke();
            await RunAsync(wild.PlayerTrade.SubmitTradeCommandAsync(Ann, id, PlayerTradeAction.Confirm, Revision())).ConfigureAwait(false);
            await RunAsync(wild.PlayerTrade.SubmitTradeCommandAsync(Bo, id, PlayerTradeAction.Confirm, Revision())).ConfigureAwait(false);
            stage.Step(1);
            return LastResult();
        }

        PlayerTradeResult LastResult()
        {
            string sent = text.Text;
            int from = sent.LastIndexOf($"SendPlayerTradeChangedEvent {Ann} ", StringComparison.Ordinal);
            Match result = ResultPattern().Match(sent, from, sent.IndexOf('\n', from) - from);
            result.Success.Should().BeTrue("the trade tells how it stands");
            return Enum.Parse<PlayerTradeResult>(result.Groups["result"].Value);
        }

        int Held(ulong connection, ushort item)
        {
            InventoryContainer bag = ScriptStage.State(wild, connection).Inventory;
            return Enumerable.Range(0, bag.Capacity).Select(bag.GetSlot).Where(s => s.ItemId == item).Sum(s => s.Quantity);
        }

        ushort log = (ushort)_cast.Id("wood_log");
        ushort sword = (ushort)_cast.Id("wood_sword");

        // Bo's full bag has no room for what Ann gives.
        await OpenAsync().ConfigureAwait(false);
        await RunAsync(wild.PlayerTrade.SubmitTradeOfferAsync(Ann, Session(), 10L, [0], [log], [10])).ConfigureAwait(false);
        await SettleAsync(Session()).ConfigureAwait(false);
        await RunAsync(wild.PlayerTrade.SubmitTradeCommandAsync(Ann, Session(), PlayerTradeAction.Cancel, Revision())).ConfigureAwait(false);

        // Ann changes the offer after Bo read it, so Bo's lock is for an old one.
        await OpenAsync().ConfigureAwait(false);
        await RunAsync(wild.PlayerTrade.SubmitTradeOfferAsync(Ann, Session(), 0L, [0], [log], [5])).ConfigureAwait(false);
        uint read = Revision();
        await RunAsync(wild.PlayerTrade.SubmitTradeOfferAsync(Ann, Session(), 0L, [0], [log], [1])).ConfigureAwait(false);
        await RunAsync(wild.PlayerTrade.SubmitTradeCommandAsync(Bo, Session(), PlayerTradeAction.Lock, read)).ConfigureAwait(false);

        // Ann offers the whole stack and uses one up during the countdown: the swap finds less than was offered.
        await RunAsync(wild.PlayerTrade.SubmitTradeOfferAsync(Ann, Session(), 0L, [0], [log], [40])).ConfigureAwait(false);
        await RunAsync(wild.PlayerTrade.SubmitTradeOfferAsync(Bo, Session(), 25L, [0], [sword], [1])).ConfigureAwait(false);
        PlayerTradeResult changed = await SettleAsync(
            Session(), () => ScriptStage.State(wild, Ann).Inventory.TryConsumeOne(0, out _).Should().BeTrue()).ConfigureAwait(false);
        changed.Should().Be(PlayerTradeResult.OfferChanged);
        (Held(Ann, log), Held(Ann, sword), Held(Bo, log), Held(Bo, sword)).Should().Be((39, 0, 0, PlayerInventoryLayout.BagLimit));

        // And now one that goes through: a sword and some gold for the logs.
        await OpenAsync().ConfigureAwait(false);
        await RunAsync(wild.PlayerTrade.SubmitTradeOfferAsync(Bo, Session(), 25L, [0], [sword], [1])).ConfigureAwait(false);
        await RunAsync(wild.PlayerTrade.SubmitTradeOfferAsync(Ann, Session(), 0L, [0], [log], [39])).ConfigureAwait(false);
        PlayerTradeResult done = await SettleAsync(Session()).ConfigureAwait(false);
        done.Should().Be(PlayerTradeResult.Completed);
        (Held(Ann, log), Held(Ann, sword), Held(Bo, log), Held(Bo, sword)).Should().Be((0, 1, 39, PlayerInventoryLayout.BagLimit - 1));
        this.NoteBag(directory, Ann);
        this.NoteBag(directory, Bo);
        text.Note("leave", directory.LeaveWorld(Ann), directory.LeaveWorld(Bo));
        stage.Step(2);
    }
}
