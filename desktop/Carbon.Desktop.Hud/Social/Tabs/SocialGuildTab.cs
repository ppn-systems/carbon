// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>
/// Guild management tab when the local player belongs to a guild (ADR-060, ADR-066):
/// banner with BXH rank, power, founded date, searchable member roster, editable notice/MOTD,
/// officer invite card, member action panel, and leave/disband confirmation.
/// </summary>
internal sealed class SocialGuildTab
{
    private const int CachedRowCapacity = 24;

    // Tops of the member card's lines, from the card's top; all of them end above the party invite button.
    internal const float MemberNameTop = 8f;
    internal const float MemberMetaTop = 28f;
    internal const float MemberPresenceTop = 10f;

    private readonly List<GuildMemberEntry> _filtered = new(SocialLimits.MaxGuildMembers);
    private readonly CachedLabel<(string Tag, string Name)> _bannerTitle = new();
    private readonly CachedLabel<(int Online, int Total, ulong Power, ushort Rank, long Created, int Version)> _bannerMeta = new();
    private readonly CachedLabel<(GuildRank Rank, int Online, int Total, int Version)> _rosterHeader = new();
    private readonly CachedLabel<(GuildRank Rank, ulong Power, byte ClassId, int Version)>[] _rowSubs = CachedLabel<(GuildRank Rank, ulong Power, byte ClassId, int Version)>.Rows(CachedRowCapacity);
    private readonly CachedLabel<(long Bucket, int Version)>[] _rowSeen = CachedLabel<(long Bucket, int Version)>.Rows(CachedRowCapacity);
    private readonly CachedLabel<(GuildRank Rank, ulong Power, byte ClassId, int Version)> _selMeta = new();
    private readonly CachedLabel<(long Bucket, int Version)> _selSeen = new();

    private SocialSnapshot? _lastFilteredSnapshot;
    private bool _lastOnlineOnly;
    private string? _lastFilterText;

    public IReadOnlyList<GuildMemberEntry> CollectFiltered(SocialSnapshot snapshot, SocialModalState state)
    {
        string rawText = state.MemberSearchInput.Text;
        if (ReferenceEquals(_lastFilteredSnapshot, snapshot) &&
            _lastOnlineOnly == state.GuildOnlineOnly &&
            string.Equals(_lastFilterText, rawText, StringComparison.Ordinal))
        {
            return _filtered;
        }

        _lastFilteredSnapshot = snapshot;
        _lastOnlineOnly = state.GuildOnlineOnly;
        _lastFilterText = rawText;
        _filtered.Clear();
        string query = rawText.Trim();
        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            GuildMemberEntry m = snapshot.Members[i];
            if (state.GuildOnlineOnly && !m.Online)
            {
                continue;
            }

            if (query.Length > 0 && !m.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            _filtered.Add(m);
        }

        return _filtered;
    }

    public static void ComputeRects(
        in RectangleF content,
        float scale,
        out RectangleF bannerRect,
        out RectangleF guildChatBtn,
        out RectangleF leftPane,
        out RectangleF searchBox,
        out RectangleF filterAll,
        out RectangleF filterOnline,
        out RectangleF listRect,
        out RectangleF rightPane,
        out RectangleF noticeCard,
        out RectangleF noticeEditBtn,
        out RectangleF noticeInput,
        out RectangleF detailCard,
        out RectangleF inviteCard,
        out RectangleF inviteInput,
        out RectangleF inviteBtn,
        out RectangleF footerBtn)
    {
        float gap = MathF.Round(8f * scale);
        float bannerH = MathF.Round(SocialModalLayout.BannerHeight * scale);
        bannerRect = new RectangleF(content.X, content.Y, content.Width, bannerH);

        float pad = MathF.Round(10f * scale);
        float btnH = MathF.Round(26f * scale);
        float chatBtnW = MathF.Round(96f * scale);
        guildChatBtn = new RectangleF(bannerRect.Right - pad - chatBtnW, bannerRect.Y + MathF.Floor((bannerH - btnH) * 0.5f), chatBtnW, btnH);

        RectangleF body = new(content.X, bannerRect.Bottom + gap, content.Width, content.Bottom - (bannerRect.Bottom + gap));
        SocialModalLayout.SplitColumns(body, scale, out leftPane, out rightPane);

        float inputH = MathF.Round(28f * scale);
        float filterW = MathF.Round(72f * scale);
        filterOnline = new RectangleF(leftPane.Right - pad - filterW, leftPane.Y + pad, filterW, inputH);
        filterAll = new RectangleF(filterOnline.X - MathF.Round(6f * scale) - filterW, leftPane.Y + pad, filterW, inputH);
        searchBox = new RectangleF(leftPane.X + pad, leftPane.Y + pad, MathF.Max(40f, filterAll.X - MathF.Round(6f * scale) - (leftPane.X + pad)), inputH);
        float summaryH = MathF.Round(18f * scale);
        float listTop = searchBox.Bottom + MathF.Round(6f * scale) + summaryH;
        listRect = new RectangleF(leftPane.X + pad, listTop, leftPane.Width - (pad * 2f), leftPane.Bottom - pad - listTop);

        float noticeH = MathF.Round(84f * scale);
        noticeCard = new RectangleF(rightPane.X, rightPane.Y, rightPane.Width, noticeH);
        float editBtnW = MathF.Round(62f * scale);
        noticeEditBtn = new RectangleF(noticeCard.Right - pad - editBtnW, noticeCard.Y + MathF.Round(6f * scale), editBtnW, MathF.Round(22f * scale));
        noticeInput = new RectangleF(noticeCard.X + pad, noticeCard.Bottom - pad - inputH, noticeCard.Width - (pad * 2f), inputH);

        float footerH = MathF.Round(30f * scale);
        footerBtn = new RectangleF(rightPane.X, rightPane.Bottom - footerH, rightPane.Width, footerH);

        float inviteH = MathF.Round(68f * scale);
        float midTop = noticeCard.Bottom + gap;
        float midBottom = footerBtn.Y - gap;

        inviteCard = new RectangleF(rightPane.X, midBottom - inviteH, rightPane.Width, inviteH);
        float invBtnW = MathF.Round(64f * scale);
        inviteBtn = new RectangleF(inviteCard.Right - pad - invBtnW, inviteCard.Bottom - pad - inputH, invBtnW, inputH);
        inviteInput = new RectangleF(inviteCard.X + pad, inviteBtn.Y, MathF.Max(40f, inviteBtn.X - MathF.Round(6f * scale) - (inviteCard.X + pad)), inputH);

        detailCard = new RectangleF(rightPane.X, midTop, rightPane.Width, Math.Max(60f, inviteCard.Y - gap - midTop));
    }

