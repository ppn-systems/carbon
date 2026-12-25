// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Formatting;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>The directory of guilds: search, sorting, pages, and applying to the chosen one.</summary>
internal sealed class SocialGuildDirectoryPage : ISocialPage
{
    // More rows than the list can show.
    private const int CachedRows = 12;

    private static readonly GuildDirectorySort[] s_sorts = [GuildDirectorySort.Rank, GuildDirectorySort.Members, GuildDirectorySort.Online, GuildDirectorySort.Newest];
    private static readonly string[] s_sortKeys =
        ["social.directory.sort.rank", "social.directory.sort.members", "social.directory.sort.online", "social.directory.sort.newest"];

    private readonly CachedText _totalText = new();
    private readonly CachedText _detailRankText = new();
    private readonly CachedText _renownText = new();
    private readonly CachedLabel<int>[] _ranks = CachedLabel<int>.Rows(CachedRows);
    private readonly CachedLabel<(string Tag, string Name)>[] _titles = CachedLabel<(string Tag, string Name)>.Rows(CachedRows);
    private readonly CachedLabel<(string Leader, ulong Power, byte Online, int Version)>[] _subs =
        CachedLabel<(string Leader, ulong Power, byte Online, int Version)>.Rows(CachedRows);
    private readonly CachedLabel<(int Members, int Max)>[] _counts = CachedLabel<(int Members, int Max)>.Rows(CachedRows);
    private readonly CachedLabel<(string Tag, string Name)> _detailTitle = new();
    private readonly CachedLabel<(byte Members, byte Max, byte Online, ulong Power, ulong Average, long Created, int Version)> _detailStats = new();

    // Apply, cancel and full are one button, and the guild it is about can change under it.
    private readonly UiChangeGuard<(string Tag, bool Applied, bool Full)> _apply = new();

    public SocialList List { get; } = new();

    public void Reset()
    {
        this.List.Reset();
        _apply.Forget();
    }

    public void Observe(in SocialFrame frame)
    {
        if (this.TryGetChosen(frame.Snapshot, frame.State, out GuildDirectoryEntry chosen))
        {
            _apply.Show(MeaningOfApply(frame.Snapshot, in chosen), frame.Seconds);
        }
    }

    public bool Click(in SocialFrame frame, in RectangleF content, Vector2 mouse)
    {
        SocialModalState state = frame.State;
        GuildDirectoryLayout layout = GuildDirectoryLayout.For(in content);
        if (layout.Search.Contains(mouse))
        {
            state.FocusInput(state.DirectorySearchInput);
            return true;
        }

        state.BlurAllInputs();
        for (int i = 0; i < s_sorts.Length; i++)
        {
            if (layout.Sort(s_sorts[i]).Contains(mouse))
            {
                state.DirectorySort = s_sorts[i];
                this.Show(state, page: 0);
                return true;
            }
        }

        GuildDirectorySnapshot directory = frame.Snapshot.DirectoryOrEmpty;
        int turn = UiPager.HitTest(layout.Pager, mouse, directory.Page, Pages(directory));
        if (turn != 0)
        {
            this.Show(state, (ushort)(directory.Page + turn));
            return true;
        }

        if (this.List.Press(layout.List, mouse))
        {
            return true;
        }

        if (this.List.Rows(layout.List, directory.Entries.Count).TryHit(mouse, out int index))
        {
            state.SelectedDirectoryTag = directory.Entries[index].Tag;
            _apply.Forget();
            return true;
        }

        if (!layout.Apply.Contains(mouse) || !this.TryGetChosen(frame.Snapshot, state, out GuildDirectoryEntry chosen))
        {
            return false;
        }

        if (!_apply.Takes(MeaningOfApply(frame.Snapshot, in chosen), frame.Seconds))
        {
            return true;
        }

        if (frame.Snapshot.HasAppliedTo(chosen.Tag))
        {
            _ = frame.Social.TryGuild(GuildAction.CancelApplication, string.Empty, guildTag: chosen.Tag);
        }
        else if (chosen.MemberCount < chosen.MaxMembers)
        {
            _ = frame.Social.TryGuild(GuildAction.Apply, string.Empty, guildTag: chosen.Tag);
        }

        return true;
    }

