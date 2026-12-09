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
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>
/// Friends tab of the Social modal (ADR-060, ADR-066): searchable/filterable friends list with class/level/tag/last-online,
/// inline Add Friend form, and selected friend action card.
/// </summary>
internal sealed class SocialFriendsTab
{
    private const int CachedRowCapacity = 24;

    private readonly List<FriendEntry> _filtered = new(SocialLimits.MaxFriends);
    private readonly CachedText _summaryText = new();
    private readonly CachedLabel<(string Tag, string Name)>[] _rowTitles = CachedLabel<(string Tag, string Name)>.Rows(CachedRowCapacity);
    private readonly CachedLabel<(ushort Level, byte ClassId, int Version)>[] _rowSubs = CachedLabel<(ushort Level, byte ClassId, int Version)>.Rows(CachedRowCapacity);
    private readonly CachedLabel<(long Bucket, int Version)>[] _rowSeen = CachedLabel<(long Bucket, int Version)>.Rows(CachedRowCapacity);
    private readonly CachedLabel<(string Tag, string Name)> _selTitle = new();
    private readonly CachedLabel<(ushort Level, byte ClassId, int Version)> _selMeta = new();
    private readonly CachedLabel<(long Bucket, int Version)> _selSeen = new();

    private SocialSnapshot? _lastFilteredSnapshot;
    private bool _lastOnlineOnly;
    private string? _lastFilterText;

