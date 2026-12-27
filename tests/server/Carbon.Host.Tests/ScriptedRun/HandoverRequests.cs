// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Vault;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Items.Catalog;
using Carbon.Economy.Auction;
using Carbon.Economy.Mail;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>A request that hands goods over.</summary>
internal enum HandoverKind
{
    Create,
    Buy,
    Cancel,
    ClaimItem,
    ClaimGold,
    Send,
    ClaimLetter,
    Deposit,
    Withdraw,
    Donate,
}

/// <summary>Why the world says no.</summary>
internal enum HandoverRefusal
{
    Away,
    Duel,
    Trade,
    SlotChanged,
    PurseShort,
    PurseFull,
    FullBag,
}

/// <summary>What goes wrong after the world said yes.</summary>
internal enum HandoverFailure
{
    None,
    StoreFails,
    AnswerLost,
    LeftCommitted,
    LeftRefused,
    BackCommitted,
    BackRefused,
}

/// <summary>Makes one request of each kind from a fresh start, and runs it against what can go wrong.</summary>
internal sealed class HandoverRequests
{
    private readonly HandoverWorld _world;
    private ulong _warden;
    private CharacterRecord _wardenRecord = null!;
    private bool _wardenHere;

    private HandoverRequests(HandoverWorld world) => _world = world;

    /// <summary>The guild's leader, who does everything the vault is asked.</summary>
    public Guid Warden => _wardenRecord.Id;

    public static async Task<HandoverRequests> CreateAsync(HandoverWorld world, Guid? warden = null)
    {
        HandoverRequests requests = new(world);
        (int x, int y) = GuildVaultSite.Tile;
        Vector2 chest = ScriptStage.Centre(x, y + 1);
        if (warden is { } id)
        {
            requests._wardenRecord = (await world.Stores.Characters.FindByIdAsync(id).ConfigureAwait(false))!;
            requests._warden = 1_000UL;
            world.Goods.Track(id, "Warden", requests._warden);
            world.Enter(requests._warden, requests._wardenRecord);
            requests._wardenHere = true;
            return requests;
        }

        (requests._warden, requests._wardenRecord) = await world.JoinAsync("Warden", chest, 200_000L).ConfigureAwait(false);
        requests._wardenHere = true;
        await world.FoundGuildAsync(requests._warden).ConfigureAwait(false);
        return requests;
    }

    public static IEnumerable<HandoverRefusal> RefusalsOf(HandoverKind kind)
    {
        HandoverRefusal[] everyone = [HandoverRefusal.Away, HandoverRefusal.Duel, HandoverRefusal.Trade];
        return everyone.Concat(kind switch
        {
            HandoverKind.Create or HandoverKind.Send => [HandoverRefusal.SlotChanged, HandoverRefusal.PurseShort],
            HandoverKind.Buy => [HandoverRefusal.FullBag, HandoverRefusal.PurseShort],
            HandoverKind.ClaimItem => [HandoverRefusal.FullBag],
            HandoverKind.ClaimGold => [HandoverRefusal.PurseFull],
            HandoverKind.ClaimLetter => [HandoverRefusal.FullBag, HandoverRefusal.PurseFull],
            HandoverKind.Deposit => [HandoverRefusal.SlotChanged],
            HandoverKind.Withdraw => [HandoverRefusal.SlotChanged, HandoverRefusal.FullBag],
            HandoverKind.Donate => [HandoverRefusal.PurseShort],
            HandoverKind.Cancel or _ => [],
        });
    }

