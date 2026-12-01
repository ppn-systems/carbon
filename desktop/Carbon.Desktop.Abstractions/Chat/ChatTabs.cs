// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>Which lines each <see cref="ChatTab"/> shows.</summary>
public static class ChatTabs
{
    /// <summary>Gets the number of tabs.</summary>
    public const int Count = 6;

    /// <summary>Gets whether <paramref name="tab"/> shows lines of <paramref name="channel"/>.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="channel">The line's channel.</param>
    /// <returns><see langword="true"/> when the tab shows the line.</returns>
    public static bool Shows(ChatTab tab, ChatChannel channel) => tab == ChatTab.All || (byte)tab == (byte)channel;

    /// <summary>Gets the tab of a channel.</summary>
    /// <param name="channel">The channel.</param>
    /// <returns>The channel's own tab.</returns>
    public static ChatTab Of(ChatChannel channel) => channel is >= ChatChannel.World and <= ChatChannel.System ? (ChatTab)(byte)channel : ChatTab.All;
}
