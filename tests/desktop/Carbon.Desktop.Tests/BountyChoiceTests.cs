// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Activities.Bounties;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Which poster the board opens on: the contract taken, else the last chosen, else the first.</summary>
public sealed class BountyChoiceTests
{
    private static BountyBoardView Board(int taken = -1) => new(
        1,
        [
            .. Enumerable.Range(0, 8).Select(i => new BountyContractView(
                (byte)i, BountyObjectiveKind.KillOverworldMonster, i == taken ? BountySlotState.Accepted : BountySlotState.Available, 0, 0, 0, 40, 0, 0, 0, 0)),
        ]);

    [Fact]
    public void Opening_TakesTheContractTaken_ElseTheLastChosen_ElseTheFirst()
    {
        BountyChoice choice = new();
        BountyBoardView idle = Board();
        BountyBoardView busy = Board(taken: 5);

        choice.On(in idle).Should().Be(0);
        choice.On(in busy).Should().Be(5);

        choice.Pick(3);
        choice.On(in busy).Should().Be(3, "what is pressed is read");

        choice.Reopen();
        choice.On(in busy).Should().Be(5);
        choice.On(in idle).Should().Be(3);
    }
}