    public async Task RefuseAsync(HandoverKind kind, HandoverRefusal refusal)
    {
        Request request = await this.PrepareAsync(kind).ConfigureAwait(false);
        PlayerState actor = _world.State(request.Connection);
        Func<Task> undo = static () => Task.CompletedTask;
        switch (refusal)
        {
            case HandoverRefusal.Away:
                Vector2 at = ScriptStage.Position(_world.Town, request.Connection);
                ScriptStage.Move(_world.Town, request.Connection, at + new Vector2(640f, 0f));
                undo = () =>
                {
                    ScriptStage.Move(_world.Town, request.Connection, at);
                    return Task.CompletedTask;
                };
                break;
            case HandoverRefusal.Duel:
                actor.Bout = new DuelFighter(new ActiveDuel(1U, request.Connection, request.Connection, 0UL, 30), actor, actor);
                undo = () =>
                {
                    actor.Bout = null;
                    return Task.CompletedTask;
                };
                break;
            case HandoverRefusal.Trade:
                undo = await this.OpenTradeAsync(request.Connection).ConfigureAwait(false);
                break;
            case HandoverRefusal.SlotChanged:
                request.Change!(actor);
                break;
            case HandoverRefusal.PurseShort:
                Gold(actor, 0L);
                break;
            case HandoverRefusal.PurseFull:
                Gold(actor, _world.Economy.Config.Currencies.GoldCap);
                break;
            case HandoverRefusal.FullBag:
            default:
                for (int slot = 0; slot < PlayerInventoryLayout.BagLimit; slot++)
                {
                    actor.Inventory.SetSlot(slot, _world.Item("wood_sword"));
                }

                break;
        }

        string label = $"handover {kind} {refusal}";
        SortedDictionary<uint, long> before = await _world.CountAsync(label).ConfigureAwait(false);
        _world.Note(label);
        ItemSlot[] bag = actor.Inventory.Slots.ToArray();
        long gold = actor.Wallet.Gold;
        int from = _world.TextLength;
        await _world.ServeAsync(request.Start()).ConfigureAwait(false);
        this.Answered(request, from, ReplyTo(kind, refusal), label);
        actor.Inventory.Slots.ToArray().Should().Equal(bag, "'{0}' was refused", label);
        actor.Wallet.Gold.Should().Be(gold, "'{0}' was refused", label);
        await _world.CountAsync(label, before).ConfigureAwait(false);
        await undo().ConfigureAwait(false);
        await this.FinishAsync(request).ConfigureAwait(false);
    }

    public async Task FailAsync(HandoverKind kind, HandoverFailure failure)
    {
        Request request = await this.PrepareAsync(kind).ConfigureAwait(false);
        string label = $"handover {kind} {failure}";
        SortedDictionary<uint, long> before = await _world.CountAsync(label).ConfigureAwait(false);
        _world.Note(label);
        int from = _world.TextLength;
        bool refused = failure is HandoverFailure.StoreFails or HandoverFailure.LeftRefused or HandoverFailure.BackRefused;
        if (refused)
        {
            await _world.Database.BreakAsync(request.Table, request.Operation).ConfigureAwait(false);
        }

        request.LoseAnswer(failure == HandoverFailure.AnswerLost);
        if (failure is HandoverFailure.LeftCommitted or HandoverFailure.LeftRefused or HandoverFailure.BackCommitted or HandoverFailure.BackRefused)
        {
            (Task entered, TaskCompletionSource release) = request.Hold();
            Task running = request.Start();
            _world.TickUntilHeld(running, entered);
            _world.Leave(request.Connection, request.Who);
            _wardenHere &= request.Connection != _warden;
            await _world.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(false);
            if (failure is HandoverFailure.BackCommitted or HandoverFailure.BackRefused)
            {
                CharacterRecord stored = (await _world.Stores.Characters.FindByIdAsync(request.Who.Id).ConfigureAwait(false))!;
                _world.Enter(request.Connection, stored);
                _wardenHere |= request.Connection == _warden;
            }

            release.SetResult();
            await _world.ServeAsync(running).ConfigureAwait(false);
        }
        else
        {
            await _world.ServeAsync(request.Start()).ConfigureAwait(false);
        }

        request.LoseAnswer(false);
        if (refused)
        {
            await _world.Database.RepairAsync(request.Table).ConfigureAwait(false);
        }

        _world.Stage.Step(2);
        this.Answered(request, from, refused ? "StorageFailed" : "Ok", label);
        this.Charge(request, from);
        await _world.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        await _world.CountAsync(label, before).ConfigureAwait(false);
        await this.FinishAsync(request).ConfigureAwait(false);
    }

