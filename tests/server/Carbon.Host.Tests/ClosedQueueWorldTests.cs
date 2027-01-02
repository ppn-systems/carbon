// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Abstractions.World.Activities;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A request that arrives after its world closed is answered by every queue: no tick will run it.</summary>
public sealed class ClosedQueueWorldTests
{
    private const ulong Connection = 9401UL;

    [Fact]
    public async Task RunAsync_AfterTheTickQueueClosed_AnswersTheRefusalWithoutRunning()
    {
        WorldTickQueue queue = new();
        queue.FailAll(OpStatus.Conflict);
        bool ran = false;

        OpStatus answer = await Answer(queue.RunAsync(() =>
        {
            ran = true;
            return OpStatus.Ok;
        })).ConfigureAwait(true);

        answer.Should().Be(OpStatus.Conflict);
        ran.Should().BeFalse();
    }

    [Fact]
    public async Task SubmitLuckyWheelSpin_AfterTheWorldClosed_IsRefused()
    {
        WorldFeatures parts = Closed();

        LuckyWheelSpinReceipt receipt = await Answer(parts.LuckyWheel.SubmitLuckyWheelSpinAsync(Connection, 1UL, 1).AsTask()).ConfigureAwait(true);

        receipt.Status.Should().Be(OpStatus.Conflict);
        receipt.Error.Should().Be(LuckyWheelError.InvalidRequest);
    }

    [Fact]
    public async Task SubmitAdminAction_AfterTheWorldClosed_IsRefused()
    {
        WorldFeatures parts = Closed();

        WorldAdminOutcome outcome = await Answer(parts.Admin.SubmitAdminActionAsync(
            new WorldAdminRequest(WorldAdminActionKind.SetTime, Connection)).AsTask()).ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.Conflict);
    }

    [Fact]
    public async Task CollectNearbyPlayers_AfterTheWorldClosed_FindsNobody()
    {
        WorldFeatures parts = Closed();
        List<ulong> nearby = [];

        bool found = await Answer(parts.Chat.CollectNearbyPlayersAsync(Connection, 100f, nearby).AsTask()).ConfigureAwait(true);

        found.Should().BeFalse();
        nearby.Should().BeEmpty();
    }

    [Fact]
    public async Task TryChargeDiamonds_AfterTheWorldClosed_ChargesNothing()
    {
        WorldFeatures parts = Closed();

        (await Answer(parts.Chat.TryChargeDiamondsAsync(Connection, 5L).AsTask()).ConfigureAwait(true)).Should().BeFalse();
        (await Answer(parts.Chat.TryChargeGoldAsync(Connection, 5L).AsTask()).ConfigureAwait(true)).Should().BeFalse();
    }

    [Fact]
    public async Task ClaimTowerReward_AfterTheWorldClosed_PaysNothingAndKeepsItWaiting()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.WaitingAsync(hero, 5, new TowerProgressRecord(0, 40L, null)).ConfigureAwait(true);
        long gold = f.State(hero).Wallet.Gold;
        f.Town.FailPendingCommands();

        TowerStatusSnapshot reply = await Answer(f.SendAsync(hero, WorldAsks.Tower.Claim)).ConfigureAwait(true);

        reply.Error.Should().Be(TowerError.Unavailable);
        f.State(hero).Wallet.Gold.Should().Be(gold);
        (await f.Store.LoadAsync(hero.Record.Id).ConfigureAwait(true)).WaitingGold.Should().Be(40L, "what was not paid still waits");
    }

    private static WorldFeatures Closed()
    {
        AuthoritativeWorld world = TestWorld.Create(new RecordingSink(), d => d with { Time = new ManualClock(ManualClock.DefaultStart) });
        world.FailPendingCommands();
        return WorldProbe.Parts(world);
    }

    private static Task<T> Answer<T>(Task<T> task) => Eventually.CompletesAsync(task, "a closed world answers what it is asked");
}