    public static void ComputeMemberButtons(
        in RectangleF detailCard,
        float scale,
        bool online,
        bool canPromote,
        bool canDemote,
        bool canTransfer,
        bool canKick,
        out RectangleF whisperRect,
        out RectangleF rankRect,
        out RectangleF transferRect,
        out RectangleF kickRect)
    {
        float pad = MathF.Round(10f * scale);
        float btnH = MathF.Round(26f * scale);
        float gap = MathF.Round(6f * scale);
        float row2Y = detailCard.Bottom - pad - btnH;
        float row1Y = row2Y - gap - btnH;
        float halfW = MathF.Floor((detailCard.Width - (pad * 2f) - gap) * 0.5f);

        whisperRect = online ? new RectangleF(detailCard.X + pad, row1Y, halfW, btnH) : RectangleF.Empty;
        rankRect = (canPromote || canDemote) ? new RectangleF(detailCard.X + pad + halfW + gap, row1Y, detailCard.Width - (pad * 2f) - halfW - gap, btnH) : RectangleF.Empty;
        transferRect = canTransfer ? new RectangleF(detailCard.X + pad, row2Y, halfW, btnH) : RectangleF.Empty;
        kickRect = canKick ? new RectangleF(detailCard.X + pad + halfW + gap, row2Y, detailCard.Width - (pad * 2f) - halfW - gap, btnH) : RectangleF.Empty;
    }

