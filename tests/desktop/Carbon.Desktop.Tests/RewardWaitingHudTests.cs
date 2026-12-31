// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Rift;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client says when the money of a reward waits for room in the wallet.</summary>
public sealed class RewardWaitingHudTests
{
    [Fact]
    public void RiftResult_WithGold_DrawsNoSpentLine() =>
        RiftModalWidget.SpentLine(new RiftView { Gold = 500, Shards = 2 }).Should().BeNull();

    [Fact]
    public void RiftResult_WithNothingAtAll_SaysTheDaysRewardsAreUsedUp() =>
        RiftModalWidget.SpentLine(default).Should().Be(GameText.Get("rift.reward_spent"));

    [Theory]
    [InlineData(2, 0)]
    [InlineData(0, 1)]
    public void RiftResult_WithItemsButNoGold_DrawsNoSpentLine(int shards, int scrolls) =>
        RiftModalWidget.SpentLine(new RiftView { Shards = (byte)shards, Scrolls = (byte)scrolls }).Should().BeNull();

    [Fact]
    public void WalletFullLine_IsAnAnswer_SoEveryChatTabShowsIt() =>
        ChatTabs.IsAnswer(new ChatLine { Channel = Carbon.Contracts.Social.Chat.ChatChannel.System, NoticeKind = SystemNoticeKind.WalletFull })
            .Should().BeTrue();
}
