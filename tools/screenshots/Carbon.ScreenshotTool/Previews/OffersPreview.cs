// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Social;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>offers</c>: an open invitation of each kind in the social window.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class OffersPreview(PreviewSeed seed) : OncePreview
{
    protected override bool TryShow()
    {
        ChatPanelState chat = seed.Hud.State.Chat;
        chat.Add(SampleChat.Offer(SystemNoticeKind.FriendInvite, 3U, "Dax"));
        chat.Add(SampleChat.Offer(SystemNoticeKind.PartyInvite, 4U, "Bao"));
        chat.Add(SampleChat.Offer(SystemNoticeKind.GuildWarChallenge, 5U, "Hắc Long", "HL"));
        seed.Hud.SocialWindow.Open(SocialTab.Invites);
        return true;
    }
}