    public IReadOnlyList<FriendEntry> CollectFiltered(SocialSnapshot snapshot, SocialModalState state)
    {
        string rawText = state.FriendSearchInput.Text;
        if (ReferenceEquals(_lastFilteredSnapshot, snapshot) &&
            _lastOnlineOnly == state.FriendsOnlineOnly &&
            string.Equals(_lastFilterText, rawText, StringComparison.Ordinal))
        {
            return _filtered;
        }

        _lastFilteredSnapshot = snapshot;
        _lastOnlineOnly = state.FriendsOnlineOnly;
        _lastFilterText = rawText;
        _filtered.Clear();
        string query = rawText.Trim();
        for (int i = 0; i < snapshot.Friends.Count; i++)
        {
            FriendEntry entry = snapshot.Friends[i];
            if (state.FriendsOnlineOnly && !entry.Online)
            {
                continue;
            }

            if (query.Length > 0 && !entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            _filtered.Add(entry);
        }

        return _filtered;
    }

    public static void ComputeRects(
        in RectangleF content,
        float scale,
        out RectangleF leftPane,
        out RectangleF searchBox,
        out RectangleF filterAll,
        out RectangleF filterOnline,
        out RectangleF listRect,
        out RectangleF rightPane,
        out RectangleF addCard,
        out RectangleF addInput,
        out RectangleF addBtn,
        out RectangleF detailCard)
    {
        SocialModalLayout.SplitColumns(content, scale, out leftPane, out rightPane);
        float pad = MathF.Round(10f * scale);
        float gap = MathF.Round(6f * scale);
        float filterW = MathF.Round(56f * scale);
        float inputH = MathF.Round(28f * scale);

        filterOnline = new RectangleF(leftPane.Right - pad - filterW, leftPane.Y + pad, filterW, inputH);
        filterAll = new RectangleF(filterOnline.X - gap - filterW, leftPane.Y + pad, filterW, inputH);
        searchBox = new RectangleF(leftPane.X + pad, leftPane.Y + pad, MathF.Max(40f, filterAll.X - gap - (leftPane.X + pad)), inputH);

        float summaryH = MathF.Round(20f * scale);
        float listTop = searchBox.Bottom + gap + summaryH;
        listRect = new RectangleF(leftPane.X + pad, listTop, leftPane.Width - (pad * 2f), leftPane.Bottom - pad - listTop);

        float addH = MathF.Round(96f * scale);
        addCard = new RectangleF(rightPane.X, rightPane.Y, rightPane.Width, addH);
        float btnW = MathF.Round(68f * scale);
        addBtn = new RectangleF(addCard.Right - pad - btnW, addCard.Bottom - pad - inputH, btnW, inputH);
        addInput = new RectangleF(addCard.X + pad, addBtn.Y, MathF.Max(40f, addBtn.X - gap - (addCard.X + pad)), inputH);

        detailCard = new RectangleF(rightPane.X, addCard.Bottom + MathF.Round(10f * scale), rightPane.Width, rightPane.Bottom - (addCard.Bottom + MathF.Round(10f * scale)));
    }

    public static void ComputeDetailActionButtons(
        in RectangleF detailCard,
        float scale,
        bool canInvite,
        out RectangleF whisperRect,
        out RectangleF inviteRect,
        out RectangleF removeRect)
    {
        float pad = MathF.Round(12f * scale);
        float btnH = MathF.Round(30f * scale);
        float gap = MathF.Round(8f * scale);
        float y = detailCard.Bottom - pad - btnH;
        removeRect = new RectangleF(detailCard.X + pad, y, detailCard.Width - (pad * 2f), btnH);

        if (canInvite)
        {
            float halfW = MathF.Floor((detailCard.Width - (pad * 2f) - gap) * 0.5f);
            float row1Y = removeRect.Y - gap - btnH;
            whisperRect = new RectangleF(detailCard.X + pad, row1Y, halfW, btnH);
            inviteRect = new RectangleF(whisperRect.Right + gap, row1Y, detailCard.Width - (pad * 2f) - halfW - gap, btnH);
        }
        else
        {
            inviteRect = RectangleF.Empty;
            whisperRect = new RectangleF(detailCard.X + pad, removeRect.Y - gap - btnH, detailCard.Width - (pad * 2f), btnH);
        }
    }

    public bool HandleClick(
        ISocialSession social,
        SocialModalState state,
        ChatPanelState chat,
        in RectangleF content,
        float scale,
        Vector2 mouse)
    {
        ComputeRects(
            content,
            scale,
            out _,
            out RectangleF searchBox,
            out RectangleF filterAll,
            out RectangleF filterOnline,
            out RectangleF listRect,
            out _,
            out _,
            out RectangleF addInput,
            out RectangleF addBtn,
            out RectangleF detailCard);

        if (searchBox.Contains(mouse))
        {
            state.FocusInput(state.FriendSearchInput);
            return true;
        }

        if (addInput.Contains(mouse))
        {
            state.FocusInput(state.AddFriendInput);
            return true;
        }

        if (filterAll.Contains(mouse))
        {
            state.BlurAllInputs();
            state.FriendsOnlineOnly = false;
            state.ScrollRows = 0;
            return true;
        }

        if (filterOnline.Contains(mouse))
        {
            state.BlurAllInputs();
            state.FriendsOnlineOnly = true;
            state.ScrollRows = 0;
            return true;
        }

        if (addBtn.Contains(mouse))
        {
            state.BlurAllInputs();
            this.SubmitAddFriend(social, state);
            return true;
        }

        IReadOnlyList<FriendEntry> items = this.CollectFiltered(social.Snapshot, state);
        if (listRect.Contains(mouse))
        {
            state.BlurAllInputs();
            float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
            int visible = Math.Max(1, (int)(listRect.Height / rowH));
            int maxOffset = Math.Max(0, items.Count - visible);
            state.ScrollRows = Math.Clamp(state.ScrollRows, 0, maxOffset);
            int rowIdx = state.ScrollRows + (int)((mouse.Y - listRect.Y) / rowH);
            if ((uint)rowIdx < (uint)items.Count)
            {
                state.SelectedFriendName = items[rowIdx].Name;
            }

            return true;
        }

        if (this.TryGetSelectedFriend(social.Snapshot, state, out FriendEntry selected))
        {
            bool canInvite = CanInviteToGuild(social, selected.Name);
            ComputeDetailActionButtons(detailCard, scale, canInvite, out RectangleF whisperRect, out RectangleF inviteRect, out RectangleF removeRect);
            if (selected.Online && whisperRect.Contains(mouse))
            {
                chat.BeginWhisper(selected.Name);
                state.Close();
                return true;
            }

            if (canInvite && inviteRect.Contains(mouse))
            {
                _ = social.TryGuild(GuildAction.Invite, selected.Name);
                state.BlurAllInputs();
                return true;
            }

            if (removeRect.Contains(mouse))
            {
                state.OpenConfirm(SocialConfirmKind.RemoveFriend, selected.Name);
                return true;
            }
        }

        state.BlurAllInputs();
        return false;
    }

    public bool HandleScroll(ISocialSession social, SocialModalState state, in RectangleF content, float scale, Vector2 mouse, int delta)
    {
        ComputeRects(content, scale, out RectangleF leftPane, out _, out _, out _, out _, out _, out _, out _, out _, out _);
        if (!leftPane.Contains(mouse))
        {
            return false;
        }

        int count = this.CollectFiltered(social.Snapshot, state).Count;
        float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
        ComputeRects(content, scale, out _, out _, out _, out _, out RectangleF listRect, out _, out _, out _, out _, out _);
        int visible = Math.Max(1, (int)(listRect.Height / rowH));
        state.ScrollRows = MenuListScrollbar.StepWheel(state.ScrollRows, delta, count, visible);
        return true;
    }

    public void SubmitAddFriend(ISocialSession social, SocialModalState state)
    {
        string target = state.AddFriendInput.Text.Trim();
        if (target.Length == 0)
        {
            return;
        }

        if (social.TryFriend(FriendAction.Request, target))
        {
            state.AddFriendInput.Clear();
        }
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        ISocialSession social,
        SocialModalState state,
        in RectangleF content,
        float scale,
        Vector2? mouse)
    {
        ComputeRects(
            content,
            scale,
            out RectangleF leftPane,
            out RectangleF searchBox,
            out RectangleF filterAll,
            out RectangleF filterOnline,
            out RectangleF listRect,
            out _,
            out RectangleF addCard,
            out RectangleF addInput,
            out RectangleF addBtn,
            out RectangleF detailCard);

        skin.DrawCard(spriteBatch, leftPane, UiPalette.BorderSubtle, bodyAlpha: 235);
        skin.DrawCard(spriteBatch, addCard, UiPalette.BorderSubtle, bodyAlpha: 235);
        skin.DrawCard(spriteBatch, detailCard, UiPalette.BorderSubtle, bodyAlpha: 235);

        state.FriendSearchInput.DrawSkin(spriteBatch, skin, searchBox, mouse is { } m1 && searchBox.Contains(m1));
        state.AddFriendInput.DrawSkin(spriteBatch, skin, addInput, mouse is { } m2 && addInput.Contains(m2));

        SocialSkinPrimitives.DrawButton(spriteBatch, skin, filterAll, true, mouse is { } m3 && filterAll.Contains(m3), selected: !state.FriendsOnlineOnly);
        SocialSkinPrimitives.DrawButton(spriteBatch, skin, filterOnline, true, mouse is { } m4 && filterOnline.Contains(m4), selected: state.FriendsOnlineOnly);

        bool canAdd = state.AddFriendInput.Text.Trim().Length > 0;
        SocialSkinPrimitives.DrawButton(spriteBatch, skin, addBtn, canAdd, canAdd && mouse is { } m5 && addBtn.Contains(m5), selected: canAdd);

        IReadOnlyList<FriendEntry> items = this.CollectFiltered(social.Snapshot, state);
        float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
        int visible = Math.Max(1, (int)(listRect.Height / rowH));
        int maxOffset = Math.Max(0, items.Count - visible);
        int offset = Math.Clamp(state.ScrollRows, 0, maxOffset);
        state.ScrollRows = offset;

        bool hasScrollbar = items.Count > visible;
        float rowW = hasScrollbar ? listRect.Width - MathF.Round(10f * scale) : listRect.Width;

        for (int r = 0; r < visible && (offset + r) < items.Count; r++)
        {
            FriendEntry entry = items[offset + r];
            RectangleF rowRect = new(listRect.X, listRect.Y + (r * rowH), rowW, rowH - 2f);
            bool selected = string.Equals(entry.Name, state.SelectedFriendName, StringComparison.OrdinalIgnoreCase);
            bool hovered = mouse is { } mp && rowRect.Contains(mp);
            SocialSkinPrimitives.DrawRowSlot(spriteBatch, skin, rowRect, hovered, selected);
        }

        if (this.TryGetSelectedFriend(social.Snapshot, state, out FriendEntry sel))
        {
            bool canInvite = CanInviteToGuild(social, sel.Name);
            ComputeDetailActionButtons(detailCard, scale, canInvite, out RectangleF whisperRect, out RectangleF inviteRect, out RectangleF removeRect);
            SocialSkinPrimitives.DrawButton(spriteBatch, skin, whisperRect, sel.Online, sel.Online && mouse is { } mw && whisperRect.Contains(mw), selected: sel.Online);
            if (canInvite)
            {
                SocialSkinPrimitives.DrawButton(spriteBatch, skin, inviteRect, true, mouse is { } mi && inviteRect.Contains(mi));
            }

            SocialSkinPrimitives.DrawButton(spriteBatch, skin, removeRect, true, mouse is { } mr && removeRect.Contains(mr));
        }
    }

    public void DrawGeometry(
        GeometryBatch batch,
        ISocialSession social,
        SocialModalState state,
        GameFontSet fonts,
        in RectangleF content,
        float scale,
        Vector2? mouse)
    {
        ComputeRects(
            content,
            scale,
            out _,
            out RectangleF searchBox,
            out _,
            out _,
            out RectangleF listRect,
            out _,
            out _,
            out RectangleF addInput,
            out _,
            out RectangleF detailCard);

        state.FriendSearchInput.DrawCaret(batch, fonts.Ui, searchBox);
        state.AddFriendInput.DrawCaret(batch, fonts.Ui, addInput);

        IReadOnlyList<FriendEntry> items = this.CollectFiltered(social.Snapshot, state);
        float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
        int visible = Math.Max(1, (int)(listRect.Height / rowH));
        int offset = Math.Clamp(state.ScrollRows, 0, Math.Max(0, items.Count - visible));
        bool hasScrollbar = items.Count > visible;
        float rowW = hasScrollbar ? listRect.Width - MathF.Round(10f * scale) : listRect.Width;

        for (int r = 0; r < visible && (offset + r) < items.Count; r++)
        {
            FriendEntry entry = items[offset + r];
            RectangleF rowRect = new(listRect.X, listRect.Y + (r * rowH), rowW, rowH - 2f);
            bool isRowSelected = string.Equals(entry.Name, state.SelectedFriendName, StringComparison.OrdinalIgnoreCase);
            if (isRowSelected)
            {
                batch.FillRectangle(new RectangleF(rowRect.X + 1f, rowRect.Y + 4f, 3f, rowRect.Height - 8f), UiPalette.BorderActive);
            }

            Vector2 dot = new(MathF.Floor(rowRect.X + 14f), MathF.Floor(rowRect.Y + (rowRect.Height * 0.5f)));
            ColorRgba dotColor = entry.Online ? UiPalette.ConfirmBorder : UiPalette.TextMuted;
            if (entry.Online)
            {
                batch.FillCircle(dot, 6f, new ColorRgba(96, 168, 128, 56), 12);
            }

            batch.FillCircle(dot, 3.5f, dotColor, 12);
        }

        if (hasScrollbar)
        {
            RectangleF trackBounds = SocialModalLayout.ScrollbarTrackRect(listRect, scale);
            MenuListScrollbar.ComputeGeometry(trackBounds.X, trackBounds.Y, trackBounds.Height, items.Count, visible, offset, out RectangleF track, out RectangleF thumb);
            batch.FillRectangle(track, UiPalette.BarTrack);
            batch.FillRectangle(thumb, UiPalette.BorderOuter);
        }

        if (this.TryGetSelectedFriend(social.Snapshot, state, out FriendEntry selected))
        {
            ComputeDetailActionButtons(detailCard, scale, CanInviteToGuild(social, selected.Name), out _, out _, out RectangleF removeRect);
            batch.DrawRectangle(removeRect, mouse is { } mr && removeRect.Contains(mr) ? UiPalette.DangerBorder : new ColorRgba(160, 68, 74, 160), 1f);
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        ISocialSession social,
        SocialModalState state,
        in RectangleF content,
        float scale,
        DateTimeOffset nowUtc)
    {
        ComputeRects(
            content,
            scale,
            out RectangleF leftPane,
            out RectangleF searchBox,
            out RectangleF filterAll,
            out RectangleF filterOnline,
            out RectangleF listRect,
            out _,
            out RectangleF addCard,
            out RectangleF addInput,
            out RectangleF addBtn,
            out RectangleF detailCard);

        BitmapFont ui = fonts.Ui;
        BitmapFont cap = fonts.Caption;

        state.FriendSearchInput.DrawText(spriteBatch, ui, searchBox, GameText.Get("social.search_placeholder"));
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, cap, GameText.Get("social.filter.all"), in filterAll, !state.FriendsOnlineOnly ? UiPalette.TextWarm : UiPalette.TextMuted);
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, cap, GameText.Get("social.filter.online"), in filterOnline, state.FriendsOnlineOnly ? UiPalette.TextWarm : UiPalette.TextMuted);

        SocialSnapshot snapshot = social.Snapshot;
        int localeVer = GameText.Current.Version;
        string summary = _summaryText.Format(
            "social.friends.count_summary",
            new TextArg("online", snapshot.FriendsOnline),
            new TextArg("total", snapshot.Friends.Count),
            new TextArg("max", SocialLimits.MaxFriends));
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            cap,
            summary.AsSpan(),
            new Vector2(MathF.Floor(searchBox.X), MathF.Floor(searchBox.Bottom + 5f)),
            leftPane.Width - 20f,
            UiPalette.TextMuted,
            UiPalette.TextOutline,
            1f);

