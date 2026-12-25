// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class BountyNightGlassTests
{
    [Fact]
    public void Layout_CloseRect_IsTheSharedFrameCross()
    {
        (float ox, float oy) = BountyBoardLayout.Origin(1280, 720);
        RectangleF panel = BountyBoardLayout.PanelRect(ox, oy);

        BountyBoardLayout.CloseRect(ox, oy).Should().Be(UiWindowFrame.CloseRect(in panel));
    }

    [Fact]
    public void Layout_CardText_StaysClearOfTheButtonAndTheBars()
    {
        for (int i = 0; i < BountyBoardLayout.MaxSlots; i++)
        {
            RectangleF card = BountyBoardLayout.CardRect(0f, 0f, i);
            RectangleF text = BountyBoardLayout.TextRect(card);

            text.Right.Should().BeLessThan(BountyBoardLayout.ActionRect(card).X);
            text.Bottom.Should().BeLessThanOrEqualTo(BountyBoardLayout.ProgressBarRect(card).Y);
            BountyBoardLayout.GoldFrameRect(card).Right.Should().BeLessThan(BountyBoardLayout.ActionRect(card).X);
            BountyBoardLayout.GoldFrameRect(card).Bottom.Should().BeLessThanOrEqualTo(card.Bottom);
        }
    }

    [Theory]
    [InlineData(10, 10, 10)]
    [InlineData(67, 40, 67)]
    [InlineData(90, 40, 90)]
    public void GoldRange_HoldsBothEndsToWhatTheServerPays(int rewardGold, int min, int max)
    {
        BountyContractView contract = new(0, BountyObjectiveKind.KillOverworldMonster, BountySlotState.Available, 0, 0, 0, rewardGold, 0, 0, 0, 0);

        BountyBoardModalWidget.GoldRange(in contract).Should().Be((min, max));
    }

    [Theory]
    [InlineData(BountySlotState.Available, false, false, UiButtonKind.Secondary, true)]
    [InlineData(BountySlotState.Available, true, false, UiButtonKind.Secondary, false)]
    [InlineData(BountySlotState.Available, false, true, UiButtonKind.Secondary, false)]
    [InlineData(BountySlotState.Accepted, true, false, UiButtonKind.Secondary, true)]
    [InlineData(BountySlotState.Completed, true, false, UiButtonKind.Primary, true)]
    [InlineData(BountySlotState.Claimed, false, false, UiButtonKind.Secondary, false)]
    public void Button_PerState_GivesKindAndDisabled(BountySlotState state, bool hasActive, bool noTurns, UiButtonKind kind, bool enabled)
    {
        BountyContractView contract = new(0, BountyObjectiveKind.KillOverworldMonster, state, 1, 8, 0, 40, 0, 0, 0, 0);

        BountyBoardButton button = BountyBoardButton.For(in contract, hasActive, noTurns, asking: false);

        (button.Kind, button.Enabled).Should().Be((kind, enabled));
    }

    [Fact]
    public void Abandon_IsRedOnlyWhileItAsks()
    {
        BountyContractView contract = new(0, BountyObjectiveKind.KillOverworldMonster, BountySlotState.Accepted, 1, 8, 0, 40, 0, 0, 0, 0);

        BountyBoardButton.For(in contract, true, false, asking: true).Kind.Should().Be(UiButtonKind.Danger);
        BountyBoardButton.For(in contract, true, false, asking: false).Kind.Should().Be(UiButtonKind.Secondary);
    }

    [Fact]
    public void Board_HasNoAccentWhenNothingCanBeHandedIn_AndExactlyOneWhenOneCan()
    {
        BountyContractView[] open = [.. Enumerable.Range(0, BountyBoardLayout.MaxSlots).Select(i =>
            new BountyContractView((byte)i, BountyObjectiveKind.KillOverworldMonster, BountySlotState.Available, 0, 0, 0, 40, 0, 0, 0, 0))];
        Accents(open, hasActive: false).Should().Be(0);

        BountyContractView[] ready = [.. open];
        ready[2] = ready[2] with { State = BountySlotState.Completed };
        Accents(ready, hasActive: true).Should().Be(1);

        BountyContractView[] delivering = [.. open];
        delivering[2] = delivering[2] with { State = BountySlotState.Accepted, ObjectiveKind = BountyObjectiveKind.DeliverMaterial, RequiredCount = 5, CurrentCount = 4 };
        Accents(delivering, hasActive: true).Should().Be(0, "four of five cannot be handed in");
        delivering[2] = delivering[2] with { CurrentCount = 5 };
        Accents(delivering, hasActive: true).Should().Be(1);
    }

    private static int Accents(BountyContractView[] contracts, bool hasActive) =>
        contracts.Count(c => BountyBoardButton.For(in c, hasActive, false, asking: false) is { Kind: UiButtonKind.Primary, Enabled: true });
}