    /// <summary>Three commits under way when the world closes, one of them one the store will refuse.</summary>
    public async Task<SortedDictionary<uint, long>> CloseBeforeTheCommitsAsync()
    {
        (Request[] requests, SortedDictionary<uint, long> before) = await this.ThreeAsync("handover closing before").ConfigureAwait(false);
        await _world.Database.BreakAsync(requests[1].Table, requests[1].Operation).ConfigureAwait(false);
        int from = _world.TextLength;
        (Task Running, TaskCompletionSource Release)[] held = this.HoldAll(requests);
        _world.Directory.FailPendingCommands();
        foreach ((Task running, TaskCompletionSource release) in held)
        {
            release.SetResult();
            await _world.ServeAsync(running).ConfigureAwait(false);
        }

        await _world.Database.RepairAsync(requests[1].Table).ConfigureAwait(false);
        return await this.ClosedAsync(requests, from, "handover closing before", before).ConfigureAwait(false);
    }

    /// <summary>
    /// A commit done and waiting for its last step when the world closes. One to a world: the replies of several would
    /// reach the transcript in whatever order their threads ran.
    /// </summary>
    public async Task<SortedDictionary<uint, long>> CloseAfterTheCommitAsync(HandoverKind kind)
    {
        Request request = await this.PrepareAsync(kind).ConfigureAwait(false);
        string label = $"handover closing after {kind}";
        SortedDictionary<uint, long> before = await _world.CountAsync(label).ConfigureAwait(false);
        _world.Note(label);
        int from = _world.TextLength;
        (Task Running, TaskCompletionSource Release)[] held = this.HoldAll([request]);
        held[0].Release.SetResult();
        await Eventually.UntilAsync(
            () => WorldProbe.HandoversWaiting(_world.Town) == 1, "the commit hands its last step to the world").ConfigureAwait(false);
        _world.Directory.FailPendingCommands();
        await _world.ServeAsync(held[0].Running).ConfigureAwait(false);
        return await this.ClosedAsync([request], from, label, before).ConfigureAwait(false);
    }

    // A cancel holds nothing, so a duel or a trade does not stand against it.
    private static string ReplyTo(HandoverKind kind, HandoverRefusal refusal) => refusal switch
    {
        HandoverRefusal.Away => "OutOfReach",
        HandoverRefusal.Duel or HandoverRefusal.Trade => kind == HandoverKind.Cancel ? "Ok" : "Unavailable",
        HandoverRefusal.SlotChanged => "SlotChanged",
        HandoverRefusal.PurseShort => "NotEnoughGold",
        HandoverRefusal.PurseFull => "WalletFull",
        HandoverRefusal.FullBag or _ => "BagFull",
    };

    private void Answered(Request request, int from, string code, string label) =>
        _world.TextFrom(from).Contains(request.Line(code), StringComparison.Ordinal)
            .Should().BeTrue("'{0}' must be answered {1}", label, code);

    private static void Empty(PlayerState actor)
    {
        for (int slot = 0; slot < PlayerInventoryLayout.BagLimit; slot++)
        {
            actor.Inventory.SetSlot(slot, default);
        }
    }

    private static void Gold(PlayerState actor, long gold) => actor.Wallet.Restore(gold, 0L, actor.Wallet.Sequence);

    private async Task<(Request[] Requests, SortedDictionary<uint, long> Before)> ThreeAsync(string label)
    {
        Request[] requests =
        [
            await this.PrepareAsync(HandoverKind.Create).ConfigureAwait(false),
            await this.PrepareAsync(HandoverKind.Send).ConfigureAwait(false),
            await this.PrepareAsync(HandoverKind.Deposit).ConfigureAwait(false),
        ];
        SortedDictionary<uint, long> before = await _world.CountAsync(label).ConfigureAwait(false);
        _world.Note(label);
        return (requests, before);
    }

    private (Task Running, TaskCompletionSource Release)[] HoldAll(Request[] requests)
    {
        List<(Task Running, TaskCompletionSource Release)> held = [];
        foreach (Request request in requests)
        {
            (Task entered, TaskCompletionSource release) = request.Hold();
            Task running = request.Start();
            _world.TickUntilHeld(running, entered);
            held.Add((running, release));
        }

        return [.. held];
    }