    public void Drag(in SocialFrame frame, in RectangleF content, Vector2 mouse) => this.List.Drag(GuildDirectoryLayout.For(in content).List, mouse);

    public bool Wheel(in SocialFrame frame, in RectangleF content, Vector2 mouse, int notches)
    {
        GuildDirectoryLayout layout = GuildDirectoryLayout.For(in content);
        if (!layout.ListCard.Contains(mouse))
        {
            return false;
        }

        _ = this.List.Rows(layout.List, frame.Snapshot.DirectoryOrEmpty.Entries.Count);
        this.List.Wheel(notches);
        return true;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in SocialFrame frame, in RectangleF content)
    {
        SocialModalState state = frame.State;
        SocialPointer pointer = frame.Pointer;
        GuildDirectoryLayout layout = GuildDirectoryLayout.For(in content);
        UiSurface.DrawCard(spriteBatch, skin, layout.ListCard);
        UiSurface.DrawCard(spriteBatch, skin, layout.DetailCard);
        RectangleF search = layout.Search;
        UiTextField.Draw(spriteBatch, skin, search, state.DirectorySearchInput, pointer.Over(in search), magnifier: true);
        for (int i = 0; i < s_sorts.Length; i++)
        {
            SocialControls.Chip(spriteBatch, skin, layout.Sort(s_sorts[i]), state.DirectorySort == s_sorts[i], pointer);
        }

        GuildDirectorySnapshot directory = frame.Snapshot.DirectoryOrEmpty;
        _ = this.TryGetChosen(frame.Snapshot, state, out GuildDirectoryEntry chosen);
        UiRowList rows = this.List.Rows(layout.List, directory.Entries.Count);
        for (int i = rows.Range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            bool isChosen = string.Equals(directory.Entries[i].Tag, state.SelectedDirectoryTag, StringComparison.OrdinalIgnoreCase);
            SocialRow.Draw(spriteBatch, skin, in row, pointer.Over(in row), isChosen);
        }

        this.List.Draw(spriteBatch, skin, layout.List, pointer.Mouse, pointer.Down);

        UiPager.Draw(spriteBatch, skin, layout.Pager, directory.Page, Pages(directory), pointer.Mouse, pointer.Down);
        if (chosen.Tag is not null)
        {
            bool applied = frame.Snapshot.HasAppliedTo(chosen.Tag);
            RectangleF apply = layout.Apply;
            SocialControls.Button(
                spriteBatch, skin, in apply, applied ? UiButtonKind.Secondary : UiButtonKind.Primary,
                pointer.State(in apply, applied || chosen.MemberCount < chosen.MaxMembers));
        }
    }

