// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Economy.Fishing;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The contest the server judges (ADR-208).</summary>
public sealed partial class FishingWorldTests
{
    [Fact]
    public void Strike_SendsTheAnglerTheContest_AndTheFishInNoMessageBeforeItIsLanded()
    {
        Fixture f = new(partner: true);
        FishFight fight = f.Strike();

        f.Sink.FishFights.Should().ContainSingle().Which.Should().Be((Conn, fight.Setup));
        f.Step(2 * TickRate);
        fight.FishId.Should().NotBe(0U);
        f.Sink.FishingStatuses.Should().OnlyContain(status => status.ItemId == 0U);
        f.Sink.AnglersSeen.Should().OnlyContain(seen => seen.ItemId == 0);
        f.Sink.SlotChanges.Should().BeEmpty();
        f.Sink.Spawns.Should().NotContain(spawn => spawn.Snapshot.Kind == EntityKind.LootDrop);
    }

    [Fact]
    public void HonestBatches_LandTheFishThatWasRolled_AndSayWhetherItWasPerfect()
    {
        Fixture f = new();
        FishFight fight = f.Strike();

        f.LandFish();

        f.LastStatus().Should().Be((FishingPhase.Caught, fight.FishId));
        f.FishInBag().Should().Be(1);
        f.Sink.PerfectCatches.Should().HaveCount(fight.State.IsPerfect ? 1 : 0);
        f.World.TryPlayFishFight(Conn, fight.State.Step, 1, 1UL).Should().Be(OpStatus.NotFound, "the contest is over");
    }

    [Fact]
    public void ABatchFurtherAheadThanHalfASecond_IsRefusedAndChangesNothing()
    {
        Fixture f = new();
        FishFight fight = f.Strike();

        f.World.TryPlayFishFight(Conn, 0, 17, 0UL).Should().Be(OpStatus.Conflict, "one tick passed, so 16 steps may be taken");

        fight.State.Step.Should().Be(0);
        f.World.TryPlayFishFight(Conn, 0, 16, 0UL).Should().Be(OpStatus.Ok);
        fight.State.Step.Should().Be(16);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void ABatchThatDoesNotFollowTheLastOne_IsRefusedAndChangesNothing(int off)
    {
        Fixture f = new();
        FishFight fight = f.Strike();
        f.World.TryPlayFishFight(Conn, 0, 5, 0UL).Should().Be(OpStatus.Ok);

        f.World.TryPlayFishFight(Conn, 5 + off, 5, 0UL).Should().Be(OpStatus.Invalid);

        fight.State.Step.Should().Be(5);
    }

    [Fact]
    public void ABatchThatComesTooLate_LosesTheFish()
    {
        Fixture f = new(partner: true);
        FishFight fight = f.Strike();
        // Past three seconds behind, and the batch arrives before the tick has looked again.
        while (fight.Elapsed(f.World.CurrentTick, TickRate) <= 3 * TickRate)
        {
            f.Step(1);
        }

        f.World.TryPlayFishFight(Conn, 0, 1, 1UL).Should().Be(OpStatus.NotFound);
        f.Step(1);

        f.LastStatus().Phase.Should().Be(FishingPhase.Lost);
        f.FishInBag().Should().Be(0);
    }

    [Fact]
    public void AnAnglerWhoStopsSending_LosesTheFishAfterThreeSeconds()
    {
        Fixture f = new(partner: true);
        _ = f.Strike();
        f.Step((3 * TickRate) - 2);
        f.LastStatus().Phase.Should().Be(FishingPhase.Fighting);

        f.Step(5);

        f.Statuses().Should().Equal(FishingPhase.Waiting, FishingPhase.Bite, FishingPhase.Fighting, FishingPhase.Lost);
        f.Sink.AnglersSeen.Select(seen => seen.Cast).Should().Equal(SeenCast.Thrown, SeenCast.Fighting, SeenCast.GotAway);
        f.Slot(0).Durability.Should().Be(60f, "a lost fish wears nothing");
    }

    [Fact]
    public void NeverHolding_LosesTheFish()
    {
        Fixture f = new();
        FishFight fight = f.Strike();

        while (f.Hero.Fishing.Phase == FishingPhase.Fighting)
        {
            f.World.TryPlayFishFight(Conn, fight.State.Step, WorldActions.FightBatchTicks, 0UL).Should().Be(OpStatus.Ok);
            f.Step(WorldActions.FightBatchTicks);
        }

        f.LastStatus().Should().Be((FishingPhase.Lost, 0U));
        f.FishInBag().Should().Be(0);
    }

    [Fact]
    public void AContestPastItsLongest_IsLost()
    {
        // A gauge that starts nearly full and drains slowly is still not empty when the ten seconds are up.
        string slow = File.ReadAllText(Path.Combine(s_configDir, FishingTable.FileName))
            .Replace("\"gaugeStart\": 0.3", "\"gaugeStart\": 0.9", StringComparison.Ordinal)
            .Replace("\"drainSeconds\": 6", "\"drainSeconds\": 30", StringComparison.Ordinal)
            .Replace("\"fillSeconds\": 6", "\"fillSeconds\": 30", StringComparison.Ordinal)
            .Replace("\"longestSeconds\": 40", "\"longestSeconds\": 10", StringComparison.Ordinal);
        Fixture f = new(fishingJson: slow);
        FishFight fight = f.Strike();

        while (f.Hero.Fishing.Phase == FishingPhase.Fighting)
        {
            f.World.TryPlayFishFight(Conn, fight.State.Step, WorldActions.FightBatchTicks, 0UL).Should().Be(OpStatus.Ok);
            f.Step(WorldActions.FightBatchTicks);
        }

        fight.State.Step.Should().Be(10 * TickRate);
        fight.State.Gauge.Should().BePositive("it was time, not the gauge, that ran out");
        f.LastStatus().Phase.Should().Be(FishingPhase.Lost);
    }

    [Theory]
    [InlineData("none")]
    [InlineData("waiting")]
    [InlineData("biting")]
    public void StepsWithoutAContest_AreRefused(string when)
    {
        Fixture f = new();
        if (when != "none")
        {
            f.Cast().Should().Be(OpStatus.Ok);
        }

        if (when == "biting")
        {
            f.StepToBite();
        }

        FishingPhase before = f.Hero.Fishing.Phase;
        f.World.TryPlayFishFight(Conn, 0, 1, 1UL).Should().Be(OpStatus.NotFound);
        f.Hero.Fishing.Phase.Should().Be(before);
    }

    [Theory]
    [InlineData("move")]
    [InlineData("hotbar")]
    [InlineData("rod_moved")]
    [InlineData("hit")]
    [InlineData("death")]
    [InlineData("leave")]
    [InlineData("trade")]
    public void AContestBrokenOff_EndsWithoutAFish(string cause)
    {
        Fixture f = new(partner: cause == "trade");
        _ = f.Strike();

        switch (cause)
        {
            case "move":
                for (uint i = 0; i < 10; i++)
                {
                    f.World.EnqueueMoveInput(Conn, i + 1, new Vector2(0f, 1f), sprint: false);
                    f.World.StepFixedTick();
                }

                break;
            case "hotbar":
                f.World.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);
                break;
            case "rod_moved":
                f.World.TryMoveInventorySlot(Conn, 0, 20, f.RodId).Should().Be(OpStatus.Ok);
                break;
            case "hit":
                f.SetHealth(f.Health() - 1f);
                break;
            case "death":
                f.Hero.IsDead = true;
                break;
            case "leave":
                f.World.LeaveWorld(Conn).Should().BeTrue();
                break;
            default:
                f.OpenTrade();
                break;
        }

        f.Step(1);
        f.World.TryPlayFishFight(Conn, 0, 1, 1UL).Should().NotBe(OpStatus.Ok);

        f.Statuses().Should().NotContain(FishingPhase.Caught);
        f.Sink.SlotChanges.Should().NotContain(c => s_fishIds.Contains(c.ItemId));
        if (cause != "leave")
        {
            f.LastStatus().Phase.Should().Be(FishingPhase.Cancelled);
        }
    }

