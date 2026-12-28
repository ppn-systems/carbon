// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Maps.Days;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A night slept by everybody of an open world (ADR-203 D8).</summary>
public sealed class SharedNightWorldTests
{
    private const ulong Conn = SleepingHost.Conn;
    private const ulong Friend = SleepingHost.Friend;
    private const ulong Third = SleepingHost.Third;
    private const ushort Rate = SleepingHost.Rate;
    private const int Stir = 5 * Rate;

    [Theory]
    [InlineData("overworld")]
    [InlineData("skyhaven")]
    public void EverybodyAbed_PassesTheNightOnce_FiveSecondsAndTheDarkLater_WithNothingPressed(string friendsWorld)
    {
        SleepingHost night = Two(friendsWorld);
        night.LieDown(Friend);
        ulong before = night.World.CurrentTick;

        night.Step(Stir - 2);
        night.NewsOf(Conn).Should().BeEmpty("nobody is told who else lies, and there is no button");

        night.Step(Rate + 4);

        night.NewsOf(Conn).Should().Equal(NightSleepState.Dozing, NightSleepState.Morning);
        night.NewsOf(Friend).Should().Equal(NightSleepState.Dozing, NightSleepState.Morning);
        foreach (AuthoritativeWorld world in night.Directory.Worlds)
        {
            SleepingHost.HourOf(world).Should().BeApproximately(6f, 0.2f, world.WorldId);
            world.Features.Environment.ComputeDayNumber(world.CurrentTick, Rate).Should().Be(2, "the night is added once, not per sleeper");
        }

        night.PlayerOf(Conn).RestMode.Should().Be(RestMode.None);
        night.PlayerOf(Friend).RestMode.Should().Be(RestMode.None);
        (night.World.CurrentTick - before).Should().Be(Stir + Rate + 2);
    }

    [Fact]
    public void OneInAMine_HoldsTheNight_EvenAbed()
    {
        SleepingHost night = Two("caverns");
        night.LieDown(Friend);

        night.Step(Stir * 3);

        NothingPassed(night);
    }

    [Fact]
    public async Task OneAwake_HoldsTheNight_AndTheSleeperCannotAskForIt()
    {
        SleepingHost night = Two("overworld");

        (await night.SleepAsync()).Should().Be(OpStatus.Forbidden);
        night.Step(Stir * 3);

        NothingPassed(night);
        night.NewsOf(Conn).Should().BeEmpty();
    }

    [Fact]
    public void TheLastAwakeOneLeaving_CompletesTheSleepers()
    {
        SleepingHost night = Two("overworld");
        night.Enter(Third, "overworld");
        night.LieDown(Friend);
        night.Step(Stir * 2);
        NothingPassed(night);

        night.Directory.LeaveWorld(Third).Should().BeTrue();
        night.Step(Stir + Rate + 2);

        SleepingHost.HourOf(night.World).Should().BeApproximately(6f, 0.2f);
    }

    [Fact]
    public void GettingUpWithinTheFiveSeconds_StartsThemAgain()
    {
        SleepingHost night = Two("overworld");
        night.LieDown(Friend);
        night.Step(Stir - Rate);

        night.World.TrySetResting(Friend, rest: false).Should().Be(OpStatus.Ok);
        night.Step(2);
        night.World.TrySetResting(Friend, rest: true).Should().Be(OpStatus.Ok);
        night.Step(Stir - 2);

        night.NewsOf(Conn).Should().BeEmpty("the five seconds run anew");
        night.Step(Rate + 4);
        SleepingHost.HourOf(night.World).Should().BeApproximately(6f, 0.2f);
    }

    [Fact]
    public void OneHuntedInTheDark_BreaksTheSleepOfAll_AndNothingIsSkipped()
    {
        SleepingHost night = Two("overworld");
        night.LieDown(Friend);
        night.Step(Stir + (Rate / 2));
        night.NewsOf(Friend).Should().Equal(NightSleepState.Dozing);

        night.SendAHunter();
        night.Step(Rate * 2);

        NothingPassed(night);
        night.NewsOf(Friend).Should().StartWith([NightSleepState.Dozing, NightSleepState.Broken]).And.NotContain(NightSleepState.Morning);
        night.PlayerOf(Conn).RestMode.Should().Be(RestMode.None, "the hunted one wakes");
        night.PlayerOf(Friend).RestMode.Should().NotBe(RestMode.None, "nothing came for the friend");
    }

    [Fact]
    public void OneArrivingInTheDark_BreaksTheSleep()
    {
        SleepingHost night = Two("overworld");
        night.LieDown(Friend);
        night.Step(Stir + (Rate / 2));

        night.Enter(Third, "skyhaven");
        night.Step(Rate * 2);

        NothingPassed(night);
        night.NewsOf(Conn).Should().Equal(NightSleepState.Dozing, NightSleepState.Broken);
    }

    [Fact]
    public void TheFriendGone_BeforeTheNightFell_LeavesTheOwnerTheButton()
    {
        SleepingHost night = Two("overworld");
        night.LieDown(Friend);
        night.Step(Rate);

        night.Directory.LeaveWorld(Friend).Should().BeTrue();
        night.Step(Stir * 2);

        NothingPassed(night);
        night.NewsOf(Conn).Should().Equal(NightSleepState.Offered);
    }

    [Fact]
    public void OneWhoOnlyLooksOn_DoesNotHoldTheNight()
    {
        SleepingHost night = Two("overworld");
        night.Enter(Third, "overworld", looksOn: true);
        night.LieDown(Friend);

        night.Step(Stir + Rate + 2);

        SleepingHost.HourOf(night.World).Should().BeApproximately(6f, 0.2f);
    }

    [Fact]
    public void BesideOneWhoOnlyLooksOn_TheOwnerIsAlone_AndHasTheButton()
    {
        SleepingHost night = new();
        night.Enter(Friend, "overworld", looksOn: true);
        night.LieDownAt(22f);

        night.Step(Stir * 2);

        NothingPassed(night);
        night.NewsOf(Conn).Should().Equal(NightSleepState.Offered);
        night.Directory.CountHeldByPause(ownerLooksOn: false).Should().Be(1, "one who looks on holds no pause up either");
    }

    // The owner lies abed at ten in the evening, and a friend stands in the world named.
    private static SleepingHost Two(string friendsWorld)
    {
        SleepingHost night = new();
        night.Enter(Friend, friendsWorld);
        night.LieDownAt(22f);
        return night;
    }

    private static void NothingPassed(SleepingHost night) =>
        SleepingHost.HourOf(night.World).Should().BeInRange(22f, 23.5f, "no night was skipped");
}
