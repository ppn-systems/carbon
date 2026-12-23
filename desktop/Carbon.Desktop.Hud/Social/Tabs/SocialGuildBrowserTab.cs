// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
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
/// Guild tab view when not yet in a guild (ADR-066): searchable Guild Directory &amp; BXH Leaderboard
/// with Apply / Cancel application workflow, plus an in-modal Create Guild form.
/// </summary>
internal sealed class SocialGuildBrowserTab
{
    private const int CachedRowCapacity = 24;

    private readonly CachedText _pageInfoText = new();
    private readonly CachedText _detailRankText = new();
    private readonly CachedText _detailRenownText = new();
    private readonly CachedLabel<(int Rank, int Version)>[] _rowRankLabels = CachedLabel<(int Rank, int Version)>.Rows(CachedRowCapacity);
    private readonly CachedLabel<(string Tag, string Name)>[] _rowTitles = CachedLabel<(string Tag, string Name)>.Rows(CachedRowCapacity);
    private readonly CachedLabel<(string Leader, ulong Power, byte Online, int Version)>[] _rowSubs = CachedLabel<(string Leader, ulong Power, byte Online, int Version)>.Rows(CachedRowCapacity);
    private readonly CachedLabel<(int Members, int Max)>[] _rowCounts = CachedLabel<(int Members, int Max)>.Rows(CachedRowCapacity);
    private readonly CachedLabel<(string Tag, string Name)> _detailTitle = new();
    private readonly CachedLabel<(byte Members, byte Max, byte Online, ulong Power, ulong Avg, long Created, int Version)> _detailStats = new();
    private readonly CachedLabel<(string Tag, string Name)> _previewTitle = new();
    private readonly CachedLabel<(uint Fee, long Balance, int Version)> _feeText = new();
    public static void ComputeSubTabRects(
        in RectangleF content,
        float scale,
        out RectangleF directoryTab,
        out RectangleF createTab,
        out RectangleF refreshBtn,
        out RectangleF bodyRect)
    {
        float tabH = MathF.Round(28f * scale);
        float gap = MathF.Round(6f * scale);
        float refreshW = MathF.Round(76f * scale);
        float tabW = MathF.Round(160f * scale);

        directoryTab = new RectangleF(content.X, content.Y, tabW, tabH);
        createTab = new RectangleF(directoryTab.Right + gap, content.Y, tabW, tabH);
        refreshBtn = new RectangleF(content.Right - refreshW, content.Y, refreshW, tabH);
        bodyRect = new RectangleF(content.X, directoryTab.Bottom + MathF.Round(8f * scale), content.Width, content.Bottom - (directoryTab.Bottom + MathF.Round(8f * scale)));
    }

    public static void ComputeDirectoryRects(
        in RectangleF body,
        float scale,
        out RectangleF leftPane,
        out RectangleF searchBox,
        out RectangleF sortRank,
        out RectangleF sortMembers,
        out RectangleF sortOnline,
        out RectangleF sortNewest,
        out RectangleF listRect,
        out RectangleF prevPageBtn,
        out RectangleF nextPageBtn,
        out RectangleF rightPane,
        out RectangleF applyBtn)
    {
        SocialModalLayout.SplitColumns(body, scale, out leftPane, out rightPane);
        float pad = MathF.Round(10f * scale);
        float gap = MathF.Round(6f * scale);
        float inputH = MathF.Round(28f * scale);

        searchBox = new RectangleF(leftPane.X + pad, leftPane.Y + pad, leftPane.Width - (pad * 2f), inputH);

        float chipW = MathF.Floor((searchBox.Width - (gap * 3f)) * 0.25f);
        float chipY = searchBox.Bottom + gap;
        float chipH = MathF.Round(22f * scale);
        sortRank = new RectangleF(searchBox.X, chipY, chipW, chipH);
        sortMembers = new RectangleF(sortRank.Right + gap, chipY, chipW, chipH);
        sortOnline = new RectangleF(sortMembers.Right + gap, chipY, chipW, chipH);
        sortNewest = new RectangleF(sortOnline.Right + gap, chipY, searchBox.Right - (sortOnline.Right + gap), chipH);

        float pagerH = MathF.Round(24f * scale);
        float listTop = chipY + chipH + gap;
        float listBottom = leftPane.Bottom - pad - pagerH - gap;
        listRect = new RectangleF(leftPane.X + pad, listTop, leftPane.Width - (pad * 2f), Math.Max(48f, listBottom - listTop));

        float pagerY = leftPane.Bottom - pad - pagerH;
        float pageBtnW = MathF.Round(56f * scale);
        prevPageBtn = new RectangleF(leftPane.X + pad, pagerY, pageBtnW, pagerH);
        nextPageBtn = new RectangleF(leftPane.Right - pad - pageBtnW, pagerY, pageBtnW, pagerH);

        float applyH = MathF.Round(34f * scale);
        applyBtn = new RectangleF(rightPane.X + pad, rightPane.Bottom - pad - applyH, rightPane.Width - (pad * 2f), applyH);
    }