    [Fact]
    public void WhoeverArrivesDuringAContest_SeesTheFightAndNoBite()
    {
        Fixture f = new(partner: true);
        f.MovePartner(FarTiles);
        f.Step(2);
        _ = f.Strike();

        f.MovePartner(0);
        f.Step(3);

        f.Sink.AnglersSeen.Select(seen => (seen.Cast, seen.ItemId)).Should().Equal((SeenCast.Fighting, 0));
    }

    [Fact]
    public void EightContestsPlayedAtOnce_AllocateNothingInATick()
    {
        Fixture f = new(anglers: 8, sink: new TestSinks());
        f.Step(1800);
        ulong[] anglers = [.. f.Anglers];
        foreach (ulong connection in anglers)
        {
            f.World.TryFishingCast(connection, f.WaterX, f.StandY).Should().Be(OpStatus.Ok);
        }

        for (int i = 0; i < 13 * TickRate && anglers.Any(c => f.PhaseOf(c) != FishingPhase.Fighting); i++)
        {
            f.Step(1);
            foreach (ulong connection in anglers)
            {
                if (f.PhaseOf(connection) == FishingPhase.Bite)
                {
                    f.World.TryFishingReel(connection).Should().Be(OpStatus.Ok);
                }
                else if (f.PhaseOf(connection) == FishingPhase.Fighting)
                {
                    _ = f.World.TryPlayFishFight(connection, f.StepOf(connection), 1, 1UL);
                }
            }
        }

        int[] steps = [.. anglers.Select(f.StepOf)];
        AllocationResult window = AllocationProbe.Measure(30, warmupIterations: 0, _ =>
        {
            foreach (ulong connection in anglers)
            {
                f.World.TryPlayFishFight(connection, f.StepOf(connection), 1, 1UL);
            }

            f.World.StepFixedTick();
        });

        anglers.Select(f.StepOf).Should().NotEqual(steps, "the contests were played while measured");
        window.BytesPerIteration.Should().BeLessThanOrEqualTo(
            ServerTickAllocationTests.MaxBytesPerTick, string.Create(CultureInfo.InvariantCulture, $"playing eight contests must not allocate ({window})"));
    }

    private sealed partial class Fixture
    {
        /// <summary>Casts, waits for the bite and strikes, and sends what the strike says.</summary>
        public FishFight Strike()
        {
            this.Cast().Should().Be(OpStatus.Ok);
            this.StepToBite();
            this.World.TryFishingReel(Conn).Should().Be(OpStatus.Ok);
            this.Step(1);
            return this.Hero.Fishing.Fight!;
        }

        public FishingPhase PhaseOf(ulong connection)
        {
            this.World.Players.TryGetByConnection(connection, out Application.World.Players.PlayerState? angler).Should().BeTrue();
            return angler!.Fishing.Phase;
        }

        // No assertion here: it is read while allocations are measured.
        public int StepOf(ulong connection)
        {
            _ = this.World.Players.TryGetByConnection(connection, out Application.World.Players.PlayerState? angler);
            return angler!.Fishing.Fight?.State.Step ?? 0;
        }
    }
}
