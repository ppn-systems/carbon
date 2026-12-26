// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Windows;
using System;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Networking.Social;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>social|social-guild|social-none|guild-disband</c> (ADR-060): sample friends, a guild and guild lines. <c>social</c> shows
/// the Friends tab, <c>social-guild</c> the Guild tab with a member's menu open, <c>social-none</c> the Guild tab of a player in
/// no guild, <c>guild-disband</c> the question the leader's Disband asks.
/// </summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class SocialPreview(PreviewSeed seed) : OncePreview
{
    protected override bool TryShow() => TryStage(seed, seed.Name);

    /// <summary>Stages the sample as the variant <paramref name="name"/>; <see langword="false"/> while there is no social session.</summary>
    public static bool TryStage(PreviewSeed seed, string name)
    {
        if (seed.Session.Social is not SocialSession social)
        {
            return false;
        }

        long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        SampleSocial.PushFriends(social, nowUnix);
        SampleSocial.PushGuild(social, seed.Session.ActiveCharacterName, inGuild: name != "social-none", nowUnix);

        ChatPanelState chat = seed.Hud.State.Chat;
        chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.FriendAdded, Args = ["Linh"] });
        chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.GuildJoined, Args = ["Tuan"] });
        chat.Add(new ChatLine { Channel = ChatChannel.Guild, SenderId = 21UL, SenderName = "Bao", Text = "Tối nay đi săn boss phía bắc nhé!" });
        chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.FriendInvite, Args = ["Dax"], NoticeId = 2U });
        SocialWindow window = seed.Hud.SocialWindow;
        window.Open(name == "social" ? SocialTab.Friends : SocialTab.Guild);
        if (name == "social")
        {
            window.State.SelectedFriendName = "Bao";
        }
        else if (name == "social-guild")
        {
            window.State.SelectedMemberName = "Cid";
        }
        else if (name == "guild-disband")
        {
            window.State.OpenConfirm(SocialConfirmKind.DisbandGuild, "Rồng Lửa");
        }

        return true;
    }
}