    public static void ComputeCreateRects(
        in RectangleF body,
        float scale,
        out RectangleF leftPane,
        out RectangleF nameInputRect,
        out RectangleF tagInputRect,
        out RectangleF rightPane,
        out RectangleF createSubmitBtn)
    {
        SocialModalLayout.SplitColumns(body, scale, out leftPane, out rightPane);
        float pad = MathF.Round(14f * scale);
        float inputH = MathF.Round(30f * scale);
        nameInputRect = new RectangleF(leftPane.X + pad, leftPane.Y + MathF.Round(66f * scale), leftPane.Width - (pad * 2f), inputH);
        tagInputRect = new RectangleF(leftPane.X + pad, nameInputRect.Bottom + MathF.Round(52f * scale), leftPane.Width - (pad * 2f), inputH);

        float btnH = MathF.Round(34f * scale);
        createSubmitBtn = new RectangleF(rightPane.X + pad, rightPane.Bottom - pad - btnH, rightPane.Width - (pad * 2f), btnH);
    }

    public bool HandleClick(
        ISocialSession social,
        SocialModalState state,
        long localBalance,
        in RectangleF content,
        float scale,
        Vector2 mouse)
    {
        ComputeSubTabRects(content, scale, out RectangleF directoryTab, out RectangleF createTab, out RectangleF refreshBtn, out RectangleF body);

        if (directoryTab.Contains(mouse))
        {
            state.BlurAllInputs();
            state.GuildBrowserMode = SocialGuildBrowserMode.Directory;
            state.ScrollRows = 0;
            state.DirectoryRefreshPending = true;
            return true;
        }

        if (createTab.Contains(mouse))
        {
            state.BlurAllInputs();
            state.GuildBrowserMode = SocialGuildBrowserMode.Create;
            state.FocusInput(state.CreateNameInput);
            return true;
        }

        if (state.GuildBrowserMode == SocialGuildBrowserMode.Directory)
        {
            if (refreshBtn.Contains(mouse))
            {
                state.BlurAllInputs();
                state.DirectoryRefreshPending = true;
                return true;
            }

            return this.HandleDirectoryClick(social, state, body, scale, mouse);
        }

        return this.HandleCreateClick(social, state, localBalance, body, scale, mouse);
    }

    private bool HandleDirectoryClick(ISocialSession social, SocialModalState state, in RectangleF body, float scale, Vector2 mouse)
    {
        ComputeDirectoryRects(
            body,
            scale,
            out _,
            out RectangleF searchBox,
            out RectangleF sortRank,
            out RectangleF sortMembers,
            out RectangleF sortOnline,
            out RectangleF sortNewest,
            out RectangleF listRect,
            out RectangleF prevPageBtn,
            out RectangleF nextPageBtn,
            out _,
            out RectangleF applyBtn);

        if (searchBox.Contains(mouse))
        {
            state.FocusInput(state.DirectorySearchInput);
            return true;
        }

        if (sortRank.Contains(mouse))
        {
            this.ChangeSort(state, GuildDirectorySort.Rank);
            return true;
        }

        if (sortMembers.Contains(mouse))
        {
            this.ChangeSort(state, GuildDirectorySort.Members);
            return true;
        }

        if (sortOnline.Contains(mouse))
        {
            this.ChangeSort(state, GuildDirectorySort.Online);
            return true;
        }

        if (sortNewest.Contains(mouse))
        {
            this.ChangeSort(state, GuildDirectorySort.Newest);
            return true;
        }

        GuildDirectorySnapshot dir = social.Snapshot.DirectoryOrEmpty;
        int totalPages = Math.Max(1, (dir.TotalGuilds + SocialLimits.GuildDirectoryPageSize - 1) / SocialLimits.GuildDirectoryPageSize);
        if (prevPageBtn.Contains(mouse) && dir.Page > 0)
        {
            state.BlurAllInputs();
            state.DirectoryPage = (ushort)(dir.Page - 1);
            state.ScrollRows = 0;
            state.DirectoryRefreshPending = true;
            return true;
        }

        if (nextPageBtn.Contains(mouse) && dir.Page + 1 < totalPages)
        {
            state.BlurAllInputs();
            state.DirectoryPage = (ushort)(dir.Page + 1);
            state.ScrollRows = 0;
            state.DirectoryRefreshPending = true;
            return true;
        }

        if (listRect.Contains(mouse))
        {
            state.BlurAllInputs();
            float rowH = MathF.Round(SocialModalLayout.DirectoryRowHeight * scale);
            int visible = Math.Max(1, (int)(listRect.Height / rowH));
            state.ScrollRows = Math.Clamp(state.ScrollRows, 0, Math.Max(0, dir.Entries.Count - visible));
            int rowIdx = state.ScrollRows + (int)((mouse.Y - listRect.Y) / rowH);
            if ((uint)rowIdx < (uint)dir.Entries.Count)
            {
                state.SelectedDirectoryTag = dir.Entries[rowIdx].Tag;
            }

            return true;
        }

        if (applyBtn.Contains(mouse) && this.TryGetSelectedEntry(social.Snapshot, state, out GuildDirectoryEntry selected))
        {
            state.BlurAllInputs();
            bool applied = social.Snapshot.HasAppliedTo(selected.Tag);
            if (applied)
            {
                _ = social.TryGuild(GuildAction.CancelApplication, string.Empty, guildTag: selected.Tag);
            }
            else if (selected.MemberCount < selected.MaxMembers)
            {
                _ = social.TryGuild(GuildAction.Apply, string.Empty, guildTag: selected.Tag);
            }

            return true;
        }

        state.BlurAllInputs();
        return false;
    }

