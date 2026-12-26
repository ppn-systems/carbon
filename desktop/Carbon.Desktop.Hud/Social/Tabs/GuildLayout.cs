// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>
/// Where the page of the player's guild stands: the banner with the guild's two actions, the roster on the left, and on the
/// right the notice, the chosen member and, for a rank that may invite, the invite card.
/// </summary>
internal readonly record struct GuildLayout(
    RectangleF Banner,
    RectangleF Chat,
    RectangleF Leave,
    RectangleF ListCard,
    SocialFilterBar Filter,
    RectangleF List,
    RectangleF NoticeCard,
    RectangleF NoticeEdit,
    RectangleF NoticeText,
    RectangleF NoticeInput,
    RectangleF MemberCard,
    RectangleF InviteCard,
    RectangleF InviteInput,
    RectangleF InviteButton)
{
    private const float BannerHeight = 68f;
    private const float RosterWidth = 362f;
    private const float ActionWidth = 104f;
    private const float ActionHeight = 26f;
    private const float ActionGap = 4f;
    private const float NoticeHeight = 104f;
    private const float NoticeTextTop = 34f;
    private const float NoticeTextHeight = 58f;
    private const float EditWidth = 62f;
    private const float InviteCardHeight = 52f;
    private const float InviteWidth = 68f;

    public static GuildLayout For(in RectangleF content, bool invites)
    {
        RectangleF banner = new(content.X, content.Y, content.Width, BannerHeight);
        float actionX = banner.Right - UiMetrics.CardInset - ActionWidth;
        float actionTop = banner.Y + ((BannerHeight - (ActionHeight * 2f) - ActionGap) * 0.5f);
        RectangleF chat = new(actionX, actionTop, ActionWidth, ActionHeight);
        RectangleF leave = new(actionX, chat.Bottom + ActionGap, ActionWidth, ActionHeight);

        float bodyTop = banner.Bottom + UiMetrics.WindowCardGap;
        RectangleF left = new(content.X, bodyTop, RosterWidth, content.Bottom - bodyTop);
        RectangleF inner = SocialModalLayout.Inner(in left);
        SocialFilterBar filter = SocialFilterBar.For(in inner);
        float listTop = filter.Search.Bottom + UiMetrics.Space2;
        RectangleF list = new(inner.X, listTop, inner.Width, inner.Bottom - listTop);

        float rightX = left.Right + UiMetrics.WindowCardGap;
        RectangleF notice = new(rightX, bodyTop, content.Right - rightX, NoticeHeight);
        float noticeX = notice.X + UiMetrics.CardInset;
        float noticeWidth = notice.Width - (UiMetrics.CardInset * 2f);
        RectangleF edit = new(notice.Right - UiMetrics.CardInset - EditWidth, notice.Y + 6f, EditWidth, 22f);
        RectangleF text = new(noticeX, notice.Y + NoticeTextTop, noticeWidth, NoticeTextHeight);
        RectangleF noticeInput = new(noticeX, notice.Bottom - UiMetrics.CardInset - UiTextField.Height, noticeWidth, UiTextField.Height);

        RectangleF card = invites ? new(rightX, content.Bottom - InviteCardHeight, notice.Width, InviteCardHeight) : default;
        RectangleF cardInner = SocialModalLayout.Inner(in card);
        RectangleF invite = invites ? new(cardInner.Right - InviteWidth, cardInner.Y, InviteWidth, UiTextField.Height) : default;
        RectangleF inviteInput = invites
            ? new(cardInner.X, cardInner.Y, invite.X - UiMetrics.Space2 - cardInner.X, UiTextField.Height)
            : default;

        float memberTop = notice.Bottom + UiMetrics.WindowCardGap;
        float memberBottom = invites ? card.Y - UiMetrics.WindowCardGap : content.Bottom;
        RectangleF member = new(rightX, memberTop, notice.Width, memberBottom - memberTop);
        return new GuildLayout(banner, chat, leave, left, filter, list, notice, edit, text, noticeInput, member, card, inviteInput, invite);
    }
}