    public bool HandleClick(
        ISocialSession social,
        SocialModalState state,
        ChatPanelState chat,
        string selfName,
        in RectangleF content,
        float scale,
        Vector2 mouse)
    {
        SocialSnapshot snapshot = social.Snapshot;
        ComputeRects(
            content,
            scale,
            out _,
            out RectangleF guildChatBtn,
            out _,
            out RectangleF searchBox,
            out RectangleF filterAll,
            out RectangleF filterOnline,
            out RectangleF listRect,
            out _,
            out _,
            out RectangleF noticeEditBtn,
            out RectangleF noticeInput,
            out RectangleF detailCard,
            out _,
            out RectangleF inviteInput,
            out RectangleF inviteBtn,
            out RectangleF footerBtn);

        if (guildChatBtn.Contains(mouse))
        {
            chat.BeginGuildTyping();
            state.Close();
            return true;
        }

        if (searchBox.Contains(mouse))
        {
            state.FocusInput(state.MemberSearchInput);
            return true;
        }

        if (filterAll.Contains(mouse))
        {
            state.BlurAllInputs();
            state.GuildOnlineOnly = false;
            state.ScrollRows = 0;
            return true;
        }

        if (filterOnline.Contains(mouse))
        {
            state.BlurAllInputs();
            state.GuildOnlineOnly = true;
            state.ScrollRows = 0;
            return true;
        }

        bool canEditNotice = snapshot.MyRank >= GuildRank.Officer;
        if (canEditNotice && noticeEditBtn.Contains(mouse))
        {
            if (state.IsEditingNotice)
            {
                this.SaveNotice(social, state);
            }
            else
            {
                state.IsEditingNotice = true;
                state.NoticeInput.SetText(snapshot.GuildNotice);
                state.FocusInput(state.NoticeInput);
            }

            return true;
        }

        if (canEditNotice && state.IsEditingNotice && noticeInput.Contains(mouse))
        {
            state.FocusInput(state.NoticeInput);
            return true;
        }

        bool canInvite = snapshot.MyRank >= GuildRank.Officer;
        if (canInvite && inviteInput.Contains(mouse))
        {
            state.FocusInput(state.InviteMemberInput);
            return true;
        }

        if (canInvite && inviteBtn.Contains(mouse))
        {
            state.BlurAllInputs();
            this.SubmitInvite(social, state);
            return true;
        }

        if (footerBtn.Contains(mouse))
        {
            bool leaderCanDisband = snapshot.MyRank == GuildRank.Leader;
            if (leaderCanDisband && snapshot.Members.Count > 1)
            {
                state.OpenConfirm(SocialConfirmKind.DisbandGuild, snapshot.GuildName);
            }
            else
            {
                state.OpenConfirm(SocialConfirmKind.LeaveGuild, snapshot.GuildName);
            }

            return true;
        }

        IReadOnlyList<GuildMemberEntry> members = this.CollectFiltered(snapshot, state);
        if (listRect.Contains(mouse))
        {
            state.BlurAllInputs();
            float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
            int visible = Math.Max(1, (int)(listRect.Height / rowH));
            state.ScrollRows = Math.Clamp(state.ScrollRows, 0, Math.Max(0, members.Count - visible));
            int idx = SocialModalLayout.RowAt(mouse.Y, listRect.Y, rowH, state.ScrollRows, visible, members.Count);
            if (idx >= 0)
            {
                state.SelectedMemberName = members[idx].Name;
            }

            return true;
        }

        if (this.TryGetSelectedMember(snapshot, state, out GuildMemberEntry selected))
        {
            bool isSelf = string.Equals(selected.Name, selfName, StringComparison.OrdinalIgnoreCase);
            if (!isSelf)
            {
                bool canPromote = snapshot.MyRank == GuildRank.Leader && selected.Rank == GuildRank.Member;
                bool canDemote = snapshot.MyRank == GuildRank.Leader && selected.Rank == GuildRank.Officer;
                bool canTransfer = snapshot.MyRank == GuildRank.Leader;
                bool canKick = snapshot.MyRank >= GuildRank.Officer && selected.Rank >= GuildRank.Member && snapshot.MyRank > selected.Rank;
                ComputeMemberButtons(detailCard, scale, selected.Online, canPromote, canDemote, canTransfer, canKick, out RectangleF whisperRect, out RectangleF rankRect, out RectangleF transferRect, out RectangleF kickRect);

                if (selected.Online && whisperRect.Contains(mouse))
                {
                    chat.BeginWhisper(selected.Name);
                    state.Close();
                    return true;
                }

                if (selected.Online && SocialSkinPrimitives.PartyButtonRect(detailCard, whisperRect, scale).Contains(mouse))
                {
                    state.PendingPartyInvite = selected.Name;
                    state.BlurAllInputs();
                    return true;
                }

                if ((canPromote || canDemote) && rankRect.Contains(mouse))
                {
                    _ = social.TryGuild(canPromote ? GuildAction.Promote : GuildAction.Demote, selected.Name);
                    state.BlurAllInputs();
                    return true;
                }

                if (canTransfer && transferRect.Contains(mouse))
                {
                    state.OpenConfirm(SocialConfirmKind.TransferLeader, selected.Name);
                    return true;
                }

                if (canKick && kickRect.Contains(mouse))
                {
                    state.OpenConfirm(SocialConfirmKind.KickMember, selected.Name);
                    return true;
                }
            }
        }

        state.BlurAllInputs();
        return false;
    }

    public bool HandleScroll(ISocialSession social, SocialModalState state, in RectangleF content, float scale, Vector2 mouse, int delta)
    {
        ComputeRects(
            content,
            scale,
            out _,
            out _,
            out RectangleF leftPane,
            out _,
            out _,
            out _,
            out RectangleF listRect,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _,
            out _);

        if (!leftPane.Contains(mouse))
        {
            return false;
        }

        int count = this.CollectFiltered(social.Snapshot, state).Count;
        float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
        int visible = Math.Max(1, (int)(listRect.Height / rowH));
        state.ScrollRows = MenuListScrollbar.StepWheel(wheelDeltaY: -delta, totalCount: count, visibleRows: visible, scrollOffset: state.ScrollRows);
        return true;
    }

    public void SaveNotice(ISocialSession social, SocialModalState state)
    {
        if (social.TryGuild(GuildAction.SetNotice, string.Empty, notice: state.NoticeInput.Text))
        {
            state.IsEditingNotice = false;
            state.BlurAllInputs();
        }
    }

