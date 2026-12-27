// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client does with the answers that something could not be read.</summary>
public sealed class StoreRefusalLineTests
{
    [Fact]
    public void GuildStoreFailedLine_IsAnAnswer_SoEveryChatTabShowsIt() =>
        ChatTabs.IsAnswer(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.GuildStoreFailed })
            .Should().BeTrue();

    [Fact]
    public void FriendsUnavailableLine_IsAnAnswer_SoEveryChatTabShowsIt() =>
        ChatTabs.IsAnswer(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.FriendsUnavailable })
            .Should().BeTrue();
}