    private bool HandleCreateClick(ISocialSession social, SocialModalState state, long localBalance, in RectangleF body, float scale, Vector2 mouse)
    {
        ComputeCreateRects(body, scale, out _, out RectangleF nameRect, out RectangleF tagRect, out _, out RectangleF submitBtn);

        if (nameRect.Contains(mouse))
        {
            state.FocusInput(state.CreateNameInput);
            return true;
        }

        if (tagRect.Contains(mouse))
        {
            state.FocusInput(state.CreateTagInput);
            return true;
        }

        if (submitBtn.Contains(mouse))
        {
            state.BlurAllInputs();
            this.SubmitCreateGuild(social, state, localBalance);
            return true;
        }

        state.BlurAllInputs();
        return false;
    }

    public bool HandleScroll(ISocialSession social, SocialModalState state, in RectangleF content, float scale, Vector2 mouse, int delta)
    {
        if (state.GuildBrowserMode != SocialGuildBrowserMode.Directory)
        {
            return false;
        }

        ComputeSubTabRects(content, scale, out _, out _, out _, out RectangleF body);
        ComputeDirectoryRects(body, scale, out RectangleF leftPane, out _, out _, out _, out _, out _, out RectangleF listRect, out _, out _, out _, out _);
        if (!leftPane.Contains(mouse))
        {
            return false;
        }

        int count = social.Snapshot.DirectoryOrEmpty.Entries.Count;
        float rowH = MathF.Round(SocialModalLayout.DirectoryRowHeight * scale);
        int visible = Math.Max(1, (int)(listRect.Height / rowH));
        state.ScrollRows = MenuListScrollbar.StepWheel(state.ScrollRows, delta, count, visible);
        return true;
    }

    public void SubmitCreateGuild(ISocialSession social, SocialModalState state, long localBalance)
    {
        if (!ValidateCreateForm(state.CreateNameInput.Text, state.CreateTagInput.Text, localBalance, social.Snapshot.CreateCostGold, out string cleanName, out string cleanTag, out _))
        {
            return;
        }

        _ = social.TryGuild(GuildAction.Create, string.Empty, cleanName, cleanTag);
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        ISocialSession social,
        SocialModalState state,
        long localBalance,
        in RectangleF content,
        float scale,
        Vector2? mouse)
    {
        ComputeSubTabRects(content, scale, out RectangleF directoryTab, out RectangleF createTab, out RectangleF refreshBtn, out RectangleF body);
        bool isDir = state.GuildBrowserMode == SocialGuildBrowserMode.Directory;
        SocialSkinPrimitives.DrawButton(spriteBatch, skin, directoryTab, true, mouse is { } m1 && directoryTab.Contains(m1), selected: isDir);
        SocialSkinPrimitives.DrawButton(spriteBatch, skin, createTab, true, mouse is { } m2 && createTab.Contains(m2), selected: !isDir);
        if (isDir)
        {
            SocialSkinPrimitives.DrawButton(spriteBatch, skin, refreshBtn, true, mouse is { } m3 && refreshBtn.Contains(m3));
            this.DrawDirectorySkin(spriteBatch, skin, social, state, body, scale, mouse);
        }
        else
        {
            this.DrawCreateSkin(spriteBatch, skin, social, state, localBalance, body, scale, mouse);
        }
    }

