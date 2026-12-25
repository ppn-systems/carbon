// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Threading.Tasks;
using Carbon.Contracts.Items;
using Carbon.Items.Tower;
using FluentAssertions;
using Xunit;
using Climber = Carbon.Host.Tests.TowerWorldFixture.Climber;

namespace Carbon.Host.Tests;

/// <summary>The top of the tower is seen: the climber stays a moment after floor 30 (ADR-095).</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class TowerFarewellTests
{
    private const int TickRate = TowerWorldFixture.TickRate;

    [Theory]
    [InlineData("stay")]
    [InlineData("die")]
    [InlineData("leave")]
    public async Task TopFloor_KeepsTheClimber_AndEndsAsCompleted(string how)
    {
        using TowerWorldFixture f = new();
        Climber hero = await ClearTheTopAsync(f).ConfigureAwait(true);

        f.WorldOf(hero).Should().BeSameAs(f.Tower, "the last blow is seen");
        f.LastStatus(hero).Phase.Should().Be(TowerPhase.Break);
        f.LastStatus(hero).Floor.Should().Be(TowerRules.FloorCount);
        f.LastStatus(hero).MonstersLeft.Should().Be(0);

        if (how == "die")
        {
            WorldProbe.Kill(f.Tower, f.State(hero));
        }
        else if (how == "leave")
        {
            _ = await f.SendAsync(hero, TowerAction.Leave);
        }

        f.Step(2);
        f.WorldOf(hero).Should().BeSameAs(how == "leave" ? f.Town : f.Tower);
        f.Step(TowerRules.FarewellSeconds * TickRate);

        f.WorldOf(hero).Should().BeSameAs(f.Town);
        f.Sink.TowerStatuses.Where(s => s.ConnectionId == hero.Connection && s.Status.Phase == TowerPhase.Ended)
            .Should().ContainSingle().Which.Status.EndReason.Should().Be(TowerEndReason.Completed);
        f.State(hero).IsDead.Should().BeFalse();
    }

    private static async Task<Climber> ClearTheTopAsync(TowerWorldFixture f)
    {
        Climber hero = f.Join();
        await f.Store.SaveHighestFloorAsync(hero.Record.Id, 25).ConfigureAwait(false);
        await f.EnterAsync(hero, 26).ConfigureAwait(false);
        for (int floor = 26; floor < TowerRules.FloorCount; floor++)
        {
            f.ClimbOneFloor();
        }

        f.ClearWave();
        return hero;
    }
}