        IReadOnlyList<FriendEntry> items = this.CollectFiltered(snapshot, state);
        if (items.Count == 0)
        {
            string hint = snapshot.Friends.Count == 0 ? GameText.Get("social.empty.friends") : GameText.Get("social.empty.search");
            SocialSkinPrimitives.DrawCenteredText(spriteBatch, ui, hint, in listRect, UiPalette.TextMuted, UiMetrics.BodyScale);
        }
        else
        {
            float rowH = MathF.Round(SocialModalLayout.RowHeight * scale);
            int visible = Math.Max(1, (int)(listRect.Height / rowH));
            int offset = Math.Clamp(state.ScrollRows, 0, Math.Max(0, items.Count - visible));
            float rowW = items.Count > visible ? listRect.Width - MathF.Round(10f * scale) : listRect.Width;

            for (int r = 0; r < visible && (offset + r) < items.Count; r++)
            {
                FriendEntry entry = items[offset + r];
                RectangleF rowRect = new(listRect.X, listRect.Y + (r * rowH), rowW, rowH - 2f);
                string tag = social.GetGuildTag(entry.Name);
                string title = r < CachedRowCapacity
                    ? _rowTitles[r].Get((tag, entry.Name), static k => k.Tag.Length > 0 ? $"[{k.Tag}] {k.Name}" : k.Name)
                    : (tag.Length > 0 ? $"[{tag}] {entry.Name}" : entry.Name);
                string sub = r < CachedRowCapacity
                    ? _rowSubs[r].Get((entry.Level, entry.ClassId, localeVer), static k => SocialTimeFormatter.LevelAndClass(k.Level, k.ClassId))
                    : SocialTimeFormatter.LevelAndClass(entry.Level, entry.ClassId);
                string statusText = entry.Online
                    ? GameText.Get("social.online")
                    : (r < CachedRowCapacity
                        ? _rowSeen[r].Get((SocialTimeFormatter.LastOnlineBucket(entry.LastOnlineUnixSeconds, nowUtc), localeVer), _ => SocialTimeFormatter.FormatLastOnline(entry.LastOnlineUnixSeconds, nowUtc))
                        : SocialTimeFormatter.FormatLastOnline(entry.LastOnlineUnixSeconds, nowUtc));
                ColorRgba statusColor = entry.Online ? UiPalette.ConfirmBorder : UiPalette.TextMuted;

                float textLeft = MathF.Floor(rowRect.X + 26f);
                float statusRawW = cap.MeasureString(statusText.AsSpan(), default, 1f).Width;
                float statusW = statusRawW + 8f;
                float nameMaxW = MathF.Max(60f, rowRect.Width - 36f - statusW);

                NineSliceUiSkin.DrawTruncatedOutlinedString(
                    spriteBatch,
                    ui,
                    title.AsSpan(),
                    new Vector2(textLeft, MathF.Floor(rowRect.Y + 4f)),
                    nameMaxW,
                    entry.Online ? UiPalette.TextPrimary : UiPalette.TextMuted,
                    UiPalette.TextOutline,
                    UiMetrics.BodyScale);

                NineSliceUiSkin.DrawTruncatedOutlinedString(
                    spriteBatch,
                    cap,
                    sub.AsSpan(),
                    new Vector2(textLeft, MathF.Floor(rowRect.Y + 22f)),
                    nameMaxW,
                    UiPalette.TextMuted,
                    UiPalette.TextOutline,
                    1f);

                float rightX = MathF.Floor(rowRect.Right - 10f - statusRawW);
                spriteBatch.DrawOutlinedString(cap, statusText, new Vector2(rightX, MathF.Floor(rowRect.Y + 13f)), statusColor, UiPalette.TextOutline, 1, 1f);
            }
        }

