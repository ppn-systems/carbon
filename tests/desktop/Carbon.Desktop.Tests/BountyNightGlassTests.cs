// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Activities.Bounties;
using Carbon.Desktop.Hud.Activities.Bounties.Rendering;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class BountyNightGlassTests
{
    [Fact]
    public void Layout_CloseRect_IsTheSharedFrameCross()
    {
        RectangleF panel = BountyBoardLayout.Panel(1280, 720);

        BountyBoardLayout.Close(in panel).Should().Be(UiWindowFrame.CloseRect(in panel));
    }

    [Fact]
    public void Layout_PostersAndPane_StandApartInsideThePanelOnTheSmallestCanvas()
    {
        RectangleF panel = BountyBoardLayout.Panel(1280, 720);
        RectangleF[] parts =
        [
            .. Enumerable.Range(0, BountyBoardLayout.MaxSlots).Select(i => BountyBoardLayout.Poster(in panel, i)),
            BountyBoardLayout.Pane(in panel),
            BountyBoardLayout.Footer(in panel),
        ];

        new RectangleF(0f, 0f, 1280f, 720f).Contains(panel.Center).Should().BeTrue();
        panel.Height.Should().BeLessThanOrEqualTo(720f);
        for (int i = 0; i < parts.Length; i++)
        {
            (parts[i].X >= panel.X && parts[i].Right <= panel.Right && parts[i].Y >= panel.Y && parts[i].Bottom <= panel.Bottom)
                .Should().BeTrue("part {0} stands inside the panel", i);
            for (int j = i + 1; j < parts.Length; j++)
            {
                Apart(parts[i], parts[j]).Should().BeTrue("parts {0} and {1} do not overlap", i, j);
            }
        }
    }

    [Theory]
    [InlineData(10, 10, 10)]
    [InlineData(67, 40, 67)]
    [InlineData(90, 40, 90)]
    public void GoldRange_HoldsBothEndsToWhatTheServerPays(int rewardGold, int min, int max)
    {
        BountyContractView contract = new(0, BountyObjectiveKind.KillOverworldMonster, BountySlotState.Available, 0, 0, 0, rewardGold, 0, 0, 0, 0);

        BountyRewardText.GoldRange(in contract).Should().Be((min, max));
    }

    [Theory]
    [InlineData(BountySlotState.Available, false, 0, "bounty.accept", UiButtonKind.Primary)]
    [InlineData(BountySlotState.Available, true, 0, null, default(UiButtonKind))]
    [InlineData(BountySlotState.Available, false, 10, null, default(UiButtonKind))]
    [InlineData(BountySlotState.Accepted, true, 0, "bounty.abandon", UiButtonKind.Secondary)]
    [InlineData(BountySlotState.Completed, true, 0, "bounty.claim", UiButtonKind.Primary)]
    public void Button_PerState_IsThereOnlyWhenItCanBePressed(BountySlotState state, bool anotherTaken, int turnsUsed, string? key, UiButtonKind kind)
    {
        BountyContractView contract = Contract(1, state);
        BountyContractView other = Contract(0, anotherTaken && state == BountySlotState.Available ? BountySlotState.Accepted : BountySlotState.Available);
        BountyBoardView board = new(1, [other, contract], (byte)turnsUsed, 10);

        BountyBoardButton? button = BountyBoardButton.For(BountyPage.KindOf(in board, contract), asking: false);

        button.Should().Be(key is null ? null : new BountyBoardButton(key, kind));
    }

    [Fact]
    public void Abandon_IsRedOnlyWhileItAsks()
    {
        BountyBoardButton.For(BountyPaneKind.Active, asking: true)!.Value.Kind.Should().Be(UiButtonKind.Danger);
        BountyBoardButton.For(BountyPaneKind.Active, asking: false)!.Value.Kind.Should().Be(UiButtonKind.Secondary);
    }

    private static bool Apart(in RectangleF a, in RectangleF b) => a.Right <= b.X || b.Right <= a.X || a.Bottom <= b.Y || b.Bottom <= a.Y;

    private static BountyContractView Contract(byte slot, BountySlotState state) =>
        new(slot, BountyObjectiveKind.KillOverworldMonster, state, 1, 8, 0, 40, 0, 0, 0, 0);
}
