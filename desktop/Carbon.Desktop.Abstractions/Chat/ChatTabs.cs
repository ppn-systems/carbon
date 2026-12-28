// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>Which lines each <see cref="ChatTab"/> shows.</summary>
public static class ChatTabs
{
    /// <summary>Gets the number of tabs.</summary>
    public const int Count = 6;

    /// <summary>
    /// Gets whether <paramref name="tab"/> draws <paramref name="line"/>: the lines of its channel, plus party lines and
    /// answers to the player, which show on every tab. Unread counts follow the channel alone.
    /// </summary>
    /// <param name="tab">The tab.</param>
    /// <param name="line">The line.</param>
    /// <returns><see langword="true"/> when the tab draws the line.</returns>
    public static bool Shows(ChatTab tab, ChatLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return Shows(tab, line.Channel) || line.Channel == ChatChannel.Party || IsAnswer(line);
    }

    /// <summary>Gets whether <paramref name="line"/> answers something the player did: a command or a request.</summary>
    /// <param name="line">The line.</param>
    /// <returns><see langword="true"/> for an answer; news and other players' offers are not one.</returns>
    public static bool IsAnswer(ChatLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return line.Channel == ChatChannel.System && (line.CommandFeedbackCode != CommandFeedbackCode.None || line.NoticeKind is
            SystemNoticeKind.PlayerNotFound or SystemNoticeKind.Muted or SystemNoticeKind.RateLimited or
            SystemNoticeKind.Blocked or SystemNoticeKind.Unblocked or SystemNoticeKind.MessageRejected or
            SystemNoticeKind.OfferExpired or SystemNoticeKind.TooManyRequests or SystemNoticeKind.RequestDeclined or
            SystemNoticeKind.FriendRequestSent or SystemNoticeKind.FriendAdded or SystemNoticeKind.FriendRemoved or
            SystemNoticeKind.FriendListFull or SystemNoticeKind.AlreadyFriends or SystemNoticeKind.FriendsUnavailable or SystemNoticeKind.GuildUnavailable or
            SystemNoticeKind.GuildCreated or SystemNoticeKind.GuildInviteSent or SystemNoticeKind.GuildNameInvalid or
            SystemNoticeKind.GuildNameTaken or SystemNoticeKind.GuildFull or SystemNoticeKind.GuildPermissionDenied or
            SystemNoticeKind.AlreadyInGuild or SystemNoticeKind.NotInGuild or SystemNoticeKind.InsufficientGold or
            SystemNoticeKind.GuildVaultNotEmpty or SystemNoticeKind.GuildStoreFailed or SystemNoticeKind.GuildNoticeInvalid or
            SystemNoticeKind.GuildApplicationSent or SystemNoticeKind.GuildApplicationCancelled or
            SystemNoticeKind.GuildApplicationExists or SystemNoticeKind.GuildApplicationLimitReached or
            SystemNoticeKind.GuildApplicationNotFound or SystemNoticeKind.PartyRefused or SystemNoticeKind.PartyDeclined or
            SystemNoticeKind.FarmPlotLimit or SystemNoticeKind.SprinklerLimit or SystemNoticeKind.FarmGroundUnsuitable or SystemNoticeKind.RiftFull or
            SystemNoticeKind.RiftRewardSpent or SystemNoticeKind.CryptChestRefilled or SystemNoticeKind.WalletFull or
            SystemNoticeKind.HomeSet or SystemNoticeKind.WorldBossHornSounded or SystemNoticeKind.WorldBossHornNotHere or
            SystemNoticeKind.WorldBossHornBusy or SystemNoticeKind.WorldBossHornSoon or SystemNoticeKind.WorldBossHornNoGround or
            SystemNoticeKind.WorldBossHornBagBusy or
            SystemNoticeKind.WorldBossHornGone);
    }

    /// <summary>Gets whether <paramref name="tab"/> shows lines of <paramref name="channel"/>.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="channel">The line's channel.</param>
    /// <returns><see langword="true"/> when the tab shows the line.</returns>
    public static bool Shows(ChatTab tab, ChatChannel channel) => tab == ChatTab.All || (byte)tab == (byte)channel;
}
