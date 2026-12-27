// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Application.World.Duels;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The auction house takes nothing from a bag that something else is using, or whose save is still owed to a trade
/// partner (ADR-085 D5, ADR-059 D4): either would save the two sides apart and duplicate the item.
/// </summary>
public sealed class AuctionBusyBagTests
{
    private const ulong Seller = 1UL;
    private const ulong Partner = 2UL;

    [Theory]
    [OnEachProvider]
    public async Task Create_DuringATrade_IsRefused(DatabaseProvider provider)
    {
        using AuctionFixture f = await JoinTwoAsync(provider).ConfigureAwait(true);
        await OpenTradeAsync(f).ConfigureAwait(true);

        await AssertRefusedAsync(f).ConfigureAwait(true);
    }

    [Theory]
    [OnEachProvider]
    public async Task Create_DuringADuel_IsRefused(DatabaseProvider provider)
    {
        using AuctionFixture f = await JoinTwoAsync(provider).ConfigureAwait(true);

        // Skyhaven allows no duel, so the fighter is placed on the player directly: the check reads only that.
        PlayerState seller = Player(f, Seller);
        seller.Bout = new DuelFighter(new ActiveDuel(1U, Seller, Partner, 0UL, 30), seller, Player(f, Partner));

        await AssertRefusedAsync(f).ConfigureAwait(true);
    }

    [Theory]
    [OnEachProvider]
    public async Task Create_WhileAGuildVaultCommitHoldsTheCharacter_IsRefused(DatabaseProvider provider)
    {
        using AuctionFixture f = await JoinTwoAsync(provider).ConfigureAwait(true);
        GuildVaultTicket vault = new()
        {
            ConnectionId = Seller,
            CharacterId = Player(f, Seller).SourceCharacter.Id,
            Action = GuildVaultAction.Deposit,
            BagSlot = 1,
            Capacity = 8,
            Vault = new ItemSlot[8],
        };
        await f.PumpAsync(f.World.VaultSteps.PrepareAsync(vault).AsTask()).ConfigureAwait(true);
        f.World.DefaultWorld.IsBagLocked(Seller).Should().BeTrue("the vault commit is still open");

        await AssertRefusedAsync(f).ConfigureAwait(true);

        await f.PumpAsync(f.World.VaultSteps.CompleteAsync(vault, committed: false).AsTask()).ConfigureAwait(true);
        (await f.ListAsync(Seller, 0, 100L).ConfigureAwait(true)).Should().Be(AuctionResultCode.Ok, "the bag is free again");
    }

    [Theory]
    [OnEachProvider]
    public async Task Create_RightAfterATradeThatIsNotSavedYet_IsRefused(DatabaseProvider provider)
    {
        using AuctionFixture f = await JoinTwoAsync(provider).ConfigureAwait(true);
        await OpenTradeAsync(f).ConfigureAwait(true);
        await TradeAsync(f, f.World.PlayerTradeOf(Seller).SubmitTradeOfferAsync(Seller, SessionId(f), 0L, [1], [(ushort)f.Log], [5])).ConfigureAwait(true);
        await CommandBothAsync(f, PlayerTradeAction.Lock).ConfigureAwait(true);
        f.Step(90);
        await CommandBothAsync(f, PlayerTradeAction.Confirm).ConfigureAwait(true);
        f.World.DefaultWorld.IsBagLocked(Seller).Should().BeFalse("the trade has ended");
        f.Bag(Seller).Should().NotContainKey(1, "the logs went to the partner");

        await AssertRefusedAsync(f).ConfigureAwait(true);
    }

    private static async Task<AuctionFixture> JoinTwoAsync(DatabaseProvider provider)
    {
        AuctionFixture f = await AuctionFixture.CreateAsync(provider).ConfigureAwait(true);
        _ = await f.JoinAsync(Seller, "Seller", 1_000L, (0, new ItemSlot(f.Sword, 1)), (1, new ItemSlot(f.Log, 5))).ConfigureAwait(true);
        _ = await f.JoinAsync(Partner, "Partner").ConfigureAwait(true);
        return f;
    }

    private static async Task AssertRefusedAsync(AuctionFixture f)
    {
        long gold = f.Gold(Seller);
        ItemSlot sword = f.Bag(Seller)[0];

        (await f.ListAsync(Seller, 0, 100L).ConfigureAwait(true)).Should().Be(AuctionResultCode.Unavailable);

        f.Gold(Seller).Should().Be(gold, "no fee is taken");
        f.Bag(Seller)[0].Should().Be(sword);
        (await f.ScalarAsync("SELECT COUNT(*) FROM auction_listings").ConfigureAwait(true)).Should().Be(0L);
    }

    private static PlayerState Player(AuctionFixture f, ulong connection)
    {
        f.World.DefaultWorld.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
        return state!;
    }

    private static async Task OpenTradeAsync(AuctionFixture f)
    {
        await TradeAsync(f, f.World.PlayerTradeOf(Seller).SubmitTradeRequestAsync(Seller, Player(f, Partner).Session.PlayerNetworkId)).ConfigureAwait(true);
        await TradeAsync(f, f.World.PlayerTradeOf(Partner).SubmitTradeRespondAsync(Partner, Player(f, Seller).Session.PlayerNetworkId, true)).ConfigureAwait(true);
    }

    private static async Task CommandBothAsync(AuctionFixture f, PlayerTradeAction action)
    {
        foreach (ulong connection in new[] { Seller, Partner })
        {
            uint revision = f.Outbound.PlayerTradeStatuses.Last(s => s.ConnectionId == connection).Status.Revision;
            await TradeAsync(f, f.World.PlayerTradeOf(connection).SubmitTradeCommandAsync(connection, SessionId(f), action, revision)).ConfigureAwait(true);
        }
    }

    private static uint SessionId(AuctionFixture f) => f.Outbound.PlayerTradeStatuses.Last(s => s.ConnectionId == Seller).Status.SessionId;

    private static async Task TradeAsync(AuctionFixture f, ValueTask<WorldMutationOutcome> pending)
    {
        f.Step(1);
        WorldMutationOutcome outcome = await pending.ConfigureAwait(true);
        ((PlayerTradeResult)outcome.Revision).Should().Be(PlayerTradeResult.None);
    }
}
