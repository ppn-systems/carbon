// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Movement.C2S;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Exchange.C2S;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>Player trade (ADR-059) between two real clients.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class TradeLiveTests
{
    [Fact]
    public async Task Trade_SwapsItemsAndGold_AndADeclinedRequestIsSaid()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint log = live.Item("wood_log");
            uint coal = live.Item("coal");
            (int x, int y) = live.SpawnTile(LiveWorld.Skyhaven);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed { Tile = (x, y), Gold = 500, Bag = bag => bag.SetSlot(0, new ItemSlot(log, 10)) }).ConfigureAwait(true);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { Tile = (x + 1, y), Gold = 100, Bag = bag => bag.SetSlot(0, new ItemSlot(coal, 4)) }).ConfigureAwait(true);
            await live.UntilAsync(() => alice.See(bob) is not null && bob.See(alice) is not null, "the heroes see each other").ConfigureAwait(true);
            ulong bobId = alice.See(bob)!.Value.NetworkId;
            ulong aliceId = bob.See(alice)!.Value.NetworkId;

            alice.Client.PlayerTrade.TryRequest(bobId).Should().BeTrue();
            await live.UntilAsync(() => bob.Client.PlayerTrade.Invites.Count == 1, "bob is asked").ConfigureAwait(true);
            bob.Client.PlayerTrade.Invites[0].RequesterName.Should().Be("alice");
            bob.Client.PlayerTrade.TryRespond(aliceId, accept: true).Should().BeTrue();
            await live.UntilAsync(
                () => alice.Client.PlayerTrade.Active is { IsWindowOpen: true } && bob.Client.PlayerTrade.Active is { IsWindowOpen: true },
                "both windows open").ConfigureAwait(true);

            alice.Client.PlayerTrade.TrySetOffer(alice.Client.PlayerTrade.Active!, 200, [new PlayerTradeLine(0, new ItemSlot(log, 6))]).Should().BeTrue();
            bob.Client.PlayerTrade.TrySetOffer(bob.Client.PlayerTrade.Active!, 0, [new PlayerTradeLine(0, new ItemSlot(coal, 4))]).Should().BeTrue();
            await live.UntilAsync(
                () => bob.Client.PlayerTrade.Active is { TheirGold: 200, TheirLines.Count: 1, MyLines.Count: 1 } &&
                    alice.Client.PlayerTrade.Active is { MyGold: 200, TheirLines.Count: 1, MyLines.Count: 1 },
                "each sees both offers").ConfigureAwait(true);
            bob.Client.PlayerTrade.Active!.TheirLines[0].Item.Quantity.Should().Be(6);

            alice.Client.PlayerTrade.TrySend(alice.Client.PlayerTrade.Active!, PlayerTradeAction.Lock).Should().BeTrue();
            bob.Client.PlayerTrade.TrySend(bob.Client.PlayerTrade.Active!, PlayerTradeAction.Lock).Should().BeTrue();
            await live.UntilAsync(
                () => alice.Client.PlayerTrade.Active?.CanConfirm(DateTimeOffset.UtcNow) == true && bob.Client.PlayerTrade.Active?.CanConfirm(DateTimeOffset.UtcNow) == true,
                "both may confirm").ConfigureAwait(true);
            alice.Client.PlayerTrade.TrySend(alice.Client.PlayerTrade.Active!, PlayerTradeAction.Confirm).Should().BeTrue();
            bob.Client.PlayerTrade.TrySend(bob.Client.PlayerTrade.Active!, PlayerTradeAction.Confirm).Should().BeTrue();

            await live.UntilAsync(
                () => alice.Count(coal) == 4 && alice.Count(log) == 4 && bob.Count(log) == 6 && bob.Count(coal) == 0 &&
                    alice.Client.LocalPlayerGold == 300 && bob.Client.LocalPlayerGold == 300,
                "both bags and wallets show the swap").ConfigureAwait(true);
            alice.Client.PlayerTrade.LastEnd.Result.Should().Be(PlayerTradeResult.Completed);
            bob.Client.PlayerTrade.LastEnd.Result.Should().Be(PlayerTradeResult.Completed);

            alice.Client.PlayerTrade.TryRequest(bobId).Should().BeTrue();
            await live.UntilAsync(() => bob.Client.PlayerTrade.Invites.Count == 1, "bob is asked again").ConfigureAwait(true);
            bob.Client.PlayerTrade.TryRespond(aliceId, accept: false).Should().BeTrue();
            await live.UntilAsync(() => alice.Client.PlayerTrade.LastEnd.Result == PlayerTradeResult.Declined, "alice hears the answer").ConfigureAwait(true);
            GameText.Get(TradeRequests.ResultKey(alice.Client.PlayerTrade.LastEnd.Result))
                .Should().Be(GameText.Get("player_trade.result.declined"));

            live.ShouldHaveSent(typeof(PlayerTradeRequest), typeof(PlayerTradeRespond), typeof(PlayerTradeOffer), typeof(PlayerTradeCommand));
            // What every hero sends on the way in.
            live.ShouldHaveSent(typeof(AuthRegister), typeof(CharacterCreate), typeof(CharacterListRequest), typeof(CharacterSelect), typeof(SelectHotbarSlot), typeof(EntityMoveInput));
        }
    }
}