    private async Task<SortedDictionary<uint, long>> ClosedAsync(
        Request[] requests, int from, string label, SortedDictionary<uint, long> before)
    {
        foreach (Request request in requests)
        {
            this.Charge(request, from);
        }

        await _world.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(false);

        // A closed world gives nothing back to a live character, so the sum is asked of the next server.
        _ = await _world.CountAsync(label).ConfigureAwait(false);
        return before;
    }

    // What a request that went through paid and nobody holds any more.
    private void Charge(Request request, int from)
    {
        if (request.Sunk > 0L && _world.TextFrom(from).Contains(request.Line("Ok"), StringComparison.Ordinal))
        {
            _world.Goods.Sunk += request.Sunk;
        }
    }

    private async Task FinishAsync(Request request)
    {
        bool here = _world.Town.Players.TryGetByConnection(request.Connection, out _);
        if (here && request.Connection != _warden)
        {
            _world.Leave(request.Connection, request.Who);
            await _world.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        }

        _world.Stage.Step(2);
    }

    private async Task<Func<Task>> OpenTradeAsync(ulong connection)
    {
        Vector2 at = ScriptStage.Position(_world.Town, connection) + new Vector2(32f, 0f);
        (ulong partner, CharacterRecord record) = await _world.JoinAsync(_world.NextName("Partner"), at, 0L).ConfigureAwait(false);
        await _world.Stage.AnswerAsync(_world.Town.PlayerTrade.SubmitTradeRequestAsync(connection, _world.State(partner).Session.PlayerNetworkId))
            .ConfigureAwait(false);
        await _world.Stage.AnswerAsync(_world.Town.PlayerTrade.SubmitTradeRespondAsync(partner, _world.State(connection).Session.PlayerNetworkId, true))
            .ConfigureAwait(false);
        _world.Town.TradeTable.TryGet(connection, out _).Should().BeTrue("the trade must be open");
        return async () =>
        {
            _world.Leave(partner, record);
            _world.Stage.Step(2);
            await _world.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        };
    }

    private async Task<Request> PrepareAsync(HandoverKind kind) => kind switch
    {
        HandoverKind.Create => await this.CreateRequestAsync().ConfigureAwait(false),
        HandoverKind.Buy => await this.BuyRequestAsync().ConfigureAwait(false),
        HandoverKind.Cancel => await this.CancelRequestAsync().ConfigureAwait(false),
        HandoverKind.ClaimItem => await this.ClaimItemRequestAsync().ConfigureAwait(false),
        HandoverKind.ClaimGold => await this.ClaimGoldRequestAsync().ConfigureAwait(false),
        HandoverKind.Send => await this.SendRequestAsync().ConfigureAwait(false),
        HandoverKind.ClaimLetter => await this.ClaimLetterRequestAsync().ConfigureAwait(false),
        HandoverKind.Deposit => await this.VaultRequestAsync(GuildVaultAction.Deposit).ConfigureAwait(false),
        HandoverKind.Withdraw => await this.VaultRequestAsync(GuildVaultAction.Withdraw).ConfigureAwait(false),
        HandoverKind.Donate or _ => await this.VaultRequestAsync(GuildVaultAction.Donate).ConfigureAwait(false),
    };

    private Request AuctionRequest(
        ulong connection, CharacterRecord who, Func<Task> start, string table, string operation, AuctionRequestKind kind, long sunk = 0L,
        Action<PlayerState>? change = null) =>
        new(
            connection, who, start, _world.AuctionStore.HoldNextCommit, lose => _world.AuctionStore.LoseTheAnswer = lose,
            table, operation, sunk, $"SendAuctionOutcomeReply {connection} {kind} ", "\n", change);

    private Task<(ulong Connection, CharacterRecord Record)> AtHouseAsync(long gold, params (int Slot, ItemSlot Item)[] bag) =>
        _world.JoinAsync(_world.NextName("Trader"), HandoverWorld.House, gold, bag);

