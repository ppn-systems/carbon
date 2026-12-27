// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Application.World.PlayerTrade;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Exchange;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Carbon.Items.Serialization;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;
using Carbon.Abstractions.World.Commerce;
using Carbon.Progression.Achievements;

namespace Carbon.Host.Tests;

/// <summary>
/// Player-to-player trade through the authoritative world (ADR-059): the request gates (distance, combat, busy, rate
/// limit, decline cooldown, timeout), the Lock / Confirm countdown and its reset on change, the frozen bag, and the swap,
/// which moves everything or nothing and never creates or loses an item or a coin.
/// </summary>
public sealed class PlayerTradeWorldTests
{
    private const ulong ConnA = 801UL;
    private const ulong ConnB = 802UL;
    private const int TickRate = 30;
    private const int CountdownTicks = 3 * TickRate;

    [Fact]
    public async Task Trade_HappyPath_SwapsItemsAndGold_KeepingForgeEnchantAndDurability()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        AchievementProbe achievements = new();
        f.World.Shared.Achievements.Set(achievements.Ledger);
        ItemSlot sword = new(f.Sword, 1, InstanceId: 0, Durability: 37.5f, UpgradeLevel: 7, Enchantments: new ItemEnchantments(0x0302_0105UL, 2), Sockets: new ItemSockets(0xFF01));
        await f.EnterAsync(ConnA, "Alice", 500, (0, sword)).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 100, (0, new ItemSlot(f.Log, 40))).ConfigureAwait(true);

        uint id = await f.OpenTradeAsync().ConfigureAwait(true);
        await f.OfferAsync(ConnA, id, 120, (0, f.Sword, 1)).ConfigureAwait(true);
        await f.OfferAsync(ConnB, id, 0, (0, f.Log, 25)).ConfigureAwait(true);
        await f.LockBothAndConfirmAsync(id).ConfigureAwait(true);

        f.LastStatus(ConnA).Result.Should().Be(PlayerTradeResult.Completed);
        f.LastStatus(ConnB).Result.Should().Be(PlayerTradeResult.Completed);
        f.Bag(ConnB).Should().ContainSingle(s => s.ItemId == f.Sword).Which.Should().Be(sword, "the sword keeps its forge level, enchant lines and durability");
        f.Count(ConnA, f.Log).Should().Be(25);
        f.Count(ConnB, f.Log).Should().Be(15, "only the offered part of the stack moved");
        f.Player(ConnA).Wallet.Gold.Should().Be(380);
        f.Player(ConnB).Wallet.Gold.Should().Be(220);
        f.World.TradeTable.Count.Should().Be(0);
        f.World.TradeTable.IsBagFrozen(ConnA).Should().BeFalse("the bag thaws when the trade ends");
        (await achievements.CountAsync(f.CharacterId(ConnA), AchievementCounter.Trades).ConfigureAwait(true)).Should().Be(1U);
        (await achievements.CountAsync(f.CharacterId(ConnB), AchievementCounter.Trades).ConfigureAwait(true)).Should().Be(1U);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // a Renewal Weave line whose minute ends while the trade is open
    public async Task Trade_OfAWornItemBesideABlacksmith_Completes(bool renewalWeave)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        ItemSlot sword = new(f.Sword, 1, InstanceId: 0, Durability: 37.5f, Enchantments: renewalWeave ? new ItemEnchantments(28UL | (3UL << 8), 1) : default);
        await f.EnterAsync(ConnA, "Alice", 0, (0, sword)).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 0).ConfigureAwait(true);
        (int x, int y) = VillageSmithy.NearestTile();
        f.World.Simulation.Entities.SetTransform(f.Player(ConnA).Entity, new Transform2D(new Vector2((x + 0.5f) * 32f, (y + 0.5f) * 32f)));
        f.PlaceB(tilesEast: 1f);
        f.Step(12);

        uint id = await f.OpenTradeAsync().ConfigureAwait(true);
        await f.OfferAsync(ConnA, id, 0, (0, f.Sword, 1)).ConfigureAwait(true);
        f.Player(ConnA).MendSeconds = 59.9f;
        await f.LockBothAndConfirmAsync(id).ConfigureAwait(true);

        f.LastStatus(ConnA).Result.Should().Be(PlayerTradeResult.Completed);
        f.Bag(ConnB).Should().ContainSingle(s => s.ItemId == f.Sword).Which.Should().Be(sword);

        // The new owner's bag is free again, so a line on it mends at the next minute.
        f.Player(ConnB).MendSeconds = 59.9f;
        f.Step(TickRate);
        f.Player(ConnB).Inventory.GetSlot(0).Durability.Should().Be(renewalWeave ? 39.5f : 37.5f);
    }

    [Fact]
    public async Task Proximity_GatesTheRequestTheAcceptTheOpenTradeAndTheSwap()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnA, "Alice", 0, (0, new ItemSlot(f.Log, 5))).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 0).ConfigureAwait(true);

        // Request: five tiles apart is too far.
        f.PlaceB(tilesEast: 5f);
        (await f.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.TooFar);

        // Accept: in reach to ask, walked away before answering.
        f.PlaceB(tilesEast: 3f);
        (await f.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
        f.PlaceB(tilesEast: 6f);
        (await f.RespondAsync(ConnB, accept: true).ConfigureAwait(true)).Should().Be(PlayerTradeResult.TooFar);
        f.LastStatus(ConnA).Result.Should().Be(PlayerTradeResult.TooFar);

        // Open trade: walking apart cancels it on the next tick.
        f.PlaceB(tilesEast: 2f);
        uint id = await f.OpenTradeAsync().ConfigureAwait(true);
        f.PlaceB(tilesEast: 4.5f);
        f.Step(1);
        f.LastStatus(ConnB).Phase.Should().Be(PlayerTradePhase.Closed);
        f.LastStatus(ConnB).Result.Should().Be(PlayerTradeResult.TooFar);
        f.World.TradeTable.Count.Should().Be(0);

        // Swap: both confirm in the tick they step apart; the swap re-checks the distance and moves nothing.
        f.Step(60 * TickRate);
        f.PlaceB(tilesEast: 1f);
        id = await f.OpenTradeAsync().ConfigureAwait(true);
        await f.OfferAsync(ConnA, id, 0, (0, f.Log, 5)).ConfigureAwait(true);
        await f.LockBothAsync(id).ConfigureAwait(true);
        f.Step(CountdownTicks);
        f.PlaceB(tilesEast: 7f);
        Task<WorldMutationOutcome> ca = f.World.PlayerTrade.SubmitTradeCommandAsync(ConnA, id, PlayerTradeAction.Confirm, f.Revision(ConnA)).AsTask();
        Task<WorldMutationOutcome> cb = f.World.PlayerTrade.SubmitTradeCommandAsync(ConnB, id, PlayerTradeAction.Confirm, f.Revision(ConnB)).AsTask();
        f.Step(1);
        ((PlayerTradeResult)(await cb.ConfigureAwait(true)).Revision).Should().Be(PlayerTradeResult.TooFar);
        _ = await ca.ConfigureAwait(true);
        f.Count(ConnA, f.Log).Should().Be(5, "nothing moved");
        f.Count(ConnB, f.Log).Should().Be(0);
    }

    [Theory]
    [InlineData(ConnB, "Alice")]
    [InlineData(ConnA, "Bob")]
    public async Task Request_WithABlockEitherWay_IsRefusedAsBusyAndReachesNoOne(ulong blocker, string blocked)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        RecordingNotices notices = new() { World = f.World };
        _ = notices.Blocked.Add((blocker, blocked));
        f.World.Shared.Notices.Set(notices);
        f.World.Shared.BlockList.Set(notices);
        await f.EnterAsync(ConnA, "Alice", 0).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 0).ConfigureAwait(true);

        (await f.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.Busy);

        f.World.TradeTable.Count.Should().Be(0);
        notices.Offers.Should().BeEmpty();
        f.Sink.PlayerTradeInvites.Should().BeEmpty();
    }

    [Fact]
    public async Task Request_IsMirroredInChat_AndAcceptingThereOpensTheTrade()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        RecordingNotices notices = new() { World = f.World };
        f.World.Shared.Notices.Set(notices);
        await f.EnterAsync(ConnA, "Alice", 0).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 0).ConfigureAwait(true);

        (await f.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
        RecordingNotices.Entry offer = notices.Offers.Should().ContainSingle().Which;
        offer.ConnectionId.Should().Be(ConnB, "the invited player gets the line");
        offer.Kind.Should().Be(Carbon.Contracts.Social.Notices.SystemNoticeKind.TradeInvite);
        offer.Args.Should().Equal(["Alice"]);
        offer.Lifetime.Should().Be(TimeSpan.FromSeconds(PlayerTradeTable.RequestTimeoutSeconds));
        notices.OfferedUnderWorldLock.Should().BeFalse("chat lines leave the world after the tick releases its lock");

        // Clicking Accept on the chat line answers the request like the notice above the minimap.
        offer.OnAnswer(true);
        f.Step(1);
        f.LastStatus(ConnB).Phase.Should().Be(PlayerTradePhase.Open);
        f.LastStatus(ConnA).Phase.Should().Be(PlayerTradePhase.Open);
    }

    [Fact]
    public async Task Request_RefusedInCombatAndWhileBusy()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnA, "Alice", 0).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 0).ConfigureAwait(true);

        f.Player(ConnB).LastCombatDamageTick = f.World.CurrentTick;
        (await f.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.InCombat);
        f.Step(5 * TickRate);
        (await f.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None, "five seconds after the last hit the player is out of combat");
        (await f.RequestAsync(ConnB).ConfigureAwait(true)).Should().Be(PlayerTradeResult.Busy, "one request at a time per target, and none while one waits for you");
    }

    [Fact]
    public async Task RateLimit_ThreeRequestsAMinute_AndThirtySecondCooldownAfterADecline()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnA, "Alice", 0).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 0).ConfigureAwait(true);

        (await f.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
        (await f.RespondAsync(ConnB, accept: false).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
        f.LastStatus(ConnA).Result.Should().Be(PlayerTradeResult.Declined);
        (await f.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.Cooldown, "a declined player waits 30 s to ask again");

        f.Step(30 * TickRate);
        (await f.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None, "the cooldown is over");
        (await f.CommandAsync(ConnA, f.LastStatus(ConnA).SessionId, PlayerTradeAction.Cancel).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
        (await f.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None, "a refused request (the cooldown) is not charged to the limit");
        (await f.CommandAsync(ConnA, f.LastStatus(ConnA).SessionId, PlayerTradeAction.Cancel).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
        (await f.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.RateLimited, "three requests were already sent this minute");

        f.Step(30 * TickRate);
        (await f.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None, "the oldest request left the one-minute window");
        f.LastStatus(ConnA).Phase.Should().Be(PlayerTradePhase.Requested);
    }

    [Fact]
    public async Task Request_TimesOutAfterTwentySeconds_ForBothPlayers()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnA, "Alice", 0).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 0).ConfigureAwait(true);

        (await f.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
        f.Sink.PlayerTradeInvites.Should().ContainSingle(i => i.ConnectionId == ConnB).Which.Invite.RequesterName.Should().Be("Alice");
        f.Step((20 * TickRate) - 2);
        f.World.TradeTable.Count.Should().Be(1);
        f.Step(2);
        f.World.TradeTable.Count.Should().Be(0);
        f.LastStatus(ConnA).Result.Should().Be(PlayerTradeResult.TimedOut);
        f.LastStatus(ConnB).Result.Should().Be(PlayerTradeResult.TimedOut, "the invited player's notice goes away too");
        (await f.RespondAsync(ConnB, accept: true).ConfigureAwait(true)).Should().Be(PlayerTradeResult.NotFound);
    }

    [Fact]
    public async Task Confirm_WaitsForTheCountdown_AndAnyChangeResetsLocksAndConfirms()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnA, "Alice", 50, (0, new ItemSlot(f.Log, 10))).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 50).ConfigureAwait(true);
        uint id = await f.OpenTradeAsync().ConfigureAwait(true);
        await f.OfferAsync(ConnA, id, 0, (0, f.Log, 10)).ConfigureAwait(true);
        await f.LockBothAsync(id).ConfigureAwait(true);
        f.LastStatus(ConnA).Phase.Should().Be(PlayerTradePhase.Locked);
        f.LastStatus(ConnA).ConfirmCountdownMs.Should().BeInRange(2900, 3000);

        (await f.CommandAsync(ConnA, id, PlayerTradeAction.Confirm).ConfigureAwait(true)).Should().Be(PlayerTradeResult.Invalid, "Confirm opens only after the 3 s countdown");
        f.Step(CountdownTicks);
        (await f.CommandAsync(ConnA, id, PlayerTradeAction.Confirm).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
        uint revision = f.Revision(ConnB);

        // A changes the offer while B is about to confirm: everything unlocks and the revision moves on.
        await f.OfferAsync(ConnA, id, 0, (0, f.Log, 1)).ConfigureAwait(true);
        PlayerTradeStatusSnapshot b = f.LastStatus(ConnB);
        b.Phase.Should().Be(PlayerTradePhase.Open);
        b.Consent.Should().Be(TradeConsent.None, "both locks and A's confirmation were cleared");
        b.Revision.Should().BeGreaterThan(revision);
        (await f.CommandAsync(ConnB, id, PlayerTradeAction.Lock, revision).ConfigureAwait(true)).Should().Be(PlayerTradeResult.Invalid, "a lock on the old offer is refused");

        // Locking again restarts the countdown.
        await f.LockBothAsync(id).ConfigureAwait(true);
        (await f.CommandAsync(ConnB, id, PlayerTradeAction.Confirm).ConfigureAwait(true)).Should().Be(PlayerTradeResult.Invalid);
        f.Step(CountdownTicks);
        (await f.CommandAsync(ConnA, id, PlayerTradeAction.Unlock).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
        (await f.CommandAsync(ConnB, id, PlayerTradeAction.Confirm).ConfigureAwait(true)).Should().Be(PlayerTradeResult.Invalid, "an unlock also resets the countdown");
        f.Count(ConnA, f.Log).Should().Be(10);
    }

    [Fact]
    public async Task Swap_IntoAFullBag_CancelsWithoutLoss()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnA, "Alice", 300, (0, new ItemSlot(f.Sword, 1, Durability: 50f)), (1, new ItemSlot(f.Log, 3))).ConfigureAwait(true);
        (ushort, ItemSlot)[] full = [.. Enumerable.Range(0, PlayerInventoryLayout.BagLimit).Select(i => ((ushort)i, new ItemSlot(f.Stone, 1)))];
        await f.EnterAsync(ConnB, "Bob", 10, full).ConfigureAwait(true);
        ItemSlot[] bagA = f.Bag(ConnA);
        ItemSlot[] bagB = f.Bag(ConnB);

        uint id = await f.OpenTradeAsync().ConfigureAwait(true);
        await f.OfferAsync(ConnA, id, 200, (0, f.Sword, 1), (1, f.Log, 3)).ConfigureAwait(true);
        await f.OfferAsync(ConnB, id, 0, (5, f.Stone, 1)).ConfigureAwait(true);
        await f.LockBothAndConfirmAsync(id).ConfigureAwait(true);

        f.LastStatus(ConnA).Result.Should().Be(PlayerTradeResult.NoSpace, "B frees one slot but would receive two");
        f.Bag(ConnA).Should().Equal(bagA, "nothing left A's bag");
        f.Bag(ConnB).Should().Equal(bagB, "the stone B gave is back in its slot");
        f.Player(ConnA).Wallet.Gold.Should().Be(300);
        f.Player(ConnB).Wallet.Gold.Should().Be(10);
    }

    [Fact]
    public async Task OfferedBag_IsFrozen_MovesDropsSplitsAndSortsAreRefused()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnA, "Alice", 0, (0, new ItemSlot(f.Log, 10))).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 0).ConfigureAwait(true);
        uint id = await f.OpenTradeAsync().ConfigureAwait(true);
        await f.OfferAsync(ConnA, id, 0, (0, f.Log, 10)).ConfigureAwait(true);

        (await f.RunAsync(f.World.SubmitMoveInventorySlotAsync(ConnA, 0, 4, (ushort)f.Log)).ConfigureAwait(true)).Should().Be(OpStatus.Forbidden);
        (await f.RunAsync(f.World.SubmitDropInventoryItemAsync(ConnA, 0, 10, (ushort)f.Log)).ConfigureAwait(true)).Should().Be(OpStatus.Forbidden);
        (await f.RunAsync(f.World.SubmitSplitInventorySlotAsync(ConnA, 0, 4, 5, (ushort)f.Log)).ConfigureAwait(true)).Should().Be(OpStatus.Forbidden);
        (await f.RunAsync(f.World.SubmitSortInventoryAsync(ConnA)).ConfigureAwait(true)).Should().Be(OpStatus.Forbidden);
        (await f.RunAsync(f.World.SubmitDestroyInventoryItemAsync(ConnA, 0, 10, (ushort)f.Log)).ConfigureAwait(true)).Should().Be(OpStatus.Forbidden);
        f.Bag(ConnA)[0].Should().Be(new ItemSlot(f.Log, 10));

        (await f.CommandAsync(ConnA, id, PlayerTradeAction.Cancel).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
        (await f.RunAsync(f.World.SubmitMoveInventorySlotAsync(ConnA, 0, 4, (ushort)f.Log)).ConfigureAwait(true)).Should().Be(OpStatus.Ok, "the bag thaws once the trade ends");
    }

    [Fact]
    public async Task QuitInCombat_LingeringPlayer_HasTheTradeCancelledAndGetsNoNewOne()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnA, "Alice", 90).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 40).ConfigureAwait(true);
        _ = await f.OpenTradeAsync().ConfigureAwait(true);
        PlayerState bob = f.Player(ConnB);
        ulong bobNetworkId = bob.Session.PlayerNetworkId;
        bob.LastCombatDamageTick = f.World.CurrentTick;

        f.World.LeaveWorld(ConnB).Should().BeTrue();
        f.Step(1);

        bob.IsLingering.Should().BeTrue();
        f.LastStatus(ConnA).Result.Should().Be(PlayerTradeResult.Disconnected);
        f.World.TradeTable.Count.Should().Be(0);
        f.Step(6 * 30);
        (await f.RunTradeAsync(f.World.PlayerTrade.SubmitTradeRequestAsync(ConnA, bobNetworkId)).ConfigureAwait(true))
            .Should().Be(PlayerTradeResult.Busy);
    }

    [Fact]
    public async Task Disconnect_MidTrade_CancelsAndRollsBack()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnA, "Alice", 90, (0, new ItemSlot(f.Log, 10))).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 40, (3, new ItemSlot(f.Stone, 7))).ConfigureAwait(true);
        uint id = await f.OpenTradeAsync().ConfigureAwait(true);
        await f.OfferAsync(ConnA, id, 90, (0, f.Log, 10)).ConfigureAwait(true);
        await f.OfferAsync(ConnB, id, 40, (3, f.Stone, 7)).ConfigureAwait(true);
        await f.LockBothAsync(id).ConfigureAwait(true);
        f.Step(CountdownTicks);
        (await f.CommandAsync(ConnA, id, PlayerTradeAction.Confirm).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);

        f.World.LeaveWorld(ConnB).Should().BeTrue();
        f.Step(1);

        f.LastStatus(ConnA).Result.Should().Be(PlayerTradeResult.Disconnected);
        f.World.TradeTable.Count.Should().Be(0);
        f.Count(ConnA, f.Log).Should().Be(10);
        f.Player(ConnA).Wallet.Gold.Should().Be(90);
        (await f.CommandAsync(ConnA, id, PlayerTradeAction.Confirm).ConfigureAwait(true)).Should().Be(PlayerTradeResult.NotFound);

        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        CharacterRecord? saved = await f.Characters.FindByIdAsync(f.CharacterId(ConnB)).ConfigureAwait(true);
        saved.Should().NotBeNull();
        saved!.Gold.Should().Be(40, "B left with their gold");
        InventoryContainer savedBag = new(PlayerInventoryLayout.TotalCapacity);
        InventoryBinaryCodec.TryDeserializeInto(saved.InventoryBlob, savedBag).Should().BeTrue();
        savedBag.GetSlot(3).Should().Be(new ItemSlot(f.Stone, 7), "and with their stones");
    }

    [Fact]
    public async Task Gold_IsCappedByBalanceAndByTheReceiversCap()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnA, "Alice", 1_000).ConfigureAwait(true);
        long cap = f.Economy.Config.Currencies.GoldCap;
        await f.EnterAsync(ConnB, "Bob", cap - 100).ConfigureAwait(true);
        uint id = await f.OpenTradeAsync().ConfigureAwait(true);

        (await f.OfferAsync(ConnA, id, 1_001).ConfigureAwait(true)).Should().Be(PlayerTradeResult.GoldLimit, "no one offers more gold than they hold");
        (await f.OfferAsync(ConnA, id, 500).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
        await f.LockBothAndConfirmAsync(id).ConfigureAwait(true);

        f.LastStatus(ConnB).Result.Should().Be(PlayerTradeResult.GoldLimit, "500 gold would take B above the cap");
        f.Player(ConnA).Wallet.Gold.Should().Be(1_000);
        f.Player(ConnB).Wallet.Gold.Should().Be(cap - 100);
    }

    [Fact]
    public async Task OfferedItem_ChangedBeforeTheSwap_CancelsWithoutLoss()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnA, "Alice", 0, (0, new ItemSlot(f.Sword, 1, Durability: 60f))).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 0).ConfigureAwait(true);
        uint id = await f.OpenTradeAsync().ConfigureAwait(true);
        await f.OfferAsync(ConnA, id, 0, (0, f.Sword, 1)).ConfigureAwait(true);
        await f.LockBothAsync(id).ConfigureAwait(true);
        f.Step(CountdownTicks);

        // Worn by a swing that slipped through (wear is not an inventory command): the offered sword is not this sword.
        f.Player(ConnA).Inventory.SetSlot(0, new ItemSlot(f.Sword, 1, Durability: 59f));
        await f.ConfirmBothAsync(id).ConfigureAwait(true);

        f.LastStatus(ConnA).Result.Should().Be(PlayerTradeResult.OfferChanged);
        f.Count(ConnA, f.Sword).Should().Be(1);
        f.Count(ConnB, f.Sword).Should().Be(0);
    }

    [Fact]
    public async Task Swap_WhenAGoldStepFailsAfterTheChecks_RestoresBothBagsAndEveryCoin()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnA, "Alice", 300, (0, new ItemSlot(f.Sword, 1, Durability: 50f, UpgradeLevel: 4))).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 200, (2, new ItemSlot(f.Log, 30))).ConfigureAwait(true);
        ItemSlot[] bagA = f.Bag(ConnA);
        ItemSlot[] bagB = f.Bag(ConnB);
        uint id = await f.OpenTradeAsync().ConfigureAwait(true);
        await f.OfferAsync(ConnA, id, 100, (0, f.Sword, 1)).ConfigureAwait(true);
        await f.OfferAsync(ConnB, id, 150, (2, f.Log, 30)).ConfigureAwait(true);

        // Room kept free under A's cap after the checks' own arithmetic: A's credit is refused when both spends went through.
        Carbon.Economy.Currency.Wallet walletA = f.Player(ConnA).Wallet;
        walletA.ReserveGold(walletA.GoldCap - walletA.Gold);
        await f.LockBothAndConfirmAsync(id).ConfigureAwait(true);

        f.LastStatus(ConnA).Result.Should().Be(PlayerTradeResult.GoldLimit);
        f.Bag(ConnA).Should().Equal(bagA, "the sword went back to A");
        f.Bag(ConnB).Should().Equal(bagB, "the logs went back to B");
        f.Player(ConnA).Wallet.Gold.Should().Be(300, "A's spent gold was refunded");
        f.Player(ConnB).Wallet.Gold.Should().Be(200, "B's spent gold was refunded");
        f.World.TradeTable.Count.Should().Be(0);
    }

    [Fact]
    public async Task OfferedFood_EatenBeforeTheSwap_CancelsWithoutLoss()
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        uint meat = f.Economy.Items.ResolveId("roast_meat");
        await f.EnterAsync(ConnA, "Alice", 0, (0, new ItemSlot(meat, 5))).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 0, (1, new ItemSlot(f.Log, 3))).ConfigureAwait(true);
        uint id = await f.OpenTradeAsync().ConfigureAwait(true);
        await f.OfferAsync(ConnA, id, 0, (0, meat, 5)).ConfigureAwait(true);
        await f.OfferAsync(ConnB, id, 0, (1, f.Log, 3)).ConfigureAwait(true);
        await f.LockBothAsync(id).ConfigureAwait(true);
        f.Step(CountdownTicks);

        // Eating is not a bag command, so the freeze does not stop it; the swap's re-check is the backstop (ADR-059 D3).
        f.Player(ConnA).Inventory.TryConsumeOne(0, out _).Should().BeTrue();
        await f.ConfirmBothAsync(id).ConfigureAwait(true);

        f.LastStatus(ConnB).Result.Should().Be(PlayerTradeResult.OfferChanged);
        f.Count(ConnA, meat).Should().Be(4, "only the eaten one is gone");
        f.Count(ConnB, meat).Should().Be(0);
        f.Count(ConnB, f.Log).Should().Be(3, "B keeps the logs");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(1337)]
    public async Task ConcurrentCommands_NeverCreateOrDestroyItemsOrGold(int seed)
    {
        using Fixture f = await Fixture.CreateAsync().ConfigureAwait(true);
        await f.EnterAsync(ConnA, "Alice", 700, (0, new ItemSlot(f.Log, 30)), (1, new ItemSlot(f.Sword, 1, Durability: 80f, UpgradeLevel: 3)), (2, new ItemSlot(f.Stone, 12))).ConfigureAwait(true);
        await f.EnterAsync(ConnB, "Bob", 400, (0, new ItemSlot(f.Stone, 20)), (4, new ItemSlot(f.Log, 9)), (5, new ItemSlot(f.Sword, 1, Durability: 20f))).ConfigureAwait(true);
        Dictionary<uint, long> totals = f.ItemTotals();
        long gold = f.Player(ConnA).Wallet.Gold + f.Player(ConnB).Wallet.Gold;
        Random rng = new(seed);
        int completed = 0;

        for (int round = 0; round < 12; round++)
        {
            // Open a trade (the requester alternates, so neither hits the three-a-minute limit) and make random offers.
            ulong opener = round % 2 == 0 ? ConnA : ConnB;
            ulong invited = opener == ConnA ? ConnB : ConnA;
            (await f.RequestAsync(opener).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
            (await f.RespondAsync(invited, accept: true).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
            uint id = f.SessionId(opener);
            _ = await f.RandomOfferAsync(ConnA, id, rng).ConfigureAwait(true);
            _ = await f.RandomOfferAsync(ConnB, id, rng).ConfigureAwait(true);
            _ = await f.CommandAsync(ConnA, id, PlayerTradeAction.Lock).ConfigureAwait(true);
            _ = await f.CommandAsync(ConnB, id, PlayerTradeAction.Lock).ConfigureAwait(true);
            f.Step(CountdownTicks);

            // Both confirmations race random interference from both players in one tick, in random order.
            uint revision = f.Revision(ConnA);
            List<Func<ValueTask<WorldMutationOutcome>>> burst =
            [
                () => f.World.PlayerTrade.SubmitTradeCommandAsync(ConnA, id, PlayerTradeAction.Confirm, revision),
                () => f.World.PlayerTrade.SubmitTradeCommandAsync(ConnB, id, PlayerTradeAction.Confirm, revision),
            ];
            int interference = rng.Next(4) == 0 ? 0 : rng.Next(1, 5);
            for (int i = 0; i < interference; i++)
            {
                ulong me = rng.Next(2) == 0 ? ConnA : ConnB;
                ushort slot = (ushort)rng.Next(0, 8);
                ushort to = (ushort)rng.Next(0, 12);
                ItemSlot live = f.Bag(me)[slot];
                int pick = rng.Next(6);
                burst.Add(pick switch
                {
                    0 => () => f.World.PlayerTrade.SubmitTradeOfferAsync(me, id, rng.Next(0, 200), live.IsEmpty ? [] : [slot], live.IsEmpty ? [] : [(ushort)live.ItemId], live.IsEmpty ? [] : [1]),
                    1 => () => f.World.SubmitMoveInventorySlotAsync(me, slot, to, (ushort)live.ItemId),
                    2 => () => f.World.SubmitSplitInventorySlotAsync(me, slot, to, 1, (ushort)live.ItemId),
                    3 => () => f.World.PlayerTrade.SubmitTradeCommandAsync(me, id, PlayerTradeAction.Unlock, revision),
                    4 => () => f.World.PlayerTrade.SubmitTradeCommandAsync(me, id, PlayerTradeAction.Confirm, revision),
                    _ => () => f.World.PlayerTrade.SubmitTradeCommandAsync(me, id, PlayerTradeAction.Cancel, revision),
                });
            }

            List<Task<WorldMutationOutcome>> pending = [.. burst.OrderBy(_ => rng.Next()).Select(static submit => submit().AsTask())];
            f.Step(1);
            await Task.WhenAll(pending).ConfigureAwait(true);
            if (f.SessionId(ConnA) is uint left and not 0U)
            {
                _ = await f.CommandAsync(ConnA, left, PlayerTradeAction.Cancel).ConfigureAwait(true);
            }

            completed += f.Sink.PlayerTradeStatuses.Count(s => s.ConnectionId == ConnA && s.Status.Result == PlayerTradeResult.Completed);
            f.Sink.PlayerTradeStatuses.Clear();
            f.World.TradeTable.Count.Should().Be(0);
            f.ItemTotals().Should().Equal(totals, $"no item is created or destroyed (seed {seed}, round {round})");
            (f.Player(ConnA).Wallet.Gold + f.Player(ConnB).Wallet.Gold).Should().Be(gold, $"no gold is created or destroyed (seed {seed}, round {round})");
            f.InstanceIdsAreUnique().Should().BeTrue();
            f.Step(30 * TickRate);
        }

        completed.Should().BeGreaterThan(0, "some rounds have no interference, so the swap itself is exercised");
    }

    private sealed class RecordingNotices : Carbon.Abstractions.Chat.ISystemNoticeService, Carbon.Abstractions.Chat.IChatBlockList
    {
        public List<Entry> Offers { get; } = [];

        public HashSet<(ulong ConnectionId, string Name)> Blocked { get; } = [];

        public bool IsBlocking(ulong connectionId, string name) => this.Blocked.Contains((connectionId, name));

        public AuthoritativeWorld? World { get; init; }

        public bool OfferedUnderWorldLock { get; private set; }

        public void Notify(ulong connectionId, Carbon.Contracts.Social.Notices.SystemNoticeKind kind, params string[] args)
        {
        }

        public void Announce(string text)
        {
        }

        public uint Offer(ulong connectionId, Carbon.Contracts.Social.Notices.SystemNoticeKind kind, TimeSpan lifetime, Action<bool> onAnswer, params string[] args)
        {
            this.OfferedUnderWorldLock |= this.World?.IsLockHeldByCurrentThread == true;
            this.Offers.Add(new Entry(connectionId, kind, lifetime, onAnswer, args));
            return (uint)this.Offers.Count;
        }

        public sealed record Entry(ulong ConnectionId, Carbon.Contracts.Social.Notices.SystemNoticeKind Kind, TimeSpan Lifetime, Action<bool> OnAnswer, string[] Args);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string _dbPath;
        private readonly Dictionary<ulong, Guid> _characters = [];

        private Fixture(string dbPath, SqliteConnectionFactory factory, GameEconomy economy)
        {
            _dbPath = dbPath;
            this.Factory = factory;
            this.Economy = economy;
            this.Characters = new SqlCharacterStore(new SqliteDatabase(factory));
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                TickRate = TickRate,
                ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(factory)),
                CharacterStore = this.Characters,
                WorldRows = new InMemoryWorldRowsStore(characters: this.Characters, chunks: new SqlChunkDeltaStore(new SqliteDatabase(factory))),
                Economy = economy,
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
        }

        public RecordingOutboundSink Sink { get; } = new();

        public SqliteConnectionFactory Factory { get; }

        public GameEconomy Economy { get; }

        public SqlCharacterStore Characters { get; }

        public AuthoritativeWorld World { get; }

        public uint Log => this.Economy.Items.ResolveId("wood_log");

        public uint Stone => this.Economy.Items.ResolveId("stone_chunk");

        public uint Sword => this.Economy.Items.ResolveId("iron_sword");

        public static async Task<Fixture> CreateAsync()
        {
            string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-p2p-trade-test-{Guid.NewGuid():N}.db");
            SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
            Fixture fixture = new(dbPath, factory, economy);
            await fixture.World.InitializeFromStoreAsync().ConfigureAwait(true);
            return fixture;
        }

        public async Task EnterAsync(ulong conn, string name, long gold, params (ushort Slot, ItemSlot Item)[] items)
        {
            Guid accountId = Guid.NewGuid();
            (await new SqlAccountStore(new SqliteDatabase(this.Factory)).TryCreateAsync(new AccountRecord(accountId, name.ToLowerInvariant(), name.ToUpperInvariant(), new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false)).ConfigureAwait(true))
                .Should().BeTrue();
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            foreach ((ushort slot, ItemSlot item) in items)
            {
                bag.SetSlot(slot, item);
            }

            CharacterRecord record = new(
                Guid.NewGuid(),
                accountId,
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
            this.World.TryEnterWorld(conn, record).Status.Should().Be(OpStatus.Ok);
            _characters[conn] = record.Id;
            this.Step(2);
        }

        public Guid CharacterId(ulong conn) => _characters[conn];

        public PlayerState Player(ulong conn)
        {
            this.World.Players.TryGetByConnection(conn, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        /// <summary>Puts B on A's position plus <paramref name="tilesEast"/> tiles.</summary>
        public void PlaceB(float tilesEast)
        {
            Vector2 a = this.World.Simulation.Entities.GetTransform(this.Player(ConnA).Entity).Position;
            this.World.Simulation.Entities.SetTransform(this.Player(ConnB).Entity, new Transform2D(a + new Vector2(tilesEast * 32f, 0f)));
        }

        public async Task<PlayerTradeResult> RequestAsync(ulong from)
        {
            ulong other = from == ConnA ? ConnB : ConnA;
            return await this.RunTradeAsync(this.World.PlayerTrade.SubmitTradeRequestAsync(from, this.Player(other).Session.PlayerNetworkId)).ConfigureAwait(true);
        }

        public async Task<PlayerTradeResult> RespondAsync(ulong from, bool accept)
        {
            ulong other = from == ConnA ? ConnB : ConnA;
            return await this.RunTradeAsync(this.World.PlayerTrade.SubmitTradeRespondAsync(from, this.Player(other).Session.PlayerNetworkId, accept)).ConfigureAwait(true);
        }

        public async Task<uint> OpenTradeAsync()
        {
            (await this.RequestAsync(ConnA).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
            (await this.RespondAsync(ConnB, accept: true).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
            PlayerTradeStatusSnapshot status = this.LastStatus(ConnB);
            status.Phase.Should().Be(PlayerTradePhase.Open);
            return status.SessionId;
        }

        public Task<PlayerTradeResult> OfferAsync(ulong conn, uint id, long gold, params (ushort Slot, uint ItemId, int Quantity)[] lines) =>
            this.RunTradeAsync(this.World.PlayerTrade.SubmitTradeOfferAsync(
                conn,
                id,
                gold,
                [.. lines.Select(static l => l.Slot)],
                [.. lines.Select(static l => (ushort)l.ItemId)],
                [.. lines.Select(static l => (ushort)l.Quantity)]));

        public Task<PlayerTradeResult> CommandAsync(ulong conn, uint id, PlayerTradeAction action, uint? revision = null) =>
            this.RunTradeAsync(this.World.PlayerTrade.SubmitTradeCommandAsync(conn, id, action, revision ?? this.Revision(conn)));

        public async Task LockBothAsync(uint id)
        {
            (await this.CommandAsync(ConnA, id, PlayerTradeAction.Lock).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
            (await this.CommandAsync(ConnB, id, PlayerTradeAction.Lock).ConfigureAwait(true)).Should().Be(PlayerTradeResult.None);
        }

        public async Task ConfirmBothAsync(uint id)
        {
            _ = await this.CommandAsync(ConnA, id, PlayerTradeAction.Confirm).ConfigureAwait(true);
            _ = await this.CommandAsync(ConnB, id, PlayerTradeAction.Confirm).ConfigureAwait(true);
        }

        public async Task LockBothAndConfirmAsync(uint id)
        {
            await this.LockBothAsync(id).ConfigureAwait(true);
            this.Step(CountdownTicks);
            await this.ConfirmBothAsync(id).ConfigureAwait(true);
        }

        public async Task<PlayerTradeResult> RunTradeAsync(ValueTask<WorldMutationOutcome> pending)
        {
            this.World.StepFixedTick();
            WorldMutationOutcome outcome = await pending.ConfigureAwait(true);
            outcome.Status.Should().Be(OpStatus.Ok, "the queue takes every trade command; the result travels in the status");
            return (PlayerTradeResult)outcome.Revision;
        }

        public async Task<OpStatus> RunAsync(ValueTask<WorldMutationOutcome> pending)
        {
            this.World.StepFixedTick();
            return (await pending.ConfigureAwait(true)).Status;
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public PlayerTradeStatusSnapshot LastStatus(ulong conn) =>
            this.Sink.PlayerTradeStatuses.Last(s => s.ConnectionId == conn).Status;

        public uint SessionId(ulong conn) =>
            this.World.TradeTable.TryGet(conn, out ActivePlayerTrade? session) ? session.Id : 0U;

        public uint Revision(ulong conn) =>
            this.World.TradeTable.TryGet(conn, out ActivePlayerTrade? session) ? session.Agreement.Revision : 0U;

        public ItemSlot[] Bag(ulong conn) => this.Player(conn).Inventory.Slots[..PlayerInventoryLayout.BagLimit].ToArray();

        public int Count(ulong conn, uint itemId) => this.Bag(conn).Where(s => s.ItemId == itemId).Sum(static s => s.Quantity);

        public async Task<PlayerTradeResult> RandomOfferAsync(ulong conn, uint id, Random rng)
        {
            ItemSlot[] bag = this.Bag(conn);
            List<(ushort Slot, uint ItemId, int Quantity)> lines = [];
            foreach (int slot in Enumerable.Range(0, 8).OrderBy(_ => rng.Next()).Take(rng.Next(0, 3)))
            {
                if (!bag[slot].IsEmpty)
                {
                    lines.Add(((ushort)slot, bag[slot].ItemId, rng.Next(1, bag[slot].Quantity + 1)));
                }
            }

            return await this.OfferAsync(conn, id, rng.Next(0, 150), [.. lines]).ConfigureAwait(true);
        }

        public bool InstanceIdsAreUnique()
        {
            List<ulong> ids = [.. new[] { ConnA, ConnB }.SelectMany(c => this.Player(c).Inventory.Slots.ToArray()).Where(static s => s.InstanceId != 0).Select(static s => s.InstanceId)];
            return ids.Count == ids.Distinct().Count();
        }

        public Dictionary<uint, long> ItemTotals()
        {
            Dictionary<uint, long> totals = [];
            foreach (ulong conn in new[] { ConnA, ConnB })
            {
                foreach (ItemSlot s in this.Player(conn).Inventory.Slots)
                {
                    if (!s.IsEmpty)
                    {
                        totals[s.ItemId] = totals.GetValueOrDefault(s.ItemId) + s.Quantity;
                    }
                }
            }

            return totals;
        }

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            try
            {
                File.Delete(_dbPath);
            }
            catch (IOException)
            {
            }
        }
    }
}
