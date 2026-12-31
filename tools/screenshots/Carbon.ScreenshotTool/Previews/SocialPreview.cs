// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Windows.Menus;
using Carbon.Desktop.Networking.Social;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>social|social-guild|social-guild-alone|social-guild-member|social-none|guild-disband</c> (ADR-060): sample friends, a
/// guild and guild lines. <c>social-guild-alone</c> is a guild of one, <c>social-guild-member</c> a plain member's page with the
/// longest notice. <c>social</c> shows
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
        switch (name)
        {
            case "social-guild-alone":
                SampleSocial.PushGuildOfOne(social, seed.Session.ActiveCharacterName, nowUnix);
                break;
            case "social-guild-member":
                SampleSocial.PushGuildOfAMember(social, seed.Session.ActiveCharacterName, nowUnix);
                break;
            default:
                SampleSocial.PushGuild(social, seed.Session.ActiveCharacterName, inGuild: name != "social-none", nowUnix);
                break;
        }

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