    private async Task<Request> CreateRequestAsync()
    {
        (ulong who, CharacterRecord record) = await this.AtHouseAsync(1_000L, (0, _world.Item("wood_log", 20))).ConfigureAwait(false);
        ushort log = (ushort)_world.Id("wood_log");
        return this.AuctionRequest(
            who, record, () => _world.Auction.CreateAsync(who, 0, log, 20, 300L).AsTask(), "auction_listings", "INSERT", AuctionRequestKind.Create,
            AuctionRules.Fee(_world.Economy.Config.Auction, 300L),
            actor => actor.Inventory.SetSlot(0, _world.Item("wood_log", 19)));
    }

    private async Task<(ulong Seller, CharacterRecord Record, long Listing)> ListedAsync()
    {
        (ulong seller, CharacterRecord record) = await this.AtHouseAsync(100L, (0, _world.Item("wood_sword"))).ConfigureAwait(false);
        return (seller, record, await _world.ListAsync(seller, 0, 500L).ConfigureAwait(false));
    }

    private async Task<Request> BuyRequestAsync()
    {
        (ulong seller, CharacterRecord sold, long listing) = await this.ListedAsync().ConfigureAwait(false);
        _world.Leave(seller, sold);
        await _world.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        (ulong who, CharacterRecord record) = await this.AtHouseAsync(5_000L).ConfigureAwait(false);
        return this.AuctionRequest(
            who, record, () => _world.Auction.CommandAsync(who, AuctionRequestKind.Buy, listing, 500L).AsTask(),
            "auction_claims", "INSERT", AuctionRequestKind.Buy, 500L - AuctionRules.Proceeds(_world.Economy.Config.Auction, 500L));
    }

    private async Task<Request> CancelRequestAsync()
    {
        (ulong who, CharacterRecord record, long listing) = await this.ListedAsync().ConfigureAwait(false);
        return this.AuctionRequest(
            who, record, () => _world.Auction.CommandAsync(who, AuctionRequestKind.Cancel, listing, 0L).AsTask(),
            "auction_claims", "INSERT", AuctionRequestKind.Cancel);
    }

    private async Task<Request> ClaimItemRequestAsync()
    {
        (ulong who, CharacterRecord record, long listing) = await this.ListedAsync().ConfigureAwait(false);
        await _world.ServeAsync(_world.Auction.CommandAsync(who, AuctionRequestKind.Cancel, listing, 0L).AsTask()).ConfigureAwait(false);
        return this.AuctionRequest(
            who, record, () => _world.Auction.CommandAsync(who, AuctionRequestKind.Claim, listing, 0L).AsTask(),
            "auction_claims", "UPDATE", AuctionRequestKind.Claim);
    }

    private async Task<Request> ClaimGoldRequestAsync()
    {
        (ulong who, CharacterRecord record, long listing) = await this.ListedAsync().ConfigureAwait(false);
        (ulong buyer, CharacterRecord bought) = await this.AtHouseAsync(5_000L).ConfigureAwait(false);
        await _world.ServeAsync(_world.Auction.CommandAsync(buyer, AuctionRequestKind.Buy, listing, 500L).AsTask()).ConfigureAwait(false);
        _world.Leave(buyer, bought);
        await _world.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        return this.AuctionRequest(
            who, record, () => _world.Auction.CommandAsync(who, AuctionRequestKind.Claim, listing, 0L).AsTask(),
            "auction_claims", "UPDATE", AuctionRequestKind.Claim);
    }

    private Request MailRequest(
        ulong connection, CharacterRecord who, Func<Task> start, string operation, MailRequestKind kind, long sunk = 0L,
        Action<PlayerState>? change = null) =>
        new(
            connection, who, start, _world.MailStore.HoldNextCommit, lose => _world.MailStore.LoseTheAnswer = lose,
            "mails", operation, sunk, $"SendMailNoticeEvent {connection} {kind} ", " ", change);