    public void SubmitInvite(ISocialSession social, SocialModalState state)
    {
        string target = state.InviteMemberInput.Text.Trim();
        if (target.Length > 0)
        {
            // The name stays until the server accepts it, so a wrong one can be corrected.
            _ = social.TryGuild(GuildAction.Invite, target);
        }
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        ISocialSession social,
        SocialModalState state,
        string selfName,
        in RectangleF content,
        float scale,
        SocialPointer pointer)
    {
        SocialSnapshot snapshot = social.Snapshot;
        ComputeRects(
            content,
            scale,
            out RectangleF bannerRect,
            out RectangleF guildChatBtn,
            out RectangleF leftPane,
            out RectangleF searchBox,
            out RectangleF filterAll,
            out RectangleF filterOnline,
            out RectangleF listRect,
            out _,
            out RectangleF noticeCard,
            out RectangleF noticeEditBtn,
            out RectangleF noticeInput,
            out RectangleF detailCard,
            out RectangleF inviteCard,
            out RectangleF inviteInput,
            out RectangleF inviteBtn,
            out RectangleF footerBtn);

        UiSurface.DrawCard(spriteBatch, skin, bannerRect);
        SocialSkinPrimitives.DrawButton(spriteBatch, skin, guildChatBtn, UiButtonKind.Secondary, pointer.State(guildChatBtn));
        UiSurface.DrawCard(spriteBatch, skin, leftPane);
        UiSurface.DrawCard(spriteBatch, skin, noticeCard);
        UiSurface.DrawCard(spriteBatch, skin, detailCard);
        UiSurface.DrawCard(spriteBatch, skin, inviteCard);

        state.MemberSearchInput.DrawSkin(spriteBatch, skin, searchBox, pointer.Over(searchBox));
        SocialSkinPrimitives.DrawButton(spriteBatch, skin, filterAll, UiButtonKind.Secondary, pointer.State(filterAll), selected: !state.GuildOnlineOnly);
        SocialSkinPrimitives.DrawButton(spriteBatch, skin, filterOnline, UiButtonKind.Secondary, pointer.State(filterOnline), selected: state.GuildOnlineOnly);

        if (snapshot.MyRank >= GuildRank.Officer)
        {
            SocialSkinPrimitives.DrawButton(spriteBatch, skin, noticeEditBtn, state.IsEditingNotice ? UiButtonKind.Primary : UiButtonKind.Secondary, pointer.State(noticeEditBtn));
            if (state.IsEditingNotice)
            {
                state.NoticeInput.DrawSkin(spriteBatch, skin, noticeInput, pointer.Over(noticeInput));
            }

            state.InviteMemberInput.DrawSkin(spriteBatch, skin, inviteInput, pointer.Over(inviteInput));
            bool canSendInv = state.InviteMemberInput.Text.Trim().Length > 0;
            SocialSkinPrimitives.DrawButton(spriteBatch, skin, inviteBtn, UiButtonKind.Primary, pointer.State(inviteBtn, canSendInv));
        }

        SocialSkinPrimitives.DrawButton(spriteBatch, skin, footerBtn, UiButtonKind.Danger, pointer.State(footerBtn));

        IReadOnlyList<GuildMemberEntry> items = this.CollectFiltered(snapshot, state);
        float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
        int visible = Math.Max(1, (int)(listRect.Height / rowH));
        int offset = Math.Clamp(state.ScrollRows, 0, Math.Max(0, items.Count - visible));
        state.ScrollRows = offset;
        float rowW = items.Count > visible ? listRect.Width - MathF.Round(10f * scale) : listRect.Width;

        for (int r = 0; r < visible && (offset + r) < items.Count; r++)
        {
            GuildMemberEntry m = items[offset + r];
            RectangleF rowRect = new(listRect.X, listRect.Y + (r * rowH), rowW, rowH - 2f);
            bool selected = string.Equals(m.Name, state.SelectedMemberName, StringComparison.OrdinalIgnoreCase);
            bool hovered = pointer.Over(rowRect);
            SocialSkinPrimitives.DrawRowSlot(spriteBatch, skin, rowRect, hovered, selected);
        }

        if (this.TryGetSelectedMember(snapshot, state, out GuildMemberEntry sel) &&
            !string.Equals(sel.Name, selfName, StringComparison.OrdinalIgnoreCase))
        {
            bool canPromote = snapshot.MyRank == GuildRank.Leader && sel.Rank == GuildRank.Member;
            bool canDemote = snapshot.MyRank == GuildRank.Leader && sel.Rank == GuildRank.Officer;
            bool canTransfer = snapshot.MyRank == GuildRank.Leader;
            bool canKick = snapshot.MyRank >= GuildRank.Officer && sel.Rank >= GuildRank.Member && snapshot.MyRank > sel.Rank;
            ComputeMemberButtons(detailCard, scale, sel.Online, canPromote, canDemote, canTransfer, canKick, out RectangleF whisperRect, out RectangleF rankRect, out RectangleF transferRect, out RectangleF kickRect);
            if (sel.Online)
            {
                SocialSkinPrimitives.DrawButton(spriteBatch, skin, whisperRect, UiButtonKind.Primary, pointer.State(whisperRect));
                RectangleF partyRect = SocialSkinPrimitives.PartyButtonRect(detailCard, whisperRect, scale);
                SocialSkinPrimitives.DrawButton(spriteBatch, skin, partyRect, UiButtonKind.Secondary, pointer.State(partyRect));
            }

            if (canPromote || canDemote)
            {
                SocialSkinPrimitives.DrawButton(spriteBatch, skin, rankRect, UiButtonKind.Secondary, pointer.State(rankRect));
            }

            if (canTransfer)
            {
                SocialSkinPrimitives.DrawButton(spriteBatch, skin, transferRect, UiButtonKind.Secondary, pointer.State(transferRect));
            }

            if (canKick)
            {
                SocialSkinPrimitives.DrawButton(spriteBatch, skin, kickRect, UiButtonKind.Danger, pointer.State(kickRect));
            }
        }
    }