    private void DrawDirectorySkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        ISocialSession social,
        SocialModalState state,
        in RectangleF body,
        float scale,
        Vector2? mouse)
    {
        ComputeDirectoryRects(
            body,
            scale,
            out RectangleF leftPane,
            out RectangleF searchBox,
            out RectangleF sortRank,
            out RectangleF sortMembers,
            out RectangleF sortOnline,
            out RectangleF sortNewest,
            out RectangleF listRect,
            out RectangleF prevPageBtn,
            out RectangleF nextPageBtn,
            out RectangleF rightPane,
            out RectangleF applyBtn);

        skin.DrawCard(spriteBatch, leftPane, UiPalette.BorderSubtle, bodyAlpha: 235);
        skin.DrawCard(spriteBatch, rightPane, UiPalette.BorderSubtle, bodyAlpha: 235);
        state.DirectorySearchInput.DrawSkin(spriteBatch, skin, searchBox, mouse is { } ms && searchBox.Contains(ms));

        SocialSkinPrimitives.DrawButton(spriteBatch, skin, sortRank, true, mouse is { } sr && sortRank.Contains(sr), selected: state.DirectorySort == GuildDirectorySort.Rank);
        SocialSkinPrimitives.DrawButton(spriteBatch, skin, sortMembers, true, mouse is { } sm && sortMembers.Contains(sm), selected: state.DirectorySort == GuildDirectorySort.Members);
        SocialSkinPrimitives.DrawButton(spriteBatch, skin, sortOnline, true, mouse is { } so && sortOnline.Contains(so), selected: state.DirectorySort == GuildDirectorySort.Online);
        SocialSkinPrimitives.DrawButton(spriteBatch, skin, sortNewest, true, mouse is { } sn && sortNewest.Contains(sn), selected: state.DirectorySort == GuildDirectorySort.Newest);

        GuildDirectorySnapshot dir = social.Snapshot.DirectoryOrEmpty;
        float rowH = MathF.Round(SocialModalLayout.DirectoryRowHeight * scale);
        int visible = Math.Max(1, (int)(listRect.Height / rowH));
        int offset = Math.Clamp(state.ScrollRows, 0, Math.Max(0, dir.Entries.Count - visible));
        state.ScrollRows = offset;
        float rowW = dir.Entries.Count > visible ? listRect.Width - MathF.Round(10f * scale) : listRect.Width;

        for (int r = 0; r < visible && (offset + r) < dir.Entries.Count; r++)
        {
            GuildDirectoryEntry entry = dir.Entries[offset + r];
            RectangleF rowRect = new(listRect.X, listRect.Y + (r * rowH), rowW, rowH - 2f);
            bool isRowSelected = string.Equals(entry.Tag, state.SelectedDirectoryTag, StringComparison.OrdinalIgnoreCase);
            SocialSkinPrimitives.DrawRowSlot(spriteBatch, skin, rowRect, mouse is { } mp && rowRect.Contains(mp), isRowSelected);
        }

        int totalPages = Math.Max(1, (dir.TotalGuilds + SocialLimits.GuildDirectoryPageSize - 1) / SocialLimits.GuildDirectoryPageSize);
        SocialSkinPrimitives.DrawButton(spriteBatch, skin, prevPageBtn, dir.Page > 0, dir.Page > 0 && mouse is { } mp1 && prevPageBtn.Contains(mp1));
        SocialSkinPrimitives.DrawButton(spriteBatch, skin, nextPageBtn, dir.Page + 1 < totalPages, dir.Page + 1 < totalPages && mouse is { } mn1 && nextPageBtn.Contains(mn1));

        if (this.TryGetSelectedEntry(social.Snapshot, state, out GuildDirectoryEntry sel))
        {
            bool applied = social.Snapshot.HasAppliedTo(sel.Tag);
            bool full = sel.MemberCount >= sel.MaxMembers;
            bool enabled = applied || !full;
            SocialSkinPrimitives.DrawButton(spriteBatch, skin, applyBtn, enabled, enabled && mouse is { } ma && applyBtn.Contains(ma), selected: !applied && enabled);
        }
    }

    private void DrawCreateSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        ISocialSession social,
        SocialModalState state,
        long localBalance,
        in RectangleF body,
        float scale,
        Vector2? mouse)
    {
        ComputeCreateRects(body, scale, out RectangleF leftPane, out RectangleF nameRect, out RectangleF tagRect, out RectangleF rightPane, out RectangleF submitBtn);
        skin.DrawCard(spriteBatch, leftPane, UiPalette.BorderSubtle, bodyAlpha: 235);
        skin.DrawCard(spriteBatch, rightPane, UiPalette.BorderSubtle, bodyAlpha: 235);
        state.CreateNameInput.DrawSkin(spriteBatch, skin, nameRect, mouse is { } mn && nameRect.Contains(mn));
        state.CreateTagInput.DrawSkin(spriteBatch, skin, tagRect, mouse is { } mt && tagRect.Contains(mt));

        bool valid = ValidateCreateForm(state.CreateNameInput.Text, state.CreateTagInput.Text, localBalance, social.Snapshot.CreateCostGold, out _, out _, out _);
        SocialSkinPrimitives.DrawButton(spriteBatch, skin, submitBtn, valid, valid && mouse is { } ms && submitBtn.Contains(ms), selected: valid);
    }

    public void DrawGeometry(
        GeometryBatch batch,
        ISocialSession social,
        SocialModalState state,
        GameFontSet fonts,
        in RectangleF content,
        float scale)
    {
        ComputeSubTabRects(content, scale, out _, out _, out _, out RectangleF body);
        if (state.GuildBrowserMode == SocialGuildBrowserMode.Directory)
        {
            ComputeDirectoryRects(body, scale, out _, out RectangleF searchBox, out _, out _, out _, out _, out RectangleF listRect, out _, out _, out RectangleF rightPane, out _);
            state.DirectorySearchInput.DrawCaret(batch, fonts.Ui, searchBox);

            GuildDirectorySnapshot dir = social.Snapshot.DirectoryOrEmpty;
            float rowH = MathF.Round(SocialModalLayout.DirectoryRowHeight * scale);
            int visible = Math.Max(1, (int)(listRect.Height / rowH));
            int offset = Math.Clamp(state.ScrollRows, 0, Math.Max(0, dir.Entries.Count - visible));
            bool hasScrollbar = dir.Entries.Count > visible;
            float rowW = hasScrollbar ? listRect.Width - MathF.Round(10f * scale) : listRect.Width;

            for (int r = 0; r < visible && (offset + r) < dir.Entries.Count; r++)
            {
                GuildDirectoryEntry entry = dir.Entries[offset + r];
                RectangleF rowRect = new(listRect.X, listRect.Y + (r * rowH), rowW, rowH - 2f);
                if (string.Equals(entry.Tag, state.SelectedDirectoryTag, StringComparison.OrdinalIgnoreCase))
                {
                    batch.FillRectangle(new RectangleF(rowRect.X + 1f, rowRect.Y + 4f, 3f, rowRect.Height - 8f), UiPalette.BorderActive);
                }

                RectangleF badge = new(rowRect.X + 8f, rowRect.Y + 10f, 30f, 26f);
                batch.FillRectangle(badge, RankBadgeFill(entry.Rank));
                batch.DrawRectangle(badge, RankBadgeBorder(entry.Rank), 1f);
            }

            if (hasScrollbar)
            {
                RectangleF trackBounds = SocialModalLayout.ScrollbarTrackRect(listRect, scale);
                MenuListScrollbar.ComputeGeometry(trackBounds.X, trackBounds.Y, trackBounds.Height, dir.Entries.Count, visible, offset, out RectangleF track, out RectangleF thumb);
                batch.FillRectangle(track, UiPalette.BarTrack);
                batch.FillRectangle(thumb, UiPalette.BorderOuter);
            }

            if (this.TryGetSelectedEntry(social.Snapshot, state, out _))
            {
                SocialGlyphs.DrawGuildCrest(batch, new Vector2(MathF.Floor(rightPane.X + 28f), MathF.Floor(rightPane.Y + 32f)));
            }
        }
        else
        {
            ComputeCreateRects(body, scale, out _, out RectangleF nameRect, out RectangleF tagRect, out RectangleF rightPane, out _);
            state.CreateNameInput.DrawCaret(batch, fonts.Ui, nameRect);
            state.CreateTagInput.DrawCaret(batch, fonts.Ui, tagRect);
            SocialGlyphs.DrawGuildCrest(batch, new Vector2(MathF.Floor(rightPane.X + (rightPane.Width * 0.5f)), MathF.Floor(rightPane.Y + 54f)));
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        ISocialSession social,
        SocialModalState state,
        long localBalance,
        in RectangleF content,
        float scale)
    {
        ComputeSubTabRects(content, scale, out RectangleF directoryTab, out RectangleF createTab, out RectangleF refreshBtn, out RectangleF body);
        bool isDir = state.GuildBrowserMode == SocialGuildBrowserMode.Directory;
        BitmapFont ui = fonts.Ui;
        BitmapFont cap = fonts.Caption;
        BitmapFont numCap = fonts.NumericCaption;

        SocialSkinPrimitives.DrawCenteredText(spriteBatch, ui, GameText.Get("social.directory.subtab"), in directoryTab, isDir ? UiPalette.TextWarm : UiPalette.TextMuted, UiMetrics.BodyScale);
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, ui, GameText.Get("social.create.subtab"), in createTab, !isDir ? UiPalette.TextWarm : UiPalette.TextMuted, UiMetrics.BodyScale);

        if (isDir)
        {
            SocialSkinPrimitives.DrawCenteredText(spriteBatch, cap, GameText.Get("social.directory.refresh"), in refreshBtn, UiPalette.TextPrimary);
            this.DrawDirectoryText(spriteBatch, ui, cap, numCap, social, state, body, scale);
        }
        else
        {
            this.DrawCreateText(spriteBatch, ui, cap, social, state, localBalance, body, scale);
        }
    }

    private void DrawDirectoryText(
        SpriteBatch spriteBatch,
        BitmapFont ui,
        BitmapFont cap,
        BitmapFont numCap,
        ISocialSession social,
        SocialModalState state,
        in RectangleF body,
        float scale)
    {
        ComputeDirectoryRects(
            body,
            scale,
            out _,
            out RectangleF searchBox,
            out RectangleF sortRank,
            out RectangleF sortMembers,
            out RectangleF sortOnline,
            out RectangleF sortNewest,
            out RectangleF listRect,
            out RectangleF prevPageBtn,
            out RectangleF nextPageBtn,
            out RectangleF rightPane,
            out RectangleF applyBtn);

        state.DirectorySearchInput.DrawText(spriteBatch, ui, searchBox, GameText.Get("social.directory.search_placeholder"));
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, cap, GameText.Get("social.directory.sort.rank"), in sortRank, state.DirectorySort == GuildDirectorySort.Rank ? UiPalette.TextWarm : UiPalette.TextMuted);
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, cap, GameText.Get("social.directory.sort.members"), in sortMembers, state.DirectorySort == GuildDirectorySort.Members ? UiPalette.TextWarm : UiPalette.TextMuted);
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, cap, GameText.Get("social.directory.sort.online"), in sortOnline, state.DirectorySort == GuildDirectorySort.Online ? UiPalette.TextWarm : UiPalette.TextMuted);
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, cap, GameText.Get("social.directory.sort.newest"), in sortNewest, state.DirectorySort == GuildDirectorySort.Newest ? UiPalette.TextWarm : UiPalette.TextMuted);

        GuildDirectorySnapshot dir = social.Snapshot.DirectoryOrEmpty;
        if (dir.Entries.Count == 0)
        {
            string emptyMsg = dir.TotalAllGuilds == 0 ? GameText.Get("social.directory.empty") : GameText.Get("social.empty.search");
            SocialSkinPrimitives.DrawCenteredText(spriteBatch, ui, emptyMsg, in listRect, UiPalette.TextMuted, UiMetrics.BodyScale);
        }
        else
        {
            float rowH = MathF.Round(SocialModalLayout.DirectoryRowHeight * scale);
            int visible = Math.Max(1, (int)(listRect.Height / rowH));
            int offset = Math.Clamp(state.ScrollRows, 0, Math.Max(0, dir.Entries.Count - visible));
            float rowW = dir.Entries.Count > visible ? listRect.Width - MathF.Round(10f * scale) : listRect.Width;

            int localeVer = GameText.Current.Version;
            for (int r = 0; r < visible && (offset + r) < dir.Entries.Count; r++)
            {
                GuildDirectoryEntry entry = dir.Entries[offset + r];
                RectangleF rowRect = new(listRect.X, listRect.Y + (r * rowH), rowW, rowH - 2f);
                RectangleF badge = new(rowRect.X + 8f, rowRect.Y + 10f, 30f, 26f);
                string rankNum = r < CachedRowCapacity
                    ? _rowRankLabels[r].Get((entry.Rank, localeVer), static k => GameText.Format("social.guild.bxh_rank", new TextArg("rank", k.Rank)))
                    : GameText.Format("social.guild.bxh_rank", new TextArg("rank", entry.Rank));
                SocialSkinPrimitives.DrawCenteredText(spriteBatch, numCap, rankNum, in badge, RankTextColor(entry.Rank));

                bool isApplied = social.Snapshot.HasAppliedTo(entry.Tag);
                string appliedText = isApplied ? GameText.Get("social.directory.applied_badge") : string.Empty;
                string countText = r < CachedRowCapacity
                    ? _rowCounts[r].Get((entry.MemberCount, entry.MaxMembers), static k => $"{k.Members}/{k.Max}")
                    : $"{entry.MemberCount}/{entry.MaxMembers}";
                float countW = numCap.MeasureString(countText.AsSpan(), default, 1f).Width;
                float appliedW = appliedText.Length > 0 ? cap.MeasureString(appliedText.AsSpan(), default, 1f).Width : 0f;
                float rightW = MathF.Max(countW, appliedW) + 12f;
                float textX = MathF.Floor(badge.Right + 8f);
                float nameMaxW = MathF.Max(60f, rowRect.Right - textX - rightW);

                string entryTitle = r < CachedRowCapacity
                    ? _rowTitles[r].Get((entry.Tag, entry.Name), static k => $"[{k.Tag}] {k.Name}")
                    : $"[{entry.Tag}] {entry.Name}";
                NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, ui, entryTitle.AsSpan(), new Vector2(textX, MathF.Floor(rowRect.Y + 5f)), nameMaxW, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
                string sub = r < CachedRowCapacity
                    ? _rowSubs[r].Get((entry.LeaderName, entry.TotalPowers, entry.OnlineCount, localeVer), static k => GameText.Format("social.directory.row_sub", new TextArg("leader", k.Leader), new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(k.Power)), new TextArg("online", k.Online)))
                    : GameText.Format("social.directory.row_sub", new TextArg("leader", entry.LeaderName), new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(entry.TotalPowers)), new TextArg("online", entry.OnlineCount));
                NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, cap, sub.AsSpan(), new Vector2(textX, MathF.Floor(rowRect.Y + 25f)), nameMaxW, UiPalette.TextMuted, UiPalette.TextOutline, 1f);

                float countX = MathF.Floor(rowRect.Right - 8f - countW);
                spriteBatch.DrawOutlinedString(numCap, countText, new Vector2(countX, MathF.Floor(rowRect.Y + 7f)), UiPalette.TextWarm, UiPalette.TextOutline, 1, 1f);
                if (appliedText.Length > 0)
                {
                    float appX = MathF.Floor(rowRect.Right - 8f - appliedW);
                    spriteBatch.DrawOutlinedString(cap, appliedText, new Vector2(appX, MathF.Floor(rowRect.Y + 25f)), UiPalette.ConfirmBorder, UiPalette.TextOutline, 1, 1f);
                }
            }
        }

        int totalPages = Math.Max(1, (dir.TotalGuilds + SocialLimits.GuildDirectoryPageSize - 1) / SocialLimits.GuildDirectoryPageSize);
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, cap, "<", in prevPageBtn, dir.Page > 0 ? UiPalette.TextPrimary : UiPalette.TextMuted);
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, cap, ">", in nextPageBtn, dir.Page + 1 < totalPages ? UiPalette.TextPrimary : UiPalette.TextMuted);
        RectangleF pagerCenter = new(prevPageBtn.Right + 4f, prevPageBtn.Y, nextPageBtn.X - prevPageBtn.Right - 8f, prevPageBtn.Height);
        string pageInfo = _pageInfoText.Format("social.directory.page_info", new TextArg("page", dir.Page + 1), new TextArg("pages", totalPages), new TextArg("total", dir.TotalGuilds));
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, cap, pageInfo, in pagerCenter, UiPalette.TextMuted);

        // Right detail pane
        if (!this.TryGetSelectedEntry(social.Snapshot, state, out GuildDirectoryEntry selected))
        {
            SocialSkinPrimitives.DrawCenteredText(spriteBatch, ui, GameText.Get("social.directory.select_hint"), in rightPane, UiPalette.TextMuted, UiMetrics.BodyScale);
            return;
        }

        float pad = MathF.Round(12f * scale);
        float headerX = MathF.Floor(rightPane.X + 48f);
        float headerW = MathF.Max(80f, rightPane.Right - headerX - pad);
        string selTitle = _detailTitle.Get((selected.Tag, selected.Name), static k => $"[{k.Tag}] {k.Name}");
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, ui, selTitle.AsSpan(), new Vector2(headerX, MathF.Floor(rightPane.Y + 12f)), headerW, UiPalette.TextWarm, UiPalette.TextOutline, 1f);
        string rankSub = _detailRankText.Format("social.directory.detail_rank", new TextArg("rank", selected.Rank), new TextArg("leader", selected.LeaderName));
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, cap, rankSub.AsSpan(), new Vector2(headerX, MathF.Floor(rightPane.Y + 34f)), headerW, UiPalette.TextMuted, UiPalette.TextOutline, 1f);

        float dx = MathF.Floor(rightPane.X + pad);
        float dw = rightPane.Width - (pad * 2f);
        string statsText = _detailStats.Get(
            (selected.MemberCount, selected.MaxMembers, selected.OnlineCount, selected.TotalPowers, selected.AveragePower, selected.CreatedUnixSeconds, GameText.Current.Version),
            static k => GameText.Format(
                "social.directory.detail_stats",
                new TextArg("members", k.Members),
                new TextArg("max", k.Max),
                new TextArg("online", k.Online),
                new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(k.Power)),
                new TextArg("avg", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(k.Avg)),
                new TextArg("founded", SocialTimeFormatter.FormatFoundedDate(k.Created))));
        TextLayoutOptions statsWrap = new(dw, wordWrap: true);
        spriteBatch.DrawOutlinedString(cap, statsText.AsSpan(), new Vector2(dx, MathF.Floor(rightPane.Y + 62f)), in statsWrap, UiPalette.TextPrimary, UiPalette.TextOutline, 1, 1f);

        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, cap, GameText.Get("social.guild.notice_title").AsSpan(), new Vector2(dx, MathF.Floor(rightPane.Y + 132f)), dw, UiPalette.TextWarm, UiPalette.TextOutline, 1f);
        string renownText = _detailRenownText.Format("social.directory.renown", new TextArg("renown", selected.Renown));
        float renownW = cap.MeasureString(renownText.AsSpan(), default, 1f).Width;
        spriteBatch.DrawOutlinedString(cap, renownText, new Vector2(MathF.Floor(dx + dw - renownW), MathF.Floor(rightPane.Y + 132f)), UiPalette.TextWarm, UiPalette.TextOutline, 1, 1f);
        string noticeText = selected.Notice.Length > 0 ? selected.Notice : GameText.Get("social.guild.notice_empty");
        TextLayoutOptions noticeWrap = new(dw, wordWrap: true);
        spriteBatch.DrawOutlinedString(cap, noticeText.AsSpan(), new Vector2(dx, MathF.Floor(rightPane.Y + 152f)), in noticeWrap, selected.Notice.Length > 0 ? UiPalette.TextPrimary : UiPalette.TextMuted, UiPalette.TextOutline, 1, 1f);

        bool applied = social.Snapshot.HasAppliedTo(selected.Tag);
        bool full = selected.MemberCount >= selected.MaxMembers;
        string applyLabel = applied
            ? GameText.Get("social.directory.cancel_apply")
            : full ? GameText.Get("social.directory.guild_full") : GameText.Get("social.directory.apply");
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, ui, applyLabel, in applyBtn, (applied || !full) ? UiPalette.TextPrimary : UiPalette.TextMuted, UiMetrics.BodyScale);
    }

    private void DrawCreateText(
        SpriteBatch spriteBatch,
        BitmapFont ui,
        BitmapFont cap,
        ISocialSession social,
        SocialModalState state,
        long localBalance,
        in RectangleF body,
        float scale)
    {
        ComputeCreateRects(body, scale, out RectangleF leftPane, out RectangleF nameRect, out RectangleF tagRect, out RectangleF rightPane, out RectangleF submitBtn);
        float pad = MathF.Round(14f * scale);
        float lx = MathF.Floor(leftPane.X + pad);
        float lw = leftPane.Width - (pad * 2f);

        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, ui, GameText.Get("social.create.title").AsSpan(), new Vector2(lx, MathF.Floor(leftPane.Y + 14f)), lw, UiPalette.TextWarm, UiPalette.TextOutline, 1f);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, cap, GameText.Get("social.create.name_label").AsSpan(), new Vector2(lx, MathF.Floor(nameRect.Y - 22f)), lw, UiPalette.TextPrimary, UiPalette.TextOutline, 1f);
        state.CreateNameInput.DrawText(spriteBatch, ui, nameRect, GameText.Get("social.create.name_placeholder"));

        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, cap, GameText.Get("social.create.tag_label").AsSpan(), new Vector2(lx, MathF.Floor(tagRect.Y - 22f)), lw, UiPalette.TextPrimary, UiPalette.TextOutline, 1f);
        state.CreateTagInput.DrawText(spriteBatch, ui, tagRect, GameText.Get("social.create.tag_placeholder"));

        bool valid = ValidateCreateForm(state.CreateNameInput.Text, state.CreateTagInput.Text, localBalance, social.Snapshot.CreateCostGold, out string cleanName, out string cleanTag, out string validationKey);
        string hintText = GameText.Get(validationKey.Length > 0 ? validationKey : "social.create.ready_hint");
        TextLayoutOptions hintWrap = new(lw, wordWrap: true);
        spriteBatch.DrawOutlinedString(cap, hintText.AsSpan(), new Vector2(lx, MathF.Floor(tagRect.Bottom + 16f)), in hintWrap, validationKey.Length > 0 ? UiPalette.TextMuted : UiPalette.ConfirmBorder, UiPalette.TextOutline, 1, 1f);

        // Right preview card
        float rx = MathF.Floor(rightPane.X + pad);
        float rw = rightPane.Width - (pad * 2f);
        string previewTag = cleanTag.Length > 0 ? cleanTag : GameText.Get("social.create.tag_preview");
        string previewName = cleanName.Length > 0 ? cleanName : GameText.Get("social.create.preview_placeholder");
        string previewHeader = _previewTitle.Get((previewTag, previewName), static k => $"[{k.Tag}] {k.Name}");
        SocialSkinPrimitives.DrawCenteredText(spriteBatch, ui, previewHeader, new RectangleF(rx, rightPane.Y + 86f, rw, 28f), UiPalette.TextWarm);

        uint fee = social.Snapshot.CreateCostGold;
        string feeLine = fee > 0U
            ? _feeText.Get((fee, Math.Max(0L, localBalance), GameText.Current.Version), static k => GameText.Format("social.create.fee", new TextArg("gold", k.Fee.ToString("N0", CultureInfo.InvariantCulture)), new TextArg("balance", k.Balance.ToString("N0", CultureInfo.InvariantCulture))))
            : GameText.Get("social.create.free");
        bool canAfford = fee == 0U || localBalance >= fee;
        TextLayoutOptions feeWrap = new(rw, wordWrap: true);
        spriteBatch.DrawOutlinedString(cap, feeLine.AsSpan(), new Vector2(rx, MathF.Floor(rightPane.Y + 132f)), in feeWrap, canAfford ? UiPalette.ConfirmBorder : UiPalette.DangerBorder, UiPalette.TextOutline, 1, 1f);

        SocialSkinPrimitives.DrawCenteredText(spriteBatch, ui, SocialModalWidget.CreateLabel(fee), in submitBtn, valid ? UiPalette.TextPrimary : UiPalette.TextMuted, UiMetrics.BodyScale);
    }

    internal static bool ValidateCreateForm(
        string rawName,
        string rawTag,
        long localBalance,
        uint fee,
        out string cleanName,
        out string cleanTag,
        out string errorKey)
    {
        cleanName = (rawName ?? string.Empty).Trim();
        cleanTag = (rawTag ?? string.Empty).Trim().ToUpperInvariant();
        if (cleanName.Length < SocialLimits.MinGuildNameLength || cleanName.Length > SocialLimits.MaxGuildNameLength)
        {
            errorKey = "social.create.name_hint";
            return false;
        }

        if (cleanTag.Length < SocialLimits.MinGuildTagLength || cleanTag.Length > SocialLimits.MaxGuildTagLength)
        {
            errorKey = "social.create.tag_hint";
            return false;
        }

        if (fee > 0U && localBalance < fee)
        {
            errorKey = "social.create.not_enough_gold";
            return false;
        }

        errorKey = string.Empty;
        return true;
    }

    private void ChangeSort(SocialModalState state, GuildDirectorySort sort)
    {
        state.BlurAllInputs();
        state.DirectorySort = sort;
        state.DirectoryPage = 0;
        state.ScrollRows = 0;
        state.DirectoryRefreshPending = true;
    }

    private bool TryGetSelectedEntry(SocialSnapshot snapshot, SocialModalState state, out GuildDirectoryEntry entry)
    {
        IReadOnlyList<GuildDirectoryEntry> entries = snapshot.DirectoryOrEmpty.Entries;
        if (state.SelectedDirectoryTag.Length > 0)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (string.Equals(entries[i].Tag, state.SelectedDirectoryTag, StringComparison.OrdinalIgnoreCase))
                {
                    entry = entries[i];
                    return true;
                }
            }
        }

        if (entries.Count > 0)
        {
            entry = entries[0];
            state.SelectedDirectoryTag = entry.Tag;
            return true;
        }

        entry = default;
        return false;
    }

    private static ColorRgba RankBadgeFill(ushort rank) => rank switch
    {
        1 => new ColorRgba(74, 58, 22, 235),
        2 => new ColorRgba(48, 56, 68, 235),
        3 => new ColorRgba(64, 42, 28, 235),
        _ => UiPalette.SlotFill,
    };

    private static ColorRgba RankBadgeBorder(ushort rank) => rank switch
    {
        1 => new ColorRgba(242, 198, 72, 255),
        2 => new ColorRgba(188, 206, 228, 255),
        3 => new ColorRgba(205, 138, 86, 255),
        _ => UiPalette.BorderSubtle,
    };

    private static ColorRgba RankTextColor(ushort rank) => rank switch
    {
        1 => new ColorRgba(252, 214, 92, 255),
        2 => new ColorRgba(214, 228, 244, 255),
        3 => new ColorRgba(230, 166, 114, 255),
        _ => UiPalette.TextMuted,
    };
}
