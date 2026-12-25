// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client does with the answer that the guild could not be checked.</summary>
public sealed class GuildStoreFailedLineTests
{
    [Fact]
    public void GuildStoreFailedLine_IsAnAnswer_SoEveryChatTabShowsIt() =>
        ChatTabs.IsAnswer(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.GuildStoreFailed })
            .Should().BeTrue();
}
