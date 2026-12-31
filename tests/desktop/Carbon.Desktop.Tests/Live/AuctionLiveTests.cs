// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Auctions.C2S;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Economy.Auction;
using Carbon.Economy.Auction;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>An auction (ADR-086) listed by one real client and bought by another.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class AuctionLiveTests
{
    [Fact]
    public async Task Auction_TheBuyerGetsTheItemAndTheSellerTheProceeds_AndOwnListingIsNotForSale()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint log = live.Item("wood_log");
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed { Tile = (AuctionSite.TileX, AuctionSite.TileY + 1), Gold = 10_000, Bag = bag => bag.SetSlot(0, new ItemSlot(log, 10)) }).ConfigureAwait(true);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { Tile = (AuctionSite.TileX + 1, AuctionSite.TileY + 1), Gold = 10_000 }).ConfigureAwait(true);

            alice.Client.Auction.TryOpen().Should().BeTrue();
            bob.Client.Auction.TryOpen().Should().BeTrue();
            await live.UntilAsync(() => alice.Client.Auction.Active is not null && bob.Client.Auction.Active is not null, "both windows open").ConfigureAwait(true);

            alice.Client.Auction.TryCreate(0, (ushort)log, 10, 1_000).Should().BeTrue();
            (await ReplyAsync(live, alice, AuctionRequestKind.Create).ConfigureAwait(true)).Result.Should().Be(AuctionResultCode.Ok);
            await live.UntilAsync(() => alice.Count(log) == 0 && alice.Client.Auction.Active?.Mine.Count == 1, "the listing is up").ConfigureAwait(true);
            ulong listing = alice.Client.Auction.Active!.Mine[0].Id;

            alice.Client.Auction.TryBuy(listing, 1_000).Should().BeTrue();
            AuctionText.Reply(await ReplyAsync(live, alice, AuctionRequestKind.Buy).ConfigureAwait(true))
                .Should().Be(GameText.Get("auction.error.own_listing"));

            bob.Client.Auction.TrySearch(AuctionSearch.All).Should().BeTrue();
            await live.UntilAsync(() => bob.Client.Auction.Active?.Found.Count == 1, "bob finds it").ConfigureAwait(true);
            AuctionEntry found = bob.Client.Auction.Active!.Found[0];
            (found.Seller, found.Gold, found.Item.Quantity).Should().Be(("alice", 1_000L, 10));
            long aliceGold = alice.Client.LocalPlayerGold;

            bob.Client.Auction.TryBuy(found.Id, found.Gold).Should().BeTrue();
            (await ReplyAsync(live, bob, AuctionRequestKind.Buy).ConfigureAwait(true)).Result.Should().Be(AuctionResultCode.Ok);
            await live.UntilAsync(() => bob.Count(log) == 10 && bob.Client.LocalPlayerGold == 9_000, "bob has the logs").ConfigureAwait(true);

            await live.UntilAsync(
                () => alice.Client.Auction.Active is { Mine.Count: 0, Claims.Count: 1 },
                "alice is owed",
                ask: () => _ = alice.Client.Auction.TrySearch(AuctionSearch.All)).ConfigureAwait(true);
            alice.Client.Auction.TryClaim(alice.Client.Auction.Active!.Claims[0].Id).Should().BeTrue();
            await live.UntilAsync(() => alice.Client.LocalPlayerGold > aliceGold, "alice is paid").ConfigureAwait(true);

            live.ShouldHaveSent(typeof(ListAuctions), typeof(CreateAuction), typeof(ClaimAuction));
        }
    }

    private static async Task<AuctionReply> ReplyAsync(LiveWorld live, LiveHeroClient hero, AuctionRequestKind request)
    {
        AuctionReply reply = default;
        await live.UntilAsync(() => hero.Client.Auction.TryTakeReply(out reply) && reply.Request == request, $"{request} is answered").ConfigureAwait(true);
        return reply;
    }
}