    private async Task<Request> SendRequestAsync()
    {
        (ulong reader, CharacterRecord to) = await _world.JoinAsync(_world.NextName("Reader"), HandoverWorld.Box, 0L).ConfigureAwait(false);
        _world.Leave(reader, to);
        await _world.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        (ulong who, CharacterRecord record) = await _world.JoinAsync(
            _world.NextName("Sender"), HandoverWorld.Box, 1_000L, (0, _world.Item("wood_log", 20))).ConfigureAwait(false);
        ushort log = (ushort)_world.Id("wood_log");
        return this.MailRequest(
            who, record, () => _world.Mail.SendAsync(who, to.Name, "Yours.", 200L, [new MailLine(0, log, 20)]).AsTask(), "INSERT",
            MailRequestKind.Send, MailRules.Postage(_world.Economy.Config.Mail, 1, 200L),
            actor => actor.Inventory.SetSlot(0, _world.Item("wood_log", 19)));
    }

    private async Task<Request> ClaimLetterRequestAsync()
    {
        (ulong who, CharacterRecord record) = await _world.JoinAsync(_world.NextName("Heir"), HandoverWorld.Box, 100L).ConfigureAwait(false);
        long letter = await _world.DeliverAsync(record, 50L, _world.Item("wood_sword"), _world.Item("wood_log", 3)).ConfigureAwait(false);
        return this.MailRequest(
            who, record, () => _world.Mail.CommandAsync(who, MailRequestKind.Claim, letter).AsTask(), "UPDATE", MailRequestKind.Claim);
    }

    private async Task<Request> VaultRequestAsync(GuildVaultAction action)
    {
        if (!_wardenHere)
        {
            _wardenRecord = (await _world.Stores.Characters.FindByIdAsync(_wardenRecord.Id).ConfigureAwait(false))!;
            _world.Enter(_warden, _wardenRecord);
            _wardenHere = true;
        }

        ulong who = _warden;
        ushort log = (ushort)_world.Id("wood_log");
        PlayerState actor = _world.State(who);
        Empty(actor);

        // Deposits pile up in the first slot of the vault; a full one would refuse the next before it reaches the store.
        GuildVaultRecord vault = await _world.Stores.GuildVault.LoadAsync(_world.Goods.Guild).ConfigureAwait(false);
        if (vault.Slots.Any(s => s.Slot == 0 && s.Item.Quantity >= 90))
        {
            await _world.VaultAsync(who, GuildVaultAction.Withdraw, 0, ushort.MaxValue, 0, 0L, log).ConfigureAwait(false);
            Empty(actor);
        }

        actor.Inventory.SetSlot(0, _world.Item("wood_log", 20));
        Gold(actor, 5_000L);
        if (action == GuildVaultAction.Withdraw)
        {
            await _world.VaultAsync(who, GuildVaultAction.Deposit, 0, 0, 5, 0L, log).ConfigureAwait(false);
        }

        uint expected = log;
        Func<Task> start = action switch
        {
            GuildVaultAction.Deposit => () => _world.VaultRequestAsync(who, action, 0, 0, 5, 0L, expected),
            GuildVaultAction.Withdraw => () => _world.VaultRequestAsync(who, action, 0, ushort.MaxValue, 1, 0L, expected),
            GuildVaultAction.Donate or GuildVaultAction.Open or _ =>
                () => _world.VaultRequestAsync(who, action, byte.MaxValue, ushort.MaxValue, 0, 250L, 0U),
        };

        return new Request(
            who, _wardenRecord, start, _world.VaultStore.HoldNextCommit, lose => _world.VaultStore.LoseTheAnswer = lose,
            "guild_vault_log", "INSERT", 0L, $"SendGuildVaultChangedEvent {who} GuildVaultView{{Result=", ";", _ => expected = _world.Id("wood_sword"));
    }

    private sealed record Request(
        ulong Connection,
        CharacterRecord Who,
        Func<Task> Start,
        Func<(Task Entered, TaskCompletionSource Release)> Hold,
        Action<bool> LoseAnswer,
        string Table,
        string Operation,
        long Sunk,
        string Before,
        string After,
        Action<PlayerState>? Change)
    {
        /// <summary>Gets how the reply to this request with <paramref name="code"/> starts in the transcript.</summary>
        public string Line(string code) => this.Before + code + this.After;
    }
}
