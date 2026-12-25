// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Rift;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client says when the money of a reward waits for room in the wallet.</summary>
public sealed class RewardWaitingHudTests
{
    [Fact]
    public void RiftResult_WithGold_NamesIt() =>
        new RiftModalWidget().GoldLine(new RiftView { Gold = 500, Shards = 2 }, 0)
            .Should().Be(GameText.Format("rift.reward", new TextArg("gold", 500)));

    [Fact]
    public void RiftResult_WithNothingAtAll_SaysTheDaysRewardsAreUsedUp() =>
        new RiftModalWidget().GoldLine(default, 0).Should().Be(GameText.Get("rift.reward_spent"));

    [Theory]
    [InlineData(2, 0)]
    [InlineData(0, 1)]
    public void RiftResult_WithItemsButNoGold_DrawsNoGoldLine(int shards, int scrolls) =>
        new RiftModalWidget().GoldLine(new RiftView { Shards = (byte)shards, Scrolls = (byte)scrolls }, 0).Should().BeNull();

    [Fact]
    public void WalletFullLine_IsAnAnswer_SoEveryChatTabShowsIt() =>
        ChatTabs.IsAnswer(new ChatLine { Channel = Carbon.Contracts.Social.ChatChannel.System, NoticeKind = SystemNoticeKind.WalletFull })
            .Should().BeTrue();
}
