// Copyright (c) 2026 PPN Systems. All rights reserved.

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
    [InlineData(BountySlotState.Available, false, false, UiButtonKind.Primary, true)]
    [InlineData(BountySlotState.Available, true, false, UiButtonKind.Primary, false)]
    [InlineData(BountySlotState.Available, false, true, UiButtonKind.Primary, false)]
    [InlineData(BountySlotState.Accepted, true, false, UiButtonKind.Danger, true)]
    [InlineData(BountySlotState.Completed, true, false, UiButtonKind.Primary, true)]
    [InlineData(BountySlotState.Claimed, false, false, UiButtonKind.Secondary, false)]
    public void ResolveButton_PerState_GivesKindAndDisabled(BountySlotState state, bool hasActive, bool noTurns, UiButtonKind kind, bool enabled)
    {
        BountyContractView contract = new(0, BountyObjectiveKind.KillOverworldMonster, state, 1, 8, 0, 40, 0, 0, 0, 0);

        BountyBoardModalWidget.ResolveButton(contract, hasActive, noTurns).Should().Be((kind, enabled));
    }
}
