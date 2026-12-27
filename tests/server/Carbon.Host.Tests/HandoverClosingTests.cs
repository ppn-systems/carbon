// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Mail;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A handover that meets a closing world, or a fault half way, ends and loses nothing (ADR-182 D5).</summary>
public sealed class HandoverClosingTests
{
    private const ulong Seller = 1UL;
    private const ulong Reader = 2UL;

    [Fact]
    public async Task AStepAskedAfterTheWorldClosed_IsRefused_AndTakesNothing()
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(DatabaseProvider.Sqlite).ConfigureAwait(true);
        _ = await f.JoinAsync(Seller, "Seller", 1_000L, (0, new ItemSlot(f.Sword, 1))).ConfigureAwait(true);
        f.World.FailPendingCommands();

        await Eventually.CompletesAsync(f.Create(Seller, 0, 100L), "a closed world answers").ConfigureAwait(true);

        f.Sink.Last(Seller).Result.Should().Be(AuctionResultCode.Unavailable);
        f.Gold(Seller).Should().Be(1_000L);
        f.Bag(Seller).Should().ContainKey(0);
    }

    [Fact]
    public async Task ARequestWaitingForItsSave_WhenTheWorldCloses_IsRefused_AndTakesNothing()
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(DatabaseProvider.Sqlite).ConfigureAwait(true);
        CharacterRecord seller = await f.JoinAsync(Seller, "Seller", 1_000L, (0, new ItemSlot(f.Sword, 1))).ConfigureAwait(true);
        lock (WorldProbe.Gate(f.World.DefaultWorld))
        {
            f.World.DefaultWorld.Exchanges.MarkExchanged(seller.Id);
        }

        (Task entered, TaskCompletionSource release) = f.Characters.HoldNextSave();
        Task request = f.Create(Seller, 0, 100L);
        await f.UntilAsync(entered).ConfigureAwait(true);

        f.World.FailPendingCommands();
        release.SetResult();
        await Eventually.CompletesAsync(request, "the request that asks again is answered").ConfigureAwait(true);

        f.Sink.Last(Seller).Result.Should().Be(AuctionResultCode.Unavailable);
        f.Gold(Seller).Should().Be(1_000L);
        f.Bag(Seller).Should().ContainKey(0);
    }

    [Fact]
    public async Task AFaultAfterAStackWasListed_GivesItBack_AndHoldsNothing()
    {
        using AuctionFixture f = await AuctionFixture.CreateAsync(DatabaseProvider.Sqlite).ConfigureAwait(true);
        _ = await f.JoinAsync(Seller, "Seller", 1_000L, (0, new ItemSlot(f.Sword, 1))).ConfigureAwait(true);
        WorldProbe.BreakHarvestSave(f.World.DefaultWorld);

        await f.PumpAsync(f.Create(Seller, 0, 100L)).ConfigureAwait(true);

        f.Sink.Last(Seller).Result.Should().Be(AuctionResultCode.StorageFailed);
        f.Gold(Seller).Should().Be(1_000L, "the fee comes back");
        f.Bag(Seller)[0].ItemId.Should().Be(f.Sword);
        f.World.DefaultWorld.IsBagLocked(Seller).Should().BeFalse("nothing stays held");
    }

    [Fact]
    public async Task AFaultAfterAStackWasMailed_GivesItBack_AndHoldsNothing()
    {
        using MailFixture f = await MailFixture.CreateAsync().ConfigureAwait(true);
        _ = await f.JoinAsync(Seller, "Sender", 1_000L, (0, new ItemSlot(f.Sword, 1))).ConfigureAwait(true);
        _ = await f.JoinAsync(Reader, "Reader").ConfigureAwait(true);
        f.Step(4);
        WorldProbe.BreakHarvestSave(f.World.DefaultWorld);

        (await f.SendAsync(Seller, "Reader", 50L, "Yours.", 0).ConfigureAwait(true)).Should().Be(MailResultCode.StorageFailed);

        f.Gold(Seller).Should().Be(1_000L, "gold and postage come back");
        f.Bag(Seller)[0].ItemId.Should().Be(f.Sword);
        f.World.DefaultWorld.IsBagLocked(Seller).Should().BeFalse("nothing stays held");
    }
}