        // Right top: Add Friend card
        float pad = MathF.Round(10f * scale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            ui,
            GameText.Get("social.friends.add_title").AsSpan(),
            new Vector2(MathF.Floor(addCard.X + pad), MathF.Floor(addCard.Y + 10f)),
            addCard.Width - (pad * 2f),
            UiPalette.TextWarm,
            UiPalette.TextOutline,
            UiMetrics.BodyScale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            cap,
            GameText.Get("social.friends.add_hint").AsSpan(),
            new Vector2(MathF.Floor(addCard.X + pad), MathF.Floor(addCard.Y + 32f)),
            addCard.Width - (pad * 2f),
            UiPalette.TextMuted,
            UiPalette.TextOutline,
            1f);
        state.AddFriendInput.DrawText(spriteBatch, ui, addInput, GameText.Get("social.friends.add_placeholder"));
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, ui, GameText.Get("social.friends.add_btn"), in addBtn, UiPalette.TextPrimary, UiMetrics.BodyScale);

        // Right bottom: Selected Friend details
        if (!this.TryGetSelectedFriend(snapshot, state, out FriendEntry selected))
        {
            SocialSkinPrimitives.DrawCenteredText(spriteBatch, ui, GameText.Get("social.friends.select_hint"), in detailCard, UiPalette.TextMuted, UiMetrics.BodyScale);
        }
        else
        {
            float dx = MathF.Floor(detailCard.X + 12f);
            float dw = detailCard.Width - 24f;
            string tag = social.GetGuildTag(selected.Name);
            string displayName = _selTitle.Get((tag, selected.Name), static k => k.Tag.Length > 0 ? $"[{k.Tag}] {k.Name}" : k.Name);
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, ui, displayName.AsSpan(), new Vector2(dx, MathF.Floor(detailCard.Y + 14f)), dw, UiPalette.TextWarm, UiPalette.TextOutline, 1f);

            string meta = _selMeta.Get((selected.Level, selected.ClassId, localeVer), static k => SocialTimeFormatter.LevelAndClass(k.Level, k.ClassId));
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, ui, meta.AsSpan(), new Vector2(dx, MathF.Floor(detailCard.Y + 40f)), dw, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);

            string activity = selected.Online
                ? GameText.Get("social.online")
                : _selSeen.Get((SocialTimeFormatter.LastOnlineBucket(selected.LastOnlineUnixSeconds, nowUtc), localeVer), _ => GameText.Format("social.last_seen_label", new TextArg("time", SocialTimeFormatter.FormatLastOnline(selected.LastOnlineUnixSeconds, nowUtc))));
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, cap, activity.AsSpan(), new Vector2(dx, MathF.Floor(detailCard.Y + 64f)), dw, selected.Online ? UiPalette.ConfirmBorder : UiPalette.TextMuted, UiPalette.TextOutline, 1f);

            bool canInvite = CanInviteToGuild(social, selected.Name);
            ComputeDetailActionButtons(detailCard, scale, canInvite, out RectangleF whisperRect, out RectangleF inviteRect, out RectangleF removeRect);
            SocialSkinPrimitives.DrawCenteredText(spriteBatch, ui, GameText.Get("social.action.whisper"), in whisperRect, selected.Online ? UiPalette.TextPrimary : UiPalette.TextMuted, UiMetrics.BodyScale);
            if (canInvite)
            {
                SocialSkinPrimitives.DrawCenteredText(spriteBatch, ui, GameText.Get("social.action.invite_guild"), in inviteRect, UiPalette.TextPrimary, UiMetrics.BodyScale);
            }

            SocialSkinPrimitives.DrawCenteredText(spriteBatch, ui, GameText.Get("social.action.remove_friend"), in removeRect, UiPalette.TextPrimary, UiMetrics.BodyScale);
        }
    }

    private bool TryGetSelectedFriend(SocialSnapshot snapshot, SocialModalState state, out FriendEntry friend)
    {
        if (state.SelectedFriendName.Length > 0)
        {
            for (int i = 0; i < snapshot.Friends.Count; i++)
            {
                if (string.Equals(snapshot.Friends[i].Name, state.SelectedFriendName, StringComparison.OrdinalIgnoreCase))
                {
                    friend = snapshot.Friends[i];
                    return true;
                }
            }
        }

        if (_filtered.Count > 0)
        {
            friend = _filtered[0];
            state.SelectedFriendName = friend.Name;
            return true;
        }

        friend = default;
        return false;
    }

    private static bool CanInviteToGuild(ISocialSession social, string playerName)
    {
        SocialSnapshot snapshot = social.Snapshot;
        if (!snapshot.InGuild || snapshot.MyRank < GuildRank.Officer)
        {
            return false;
        }

        if (social.GetGuildTag(playerName).Length > 0)
        {
            return false;
        }

        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            if (string.Equals(snapshot.Members[i].Name, playerName, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }
}