    public void DrawGeometry(
        GeometryBatch batch,
        ISocialSession social,
        SocialModalState state,
        GameFontSet fonts,
        in RectangleF content,
        float scale)
    {
        SocialSnapshot snapshot = social.Snapshot;
        ComputeRects(
            content,
            scale,
            out RectangleF bannerRect,
            out _,
            out _,
            out RectangleF searchBox,
            out _,
            out _,
            out RectangleF listRect,
            out _,
            out _,
            out _,
            out RectangleF noticeInput,
            out _,
            out _,
            out RectangleF inviteInput,
            out _,
            out _);

        SocialGlyphs.DrawGuildCrest(batch, new Vector2(MathF.Floor(bannerRect.X + 24f), MathF.Floor(bannerRect.Y + (bannerRect.Height * 0.5f))));
        state.MemberSearchInput.DrawCaret(batch, fonts.Ui, searchBox);
        if (snapshot.MyRank >= GuildRank.Officer)
        {
            if (state.IsEditingNotice)
            {
                state.NoticeInput.DrawCaret(batch, fonts.Ui, noticeInput);
            }

            state.InviteMemberInput.DrawCaret(batch, fonts.Ui, inviteInput);
        }

        IReadOnlyList<GuildMemberEntry> items = this.CollectFiltered(snapshot, state);
        float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
        int visible = Math.Max(1, (int)(listRect.Height / rowH));
        int offset = Math.Clamp(state.ScrollRows, 0, Math.Max(0, items.Count - visible));
        bool hasScrollbar = items.Count > visible;
        float rowW = hasScrollbar ? listRect.Width - MathF.Round(10f * scale) : listRect.Width;

        for (int r = 0; r < visible && (offset + r) < items.Count; r++)
        {
            GuildMemberEntry m = items[offset + r];
            RectangleF rowRect = new(listRect.X, listRect.Y + (r * rowH), rowW, rowH - 2f);
            Vector2 dot = new(MathF.Floor(rowRect.X + 14f), MathF.Floor(rowRect.Y + (rowRect.Height * 0.5f)));
            if (m.Online)
            {
                batch.FillCircle(dot, 6f, UiPalette.ConfirmBorder with { A = 56 }, 12);
            }

            batch.FillCircle(dot, 3.5f, m.Online ? UiPalette.ConfirmBorder : UiPalette.TextMuted, 12);
            SocialGlyphs.DrawRankMark(batch, m.Rank, new Vector2(MathF.Floor(rowRect.X + 28f), MathF.Floor(rowRect.Y + 13f)));
        }

        if (hasScrollbar)
        {
            RectangleF trackBounds = SocialModalLayout.ScrollbarTrackRect(listRect, scale);
            MenuListScrollbar.ComputeGeometry(trackBounds.X, trackBounds.Y, trackBounds.Height, items.Count, visible, offset, out RectangleF track, out RectangleF thumb);
            batch.FillRectangle(track, UiPalette.GaugeTrack);
            batch.FillRectangle(thumb, UiPalette.TextMuted);
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        ISocialSession social,
        SocialModalState state,
        string selfName,
        in RectangleF content,
        float scale,
        DateTimeOffset nowUtc,
        SocialPointer pointer)
    {
        SocialSnapshot snapshot = social.Snapshot;
        ComputeRects(
            content,
            scale,
            out RectangleF bannerRect,
            out RectangleF guildChatBtn,
            out RectangleF leftPane,
            out RectangleF searchBox,
            out RectangleF filterAll,
            out RectangleF filterOnline,
            out RectangleF listRect,
            out _,
            out RectangleF noticeCard,
            out RectangleF noticeEditBtn,
            out RectangleF noticeInput,
            out RectangleF detailCard,
            out RectangleF inviteCard,
            out RectangleF inviteInput,
            out RectangleF inviteBtn,
            out RectangleF footerBtn);

        BitmapFont ui = fonts.Ui;
        BitmapFont cap = fonts.Caption;

        int localeVer = GameText.Current.Version;

        // Top Banner
        string bannerTitle = _bannerTitle.Get((snapshot.GuildTag, snapshot.GuildName), static k => $"[{k.Tag}] {k.Name}");
        float bannerTextX = MathF.Floor(bannerRect.X + 44f);
        float bannerTextW = MathF.Max(100f, guildChatBtn.X - bannerTextX - 10f);
        SocialSkinPrimitives.DrawRowText(spriteBatch, ui, bannerTitle, new Vector2(bannerTextX, MathF.Floor(bannerRect.Y + 8f)), bannerTextW, UiPalette.TextPrimary, pointer, in bannerRect);

        int onlineCount = 0;
        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            if (snapshot.Members[i].Online)
            {
                onlineCount++;
            }
        }

        string bannerMeta = _bannerMeta.Get(
            (onlineCount, snapshot.Members.Count, snapshot.GuildTotalPower, snapshot.GuildLeaderboardRank, snapshot.GuildCreatedUnixSeconds, localeVer),
            static k =>
            {
                string rankPart = k.Rank > 0
                    ? GameText.Format("social.guild.bxh_rank", new TextArg("rank", k.Rank))
                    : string.Empty;
                string foundedPart = SocialTimeFormatter.FormatFoundedDate(k.Created);
                return GameText.Format(
                    "social.guild.banner_stats",
                    new TextArg("online", k.Online),
                    new TextArg("count", k.Total),
                    new TextArg("max", SocialLimits.MaxGuildMembers),
                    new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(k.Power)),
                    new TextArg("founded", foundedPart),
                    new TextArg("rank", rankPart.Length > 0 ? rankPart : "-"));
            });
        SocialSkinPrimitives.DrawRowText(spriteBatch, cap, bannerMeta, new Vector2(bannerTextX, MathF.Floor(bannerRect.Y + 30f)), bannerTextW, UiPalette.TextMuted, pointer, in bannerRect);
        UiButton.DrawLabel(spriteBatch, cap, GameText.Get("social.guild.chat_btn"), in guildChatBtn, pointer.State(guildChatBtn), 1f);

