// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Rift;
using Carbon.Application.World.Rift.Runs;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Items.Rift;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The stages of a rift run, without a world.</summary>
public sealed class RiftRunStageTests
{
    private const ushort TickRate = 10;
    private const int RunSeconds = 100;
    private const ulong Start = 1_000UL;
    private const ulong LastBlow = RiftRules.LastBlowSeconds * TickRate;
    private const ulong Break = RiftRules.BreakSeconds * TickRate;
    private const ulong Farewell = RiftRules.FarewellSeconds * TickRate;
    private const ulong Clock = RunSeconds * TickRate;

    [Fact]
    public void Begin_AsksForTheFirstRoomAtOnce_ButNotBeforeAMemberIsThere()
    {
        RiftRun run = Started();

        run.Advance(Start, anyPresent: false).Should().Be(RiftDue.Nothing);
        run.Advance(Start + 1UL, anyPresent: true).Should().Be(RiftDue.OpenRoom);

        run.Stage.Should().Be(RiftStage.Fighting);
        run.NamedRoom.Should().Be(0);
    }

    [Fact]
    public void ClearedRoom_IsWatched_ThenLeft_AndTheNextOneOpensAfterTheBreak()
    {
        RiftRun run = Fighting();
        ulong kill = Start + 50UL;

        run.Advance(kill, anyPresent: true).Should().Be(RiftDue.Nothing);

        run.Stage.Should().Be(RiftStage.LastBlow);
        run.TicksLeft(kill).Should().Be(Clock - 50UL);
        run.Advance(kill + LastBlow - 1UL, anyPresent: true).Should().Be(RiftDue.Nothing);
        run.Room.Should().Be(0);
        run.TicksLeft(kill + LastBlow - 1UL).Should().Be(Clock - 50UL, "the clock stands");

        run.Advance(kill + LastBlow, anyPresent: true).Should().Be(RiftDue.Nothing);

        run.Stage.Should().Be(RiftStage.Moving);
        run.Room.Should().Be(1);
        run.NamedRoom.Should().Be(0, "the next monsters do not stand yet");
        run.TicksLeft(kill + LastBlow).Should().Be(Clock - 50UL);
        run.Advance(kill + LastBlow + Break - 1UL, anyPresent: true).Should().Be(RiftDue.Nothing);
        run.Advance(kill + LastBlow + Break, anyPresent: true).Should().Be(RiftDue.OpenRoom);
        run.NamedRoom.Should().Be(1);
        run.TicksLeft(kill + LastBlow + Break).Should().Be(Clock - 50UL - Break);
    }

    [Fact]
    public void ARoomWithMonstersOrNobodyInIt_IsNotCleared()
    {
        RiftRun run = Fighting();
        run.MonstersLeft = 1;
        run.Advance(Start + 1UL, anyPresent: true).Should().Be(RiftDue.Nothing);
        run.MonstersLeft = 0;
        run.Advance(Start + 2UL, anyPresent: false).Should().Be(RiftDue.Nothing);

        run.Stage.Should().Be(RiftStage.Fighting);
    }

    [Fact]
    public void BossRoom_IsSettledAtTheKill_AndTheFarewellCannotTimeOut()
    {
        RiftRun run = Fighting();
        ulong tick = Start;
        for (int room = 0; room < RiftRules.MonsterRooms; room++)
        {
            run.Advance(tick, anyPresent: true);
            tick += LastBlow;
            run.Advance(tick, anyPresent: true);
            tick += Break;
            run.Advance(tick, anyPresent: true).Should().Be(RiftDue.OpenRoom);
        }

        ulong kill = run.DeadlineTick - 1UL;

        run.Advance(kill, anyPresent: true).Should().Be(RiftDue.Settle);

        run.Stage.Should().Be(RiftStage.Farewell);
        run.NamedRoom.Should().Be(RiftRules.Rooms - 1);
        run.TicksLeft(kill + Farewell - 1UL).Should().Be(1UL);
        run.IsTimedOut(kill + Farewell + 100UL).Should().BeFalse();
        run.Advance(kill + Farewell - 1UL, anyPresent: false).Should().Be(RiftDue.Nothing);
        run.Advance(kill + Farewell, anyPresent: false).Should().Be(RiftDue.SendHome, "also when everyone has lost the connection");
    }

    [Theory]
    [InlineData(100UL, 10UL + 100UL)]
    [InlineData(2_000UL, 10UL)]
    public void Penalize_TakesTimeOffTheClock_OrEndsIt(ulong penalty, ulong taken)
    {
        RiftRun run = Fighting();
        ulong tick = Start + 10UL;

        run.Penalize(penalty, tick);

        run.TicksLeft(tick).Should().Be(penalty < Clock ? Clock - taken : 0UL);
        run.IsTimedOut(tick).Should().Be(penalty >= Clock);
    }

    private static RiftRun Started()
    {
        RiftRun run = new(RiftGroup.OfParty(1L), 0, 1, RiftModifier.Swift, RiftModifier.Frenzied, []);
        run.Begin(Start, RunSeconds, TickRate);
        return run;
    }

    private static RiftRun Fighting()
    {
        RiftRun run = Started();
        run.Advance(Start, anyPresent: true);
        return run;
    }
}