    public void DrawGeometry(GeometryBatch batch, in SocialFrame frame, in RectangleF content)
    {
        if (this.TryGetChosen(frame.Snapshot, frame.State, out _))
        {
            RectangleF detail = SocialModalLayout.Inner(GuildDirectoryLayout.For(in content).DetailCard);
            SocialGlyphs.DrawGuildCrest(batch, new Vector2(MathF.Floor(detail.X + 12f), MathF.Floor(detail.Y + 18f)));
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in RectangleF content)
    {
        SocialModalState state = frame.State;
        GuildDirectoryLayout layout = GuildDirectoryLayout.For(in content);
        UiTextField.DrawText(
            spriteBatch, skin, fonts.Ui, layout.Search, state.DirectorySearchInput, GameText.Get("social.directory.search_placeholder"), magnifier: true);
        for (int i = 0; i < s_sorts.Length; i++)
        {
            UiChip.DrawText(spriteBatch, fonts.Ui, GameText.Get(s_sortKeys[i]), layout.Sort(s_sorts[i]), state.DirectorySort == s_sorts[i]);
        }

        GuildDirectorySnapshot directory = frame.Snapshot.DirectoryOrEmpty;
        this.DrawRows(spriteBatch, fonts, in frame, in layout, directory);
        UiPager.DrawText(spriteBatch, fonts.Ui, layout.Pager, directory.Page, Pages(directory));
        SocialControls.Line(
            spriteBatch, fonts.Ui, _totalText.Format("social.directory.total", new TextArg("count", directory.TotalGuilds)), layout.Total.X,
            layout.Total.Y + 6f, layout.Total.Width, UiPalette.TextMuted, UiMetrics.CaptionScale);
        this.DrawChosen(spriteBatch, fonts, in frame, in layout);
    }

    private static (string Tag, bool Applied, bool Full) MeaningOfApply(SocialSnapshot snapshot, in GuildDirectoryEntry entry) =>
        (entry.Tag, snapshot.HasAppliedTo(entry.Tag), entry.MemberCount >= entry.MaxMembers);

    private static int Pages(GuildDirectorySnapshot directory) =>
        Math.Max(1, (directory.TotalGuilds + SocialLimits.GuildDirectoryPageSize - 1) / SocialLimits.GuildDirectoryPageSize);

    private void Show(SocialModalState state, ushort page)
    {
        state.DirectoryPage = page;
        state.DirectoryRefreshPending = true;
        this.List.Reset();
    }

    private void DrawRows(SpriteBatch spriteBatch, GameFontSet fonts, in SocialFrame frame, in GuildDirectoryLayout layout, GuildDirectorySnapshot directory)
    {
        IReadOnlyList<GuildDirectoryEntry> entries = directory.Entries;
        if (entries.Count == 0)
        {
            SocialControls.Hint(spriteBatch, fonts.Ui, GameText.Get(directory.TotalAllGuilds == 0 ? "social.directory.empty" : "social.empty.search"), layout.List);
            return;
        }

        int version = GameText.Current.Version;
        UiRowList rows = this.List.Rows(layout.List, entries.Count);
        for (int i = rows.Range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            GuildDirectoryEntry entry = entries[i];
            int at = (i - rows.Range.First) % CachedRows;
            string count = _counts[at].Get((entry.MemberCount, entry.MaxMembers), static k => $"{k.Members}/{k.Max}");
            string applied = frame.Snapshot.HasAppliedTo(entry.Tag) ? GameText.Get("social.directory.applied_badge") : string.Empty;
            float right = row.Right - MathF.Max(SocialRow.StatusWidth(fonts.Ui, count), SocialRow.StatusWidth(fonts.Ui, applied)) - UiMetrics.Space2;

            // The guild's place in the ranking stands in the sign column.
            SocialControls.Line(
                spriteBatch, fonts.Ui, _ranks[at].Get(entry.Rank, static k => k.ToString(CultureInfo.InvariantCulture)), row.X + SocialRow.SignInset,
                row.Y + 15f, SocialRow.SignWidth, entry.Rank is >= 1 and <= 3 ? UiPalette.GoldText : UiPalette.TextMuted, UiMetrics.CaptionScale);
            SocialRow.DrawLines(
                spriteBatch, fonts.Ui, in row, right, _titles[at].Get((entry.Tag, entry.Name), static k => $"[{k.Tag}] {k.Name}"), UiPalette.TextPrimary,
                _subs[at].Get(
                    (entry.LeaderName, entry.TotalPowers, entry.OnlineCount, version),
                    static k => GameText.Format(
                        "social.directory.row_sub",
                        new TextArg("leader", k.Leader),
                        new TextArg("power", PowerNumberFormatter.FormatCompact(k.Power)),
                        new TextArg("online", k.Online))),
                frame.Pointer);
            float countX = row.Right - SocialRow.StatusWidth(fonts.Ui, count);
            SocialControls.Line(spriteBatch, fonts.Ui, count, countX, row.Y + 7f, row.Right - countX, UiPalette.TextPrimary, UiMetrics.CaptionScale);
            if (applied.Length > 0)
            {
                float appliedX = row.Right - SocialRow.StatusWidth(fonts.Ui, applied);
                SocialControls.Line(spriteBatch, fonts.Ui, applied, appliedX, row.Y + 25f, row.Right - appliedX, UiPalette.SuccessText, UiMetrics.CaptionScale);
            }
        }
    }

    private void DrawChosen(SpriteBatch spriteBatch, GameFontSet fonts, in SocialFrame frame, in GuildDirectoryLayout layout)
    {
        if (!this.TryGetChosen(frame.Snapshot, frame.State, out GuildDirectoryEntry chosen))
        {
            SocialControls.Hint(spriteBatch, fonts.Ui, GameText.Get("social.directory.select_hint"), layout.DetailCard);
            return;
        }

        RectangleF inner = SocialModalLayout.Inner(layout.DetailCard);
        float headerX = inner.X + 32f;
        float headerWidth = inner.Right - headerX;
        SocialControls.Line(
            spriteBatch, fonts.Ui, _detailTitle.Get((chosen.Tag, chosen.Name), static k => $"[{k.Tag}] {k.Name}"), headerX, inner.Y, headerWidth,
            UiPalette.TextPrimary, UiMetrics.TitleScale);
        SocialControls.Line(
            spriteBatch, fonts.Ui,
            _detailRankText.Format("social.directory.detail_rank", new TextArg("rank", chosen.Rank), new TextArg("leader", chosen.LeaderName)),
            headerX, inner.Y + 24f, headerWidth, UiPalette.TextMuted, UiMetrics.CaptionScale);

        string stats = _detailStats.Get(
            (chosen.MemberCount, chosen.MaxMembers, chosen.OnlineCount, chosen.TotalPowers, chosen.AveragePower, chosen.CreatedUnixSeconds, GameText.Current.Version),
            static k => GameText.Format(
                "social.directory.detail_stats",
                new TextArg("members", k.Members),
                new TextArg("max", k.Max),
                new TextArg("online", k.Online),
                new TextArg("power", PowerNumberFormatter.FormatCompact(k.Power)),
                new TextArg("avg", PowerNumberFormatter.FormatCompact(k.Average)),
                new TextArg("founded", SocialTimeFormatter.FormatFoundedDate(k.Created))));
        SocialControls.Paragraph(spriteBatch, fonts.Ui, stats, new RectangleF(inner.X, inner.Y + 52f, inner.Width, 72f), UiPalette.TextPrimary);

        float noticeTop = inner.Y + 128f;
        string renown = _renownText.Format("social.directory.renown", new TextArg("renown", chosen.Renown));
        float renownX = inner.Right - SocialRow.StatusWidth(fonts.Ui, renown) + UiMetrics.Space2;
        SocialControls.Line(spriteBatch, fonts.Ui, GameText.Get("social.guild.notice_title"), inner.X, noticeTop, renownX - inner.X - UiMetrics.Space2, UiPalette.TextPrimary, UiMetrics.CaptionScale);
        SocialControls.Line(spriteBatch, fonts.Ui, renown, renownX, noticeTop, inner.Right - renownX, UiPalette.TextPrimary, UiMetrics.CaptionScale);
        bool any = chosen.Notice.Length > 0;
        SocialControls.Paragraph(
            spriteBatch, fonts.Ui, any ? chosen.Notice : GameText.Get("social.guild.notice_empty"),
            new RectangleF(inner.X, noticeTop + 20f, inner.Width, 72f), any ? UiPalette.TextPrimary : UiPalette.TextMuted);

        bool applied = frame.Snapshot.HasAppliedTo(chosen.Tag);
        bool full = chosen.MemberCount >= chosen.MaxMembers;
        RectangleF apply = layout.Apply;
        UiButton.DrawLabel(
            spriteBatch, fonts.Ui,
            GameText.Get(applied ? "social.directory.cancel_apply" : full ? "social.directory.guild_full" : "social.directory.apply"),
            in apply, frame.Pointer.State(in apply, applied || !full));
    }

    private bool TryGetChosen(SocialSnapshot snapshot, SocialModalState state, out GuildDirectoryEntry entry)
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
}
