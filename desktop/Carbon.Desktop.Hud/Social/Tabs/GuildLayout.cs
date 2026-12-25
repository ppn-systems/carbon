// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>
/// Where the page of the player's guild stands: the banner, the roster on the left, and on the right the notice, the chosen
/// member and the guild's own card, which ends with leaving or disbanding.
/// </summary>
internal readonly record struct GuildLayout(
    RectangleF Banner,
    RectangleF Chat,
    RectangleF ListCard,
    SocialFilterBar Filter,
    RectangleF Summary,
    RectangleF List,
    RectangleF NoticeCard,
    RectangleF NoticeEdit,
    RectangleF NoticeInput,
    RectangleF MemberCard,
    RectangleF GuildCard,
    RectangleF InviteInput,
    RectangleF InviteButton,
    RectangleF Leave)
{
    private const float BannerHeight = 54f;
    private const float ChatWidth = 104f;
    private const float SummaryHeight = 20f;
    private const float NoticeHeight = 84f;
    private const float EditWidth = 62f;
    private const float InviteWidth = 68f;
    private const float LeaveWidth = 150f;
    private const float ActionHeight = 26f;

    // Tops of the chosen member's lines, from the card's top; all of them end above the highest button.
    public const float MemberNameTop = 8f;
    public const float MemberMetaTop = 30f;
    public const float MemberPresenceTop = 46f;

    public static GuildLayout For(in RectangleF content, bool invites)
    {
        RectangleF banner = new(content.X, content.Y, content.Width, BannerHeight);
        RectangleF chat = new(banner.Right - UiMetrics.CardInset - ChatWidth, banner.Y + ((BannerHeight - ActionHeight) * 0.5f), ChatWidth, ActionHeight);
        float bodyTop = banner.Bottom + UiMetrics.WindowCardGap;
        SocialModalLayout.SplitColumns(new RectangleF(content.X, bodyTop, content.Width, content.Bottom - bodyTop), out RectangleF left, out RectangleF right);
        RectangleF inner = SocialModalLayout.Inner(in left);
        SocialFilterBar filter = SocialFilterBar.For(in inner);
        RectangleF summary = new(inner.X, filter.Search.Bottom + UiMetrics.Space2, inner.Width, SummaryHeight);
        RectangleF list = new(inner.X, summary.Bottom, inner.Width, inner.Bottom - summary.Bottom);

        RectangleF notice = new(right.X, right.Y, right.Width, NoticeHeight);
        float noticeX = notice.X + UiMetrics.CardInset;
        float noticeWidth = notice.Width - (UiMetrics.CardInset * 2f);
        RectangleF edit = new(notice.Right - UiMetrics.CardInset - EditWidth, notice.Y + 6f, EditWidth, 22f);
        RectangleF noticeInput = new(noticeX, notice.Bottom - UiMetrics.CardInset - UiTextField.Height, noticeWidth, UiTextField.Height);

        float guildHeight = UiMetrics.CardInset + ActionHeight + UiMetrics.CardInset + (invites ? UiTextField.Height + UiMetrics.Space2 : 0f);
        RectangleF guild = new(right.X, right.Bottom - guildHeight, right.Width, guildHeight);
        RectangleF guildInner = SocialModalLayout.Inner(in guild);
        RectangleF invite = invites ? new RectangleF(guildInner.Right - InviteWidth, guildInner.Y, InviteWidth, UiTextField.Height) : default;
        RectangleF inviteInput = invites
            ? new RectangleF(guildInner.X, guildInner.Y, invite.X - UiMetrics.Space2 - guildInner.X, UiTextField.Height)
            : default;
        RectangleF leave = new(guildInner.Right - LeaveWidth, guildInner.Bottom - ActionHeight, LeaveWidth, ActionHeight);

        float memberTop = notice.Bottom + UiMetrics.WindowCardGap;
        RectangleF member = new(right.X, memberTop, right.Width, guild.Y - UiMetrics.WindowCardGap - memberTop);
        return new GuildLayout(banner, chat, left, filter, summary, list, notice, edit, noticeInput, member, guild, inviteInput, invite, leave);
    }

    /// <summary>
    /// The chosen member's buttons, from the card's end: handing over and kicking, the party invite above them, then whisper
    /// and the rank change. A button that does not apply is empty.
    /// </summary>
    public (RectangleF Whisper, RectangleF Rank, RectangleF Party, RectangleF Transfer, RectangleF Kick) Actions(bool online, GuildMemberRights rights)
    {
        const float gap = 6f;
        float x = this.MemberCard.X + UiMetrics.CardInset;
        float width = this.MemberCard.Width - (UiMetrics.CardInset * 2f);
        float half = MathF.Floor((width - gap) * 0.5f);
        float bottom = this.MemberCard.Bottom - UiMetrics.Space2 - ActionHeight;
        float middle = bottom - gap - ActionHeight;
        float top = middle - gap - ActionHeight;
        float second = x + half + gap;
        float rest = width - half - gap;

        return (
            online ? new RectangleF(x, top, half, ActionHeight) : default,
            rights.CanPromote || rights.CanDemote ? new RectangleF(second, top, rest, ActionHeight) : default,
            online ? new RectangleF(x, middle, width, ActionHeight) : default,
            rights.CanTransfer ? new RectangleF(x, bottom, half, ActionHeight) : default,
            rights.CanKick ? new RectangleF(second, bottom, rest, ActionHeight) : default);
    }
}