        // Left: Member list
        state.MemberSearchInput.DrawText(spriteBatch, ui, searchBox, GameText.Get("social.search_placeholder"));
        UiButton.DrawLabel(spriteBatch, cap, GameText.Get("social.filter.all"), in filterAll, pointer.State(filterAll), 1f);
        UiButton.DrawLabel(spriteBatch, cap, GameText.Get("social.filter.online"), in filterOnline, pointer.State(filterOnline), 1f);

        string rosterHeader = _rosterHeader.Get(
            (snapshot.MyRank, onlineCount, snapshot.Members.Count, localeVer),
            static k => GameText.Format("social.guild.my_rank_line", new TextArg("rank", SocialTimeFormatter.RankName(k.Rank)), new TextArg("online", k.Online), new TextArg("total", k.Total)));
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, cap, rosterHeader.AsSpan(), new Vector2(MathF.Floor(searchBox.X), MathF.Floor(searchBox.Bottom + 4f)), leftPane.Width - 20f, UiPalette.TextMuted, UiPalette.TextOutline, 1f);

        IReadOnlyList<GuildMemberEntry> members = this.CollectFiltered(snapshot, state);
        if (members.Count == 0)
        {
            SocialSkinPrimitives.DrawHint(spriteBatch, ui, GameText.Get("social.empty.search"), in listRect, UiPalette.TextMuted, UiMetrics.BodyScale);
        }
        else
        {
            float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
            int visible = Math.Max(1, (int)(listRect.Height / rowH));
            int offset = Math.Clamp(state.ScrollRows, 0, Math.Max(0, members.Count - visible));
            float rowW = members.Count > visible ? listRect.Width - MathF.Round(10f * scale) : listRect.Width;

            for (int r = 0; r < visible && (offset + r) < members.Count; r++)
            {
                GuildMemberEntry m = members[offset + r];
                RectangleF rowRect = new(listRect.X, listRect.Y + (r * rowH), rowW, rowH - 2f);
                float nameX = MathF.Floor(rowRect.X + (m.Rank >= GuildRank.Officer ? 38f : 26f));
                string statusText = m.Online
                    ? GameText.Get("social.online")
                    : (r < CachedRowCapacity
                        ? _rowSeen[r].Get((SocialTimeFormatter.LastOnlineBucket(m.LastOnlineUnixSeconds, nowUtc), localeVer), _ => SocialTimeFormatter.FormatLastOnline(m.LastOnlineUnixSeconds, nowUtc))
                        : SocialTimeFormatter.FormatLastOnline(m.LastOnlineUnixSeconds, nowUtc));
                float statusRawW = cap.MeasureString(statusText.AsSpan(), default, 1f).Width;
                float statusW = statusRawW + 10f;
                float nameMaxW = MathF.Max(60f, rowRect.Right - nameX - statusW);

                SocialSkinPrimitives.DrawRowText(spriteBatch, ui, m.Name, new Vector2(nameX, MathF.Floor(rowRect.Y + 4f)), nameMaxW, m.Online ? UiPalette.TextPrimary : UiPalette.TextMuted, pointer, in rowRect, UiMetrics.BodyScale);

                string sub = r < CachedRowCapacity
                    ? _rowSubs[r].Get((m.Rank, m.Power, m.ClassId, localeVer), static k => $"{SocialTimeFormatter.RankName(k.Rank)} · {SocialTimeFormatter.LevelAndClass(k.Power, k.ClassId)}")
                    : $"{SocialTimeFormatter.RankName(m.Rank)} · {SocialTimeFormatter.LevelAndClass(m.Power, m.ClassId)}";
                NineSliceUiSkin.DrawTruncatedOutlinedString(
                    spriteBatch,
                    cap,
                    sub.AsSpan(),
                    new Vector2(nameX, MathF.Floor(rowRect.Y + 22f)),
                    nameMaxW,
                    m.Rank == GuildRank.Leader ? UiPalette.TextPrimary : UiPalette.TextMuted,
                    UiPalette.TextOutline,
                    1f);

                float rx = MathF.Floor(rowRect.Right - 10f - statusRawW);
                spriteBatch.DrawOutlinedString(cap, statusText, new Vector2(rx, MathF.Floor(rowRect.Y + 13f)), m.Online ? UiPalette.ConfirmBorder : UiPalette.TextMuted, UiPalette.TextOutline, 1, 1f);
            }
        }

        // Right top: Guild Notice / MOTD
        float npad = MathF.Round(10f * scale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, ui, GameText.Get("social.guild.notice_title").AsSpan(), new Vector2(MathF.Floor(noticeCard.X + npad), MathF.Floor(noticeCard.Y + 8f)), noticeCard.Width - 88f, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
        if (snapshot.MyRank >= GuildRank.Officer)
        {
            string btnLabel = GameText.Get(state.IsEditingNotice ? "social.guild.notice_save" : "social.guild.notice_edit");
            UiButton.DrawLabel(spriteBatch, cap, btnLabel, in noticeEditBtn, pointer.State(noticeEditBtn), 1f);
        }

        if (state.IsEditingNotice && snapshot.MyRank >= GuildRank.Officer)
        {
            state.NoticeInput.DrawText(spriteBatch, ui, noticeInput, GameText.Get("social.guild.notice_placeholder"));
        }
        else
        {
            string noticeBody = snapshot.GuildNotice.Length > 0 ? snapshot.GuildNotice : GameText.Get("social.guild.notice_empty");
            TextLayoutOptions wrap = new(noticeCard.Width - (npad * 2f), wordWrap: true);
            spriteBatch.DrawOutlinedString(
                cap,
                noticeBody.AsSpan(),
                new Vector2(MathF.Floor(noticeCard.X + npad), MathF.Floor(noticeCard.Y + 32f)),
                in wrap,
                snapshot.GuildNotice.Length > 0 ? UiPalette.TextPrimary : UiPalette.TextMuted,
                UiPalette.TextOutline,
                1,
                1f);
        }

        // Right middle: Selected member details
        if (!this.TryGetSelectedMember(snapshot, state, out GuildMemberEntry selected))
        {
            SocialSkinPrimitives.DrawHint(spriteBatch, cap, GameText.Get("social.guild.select_member_hint"), in detailCard, UiPalette.TextMuted);
        }
        else
        {
            float dx = MathF.Floor(detailCard.X + npad);
            float dw = detailCard.Width - (npad * 2f);
            string seen = selected.Online
                ? GameText.Get("social.online")
                : _selSeen.Get((SocialTimeFormatter.LastOnlineBucket(selected.LastOnlineUnixSeconds, nowUtc), localeVer), _ => GameText.Format("social.last_seen_label", new TextArg("time", SocialTimeFormatter.FormatLastOnline(selected.LastOnlineUnixSeconds, nowUtc))));

            // Presence shares the name's line: the card's lower rows belong to the action buttons.
            float seenWidth = MathF.Ceiling(cap.MeasureString(seen, TextLayoutOptions.Default, 1f).Width);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, ui, selected.Name.AsSpan(), new Vector2(dx, MathF.Floor(detailCard.Y + MemberNameTop)), dw - seenWidth - npad, UiPalette.TextPrimary, UiPalette.TextOutline, 1f);
            string memberMeta = _selMeta.Get((selected.Rank, selected.Power, selected.ClassId, localeVer), static k => $"{SocialTimeFormatter.RankName(k.Rank)} · {SocialTimeFormatter.LevelAndClass(k.Power, k.ClassId)}");
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, cap, memberMeta.AsSpan(), new Vector2(dx, MathF.Floor(detailCard.Y + MemberMetaTop)), dw, UiPalette.TextPrimary, UiPalette.TextOutline, 1f);

            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, cap, seen.AsSpan(), new Vector2(dx + dw - seenWidth, MathF.Floor(detailCard.Y + MemberPresenceTop)), seenWidth, selected.Online ? UiPalette.ConfirmBorder : UiPalette.TextMuted, UiPalette.TextOutline, 1f);

            bool isSelf = string.Equals(selected.Name, selfName, StringComparison.OrdinalIgnoreCase);
            if (!isSelf)
            {
                bool canPromote = snapshot.MyRank == GuildRank.Leader && selected.Rank == GuildRank.Member;
                bool canDemote = snapshot.MyRank == GuildRank.Leader && selected.Rank == GuildRank.Officer;
                bool canTransfer = snapshot.MyRank == GuildRank.Leader;
                bool canKick = snapshot.MyRank >= GuildRank.Officer && selected.Rank >= GuildRank.Member && snapshot.MyRank > selected.Rank;
                ComputeMemberButtons(detailCard, scale, selected.Online, canPromote, canDemote, canTransfer, canKick, out RectangleF whisperRect, out RectangleF rankRect, out RectangleF transferRect, out RectangleF kickRect);
                if (selected.Online)
                {
                    UiButton.DrawLabel(spriteBatch, cap, GameText.Get("social.action.whisper"), in whisperRect, pointer.State(whisperRect), 1f);
                    RectangleF partyRect = SocialSkinPrimitives.PartyButtonRect(detailCard, whisperRect, scale);
                    UiButton.DrawLabel(spriteBatch, cap, GameText.Get("social.action.invite_party"), in partyRect, pointer.State(partyRect), 1f);
                }

                if (canPromote || canDemote)
                {
                    UiButton.DrawLabel(spriteBatch, cap, GameText.Get(canPromote ? "social.action.promote" : "social.action.demote"), in rankRect, pointer.State(rankRect), 1f);
                }

                if (canTransfer)
                {
                    UiButton.DrawLabel(spriteBatch, cap, GameText.Get("social.action.make_leader"), in transferRect, pointer.State(transferRect), 1f);
                }

                if (canKick)
                {
                    UiButton.DrawLabel(spriteBatch, cap, GameText.Get("social.action.kick"), in kickRect, pointer.State(kickRect), 1f);
                }
            }
        }

        // Right invite card
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, cap, GameText.Get("social.guild.invite_title").AsSpan(), new Vector2(MathF.Floor(inviteCard.X + npad), MathF.Floor(inviteCard.Y + 8f)), inviteCard.Width - (npad * 2f), UiPalette.TextPrimary, UiPalette.TextOutline, 1f);
        if (snapshot.MyRank >= GuildRank.Officer)
        {
            state.InviteMemberInput.DrawText(spriteBatch, ui, inviteInput, GameText.Get("social.guild.invite_placeholder"));
            UiButton.DrawLabel(spriteBatch, cap, GameText.Get("social.guild.invite_btn"), in inviteBtn, pointer.State(inviteBtn, state.InviteMemberInput.Text.Trim().Length > 0), 1f);
        }
        else
        {
            SocialSkinPrimitives.DrawHint(spriteBatch, cap, GameText.Get("social.guild.officer_only"), new RectangleF(inviteCard.X, inviteCard.Y + 24f, inviteCard.Width, inviteCard.Height - 24f), UiPalette.TextMuted);
        }

        bool isLeaderDisband = snapshot.MyRank == GuildRank.Leader && snapshot.Members.Count > 1;
        string footerLabel = GameText.Get(isLeaderDisband ? "social.guild.disband" : "social.guild.leave");
        UiButton.DrawLabel(spriteBatch, ui, footerLabel, in footerBtn, pointer.State(footerBtn));
    }

    private bool TryGetSelectedMember(SocialSnapshot snapshot, SocialModalState state, out GuildMemberEntry member)
    {
        if (state.SelectedMemberName.Length > 0)
        {
            for (int i = 0; i < snapshot.Members.Count; i++)
            {
                if (string.Equals(snapshot.Members[i].Name, state.SelectedMemberName, StringComparison.OrdinalIgnoreCase))
                {
                    member = snapshot.Members[i];
                    return true;
                }
            }
        }

        if (_filtered.Count > 0)
        {
            member = _filtered[0];
            state.SelectedMemberName = member.Name;
            return true;
        }

        member = default;
        return false;
    }
}
