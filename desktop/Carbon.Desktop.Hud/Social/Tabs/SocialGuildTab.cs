// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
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
using Carbon.Graphics.Fonts.Layout;
using Carbon.Social.Guilds;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>The page of the player's guild: banner, roster, notice, the chosen member and the guild's own actions.</summary>
internal sealed class SocialGuildTab : ISocialPage
{
    // More rows than the list can show.
    private const int CachedRows = 12;

    private readonly List<GuildMemberEntry> _filtered = new(SocialLimits.MaxGuildMembers);
    private readonly CachedLabel<(string Tag, string Name)> _bannerTitle = new();
    private readonly CachedLabel<(int Online, int Total, ulong Power, ushort Rank, long Created, int Version)> _bannerMeta = new();
    private readonly CachedLabel<(GuildRank Rank, int Version)> _myRank = new();
    private readonly CachedLabel<(GuildRank Rank, ulong Power, byte ClassId, int Version)>[] _subs =
        CachedLabel<(GuildRank Rank, ulong Power, byte ClassId, int Version)>.Rows(CachedRows);
    private readonly CachedLabel<(long Bucket, int Version)>[] _seen = CachedLabel<(long Bucket, int Version)>.Rows(CachedRows);
    private readonly CachedLabel<(GuildRank Rank, ulong Power, byte ClassId, int Version)> _chosenMeta = new();
    private readonly CachedLabel<(long Bucket, int Version)> _chosenSeen = new();

    private SocialSnapshot? _filteredSnapshot;
    private bool _filteredOnline;
    private string? _filteredText;

    public SocialList List { get; } = new();

    public void Reset() => this.List.Reset();

    public IReadOnlyList<GuildMemberEntry> CollectFiltered(SocialSnapshot snapshot, SocialModalState state)
    {
        string text = state.MemberSearchInput.Text;
        bool sameFilter = _filteredOnline == state.GuildOnlineOnly && string.Equals(_filteredText, text, StringComparison.Ordinal);
        if (ReferenceEquals(_filteredSnapshot, snapshot) && sameFilter)
        {
            return _filtered;
        }

        if (!sameFilter)
        {
            this.List.Reset();
        }

        _filteredSnapshot = snapshot;
        _filteredOnline = state.GuildOnlineOnly;
        _filteredText = text;
        _filtered.Clear();
        string query = text.Trim();
        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            GuildMemberEntry member = snapshot.Members[i];
            if ((!state.GuildOnlineOnly || member.Online) && (query.Length == 0 || member.Name.Contains(query, StringComparison.OrdinalIgnoreCase)))
            {
                _filtered.Add(member);
            }
        }

        return _filtered;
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

    public bool Click(in SocialFrame frame, in RectangleF content, Vector2 mouse)
    {
        SocialModalState state = frame.State;
        SocialSnapshot snapshot = frame.Snapshot;
        bool runs = GuildPermissions.CanInvite(snapshot.MyRank);
        bool edits = GuildPermissions.CanEditNotice(snapshot.MyRank);
        GuildLayout layout = GuildLayout.For(in content, runs);

        if (layout.Filter.Search.Contains(mouse))
        {
            state.FocusInput(state.MemberSearchInput);
            return true;
        }

        if (runs && layout.InviteInput.Contains(mouse))
        {
            state.FocusInput(state.InviteMemberInput);
            return true;
        }

        if (edits && state.IsEditingNotice && layout.NoticeInput.Contains(mouse))
        {
            state.FocusInput(state.NoticeInput);
            return true;
        }

        if (edits && layout.NoticeEdit.Contains(mouse))
        {
            if (state.IsEditingNotice)
            {
                this.SaveNotice(frame.Social, state);
            }
            else
            {
                state.IsEditingNotice = true;
                state.NoticeInput.SetText(snapshot.GuildNotice);
                state.FocusInput(state.NoticeInput);
            }

            return true;
        }

        state.BlurAllInputs();
        if (layout.Chat.Contains(mouse))
        {
            frame.Chat.BeginGuildTyping();
            state.Dismiss();
            return true;
        }

        if (layout.Filter.All.Contains(mouse) || layout.Filter.Online.Contains(mouse))
        {
            state.GuildOnlineOnly = layout.Filter.Online.Contains(mouse);
            return true;
        }

        if (runs && layout.InviteButton.Contains(mouse))
        {
            this.SubmitInvite(frame.Social, state);
            return true;
        }

        if (layout.Leave.Contains(mouse))
        {
            SocialConfirmKind kind = GuildMemberRights.Disbands(snapshot.MyRank, snapshot.Members.Count)
                ? SocialConfirmKind.DisbandGuild
                : SocialConfirmKind.LeaveGuild;
            state.OpenConfirm(kind, snapshot.GuildName);
            return true;
        }

        IReadOnlyList<GuildMemberEntry> members = this.CollectFiltered(snapshot, state);
        if (this.List.Press(layout.List, mouse))
        {
            return true;
        }

        if (this.List.Rows(layout.List, members.Count).TryHit(mouse, out int index))
        {
            state.SelectedMemberName = members[index].Name;
            return true;
        }

        return this.TryGetChosen(snapshot, state, out GuildMemberEntry chosen) && this.ClickAction(in frame, in layout, chosen, mouse);
    }

    public void Drag(in SocialFrame frame, in RectangleF content, Vector2 mouse) =>
        this.List.Drag(GuildLayout.For(in content, GuildPermissions.CanInvite(frame.Snapshot.MyRank)).List, mouse);

    public bool Wheel(in SocialFrame frame, in RectangleF content, Vector2 mouse, int notches)
    {
        GuildLayout layout = GuildLayout.For(in content, GuildPermissions.CanInvite(frame.Snapshot.MyRank));
        if (!layout.ListCard.Contains(mouse))
        {
            return false;
        }

        _ = this.List.Rows(layout.List, this.CollectFiltered(frame.Snapshot, frame.State).Count);
        this.List.Wheel(notches);
        return true;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in SocialFrame frame, in RectangleF content)
    {
        SocialModalState state = frame.State;
        SocialPointer pointer = frame.Pointer;
        SocialSnapshot snapshot = frame.Snapshot;
        bool runs = GuildPermissions.CanInvite(snapshot.MyRank);
        GuildLayout layout = GuildLayout.For(in content, runs);

        UiSurface.DrawCard(spriteBatch, skin, layout.Banner);
        UiSurface.DrawCard(spriteBatch, skin, layout.ListCard);
        UiSurface.DrawCard(spriteBatch, skin, layout.NoticeCard);
        UiSurface.DrawCard(spriteBatch, skin, layout.MemberCard);
        UiSurface.DrawCard(spriteBatch, skin, layout.GuildCard);
        RectangleF chat = layout.Chat;
        SocialControls.Button(spriteBatch, skin, in chat, UiButtonKind.Secondary, pointer.State(in chat));
        layout.Filter.DrawSkin(spriteBatch, skin, state.MemberSearchInput, state.GuildOnlineOnly, pointer);

        if (GuildPermissions.CanEditNotice(snapshot.MyRank))
        {
            RectangleF edit = layout.NoticeEdit;
            SocialControls.Button(spriteBatch, skin, in edit, state.IsEditingNotice ? UiButtonKind.Primary : UiButtonKind.Secondary, pointer.State(in edit));
            if (state.IsEditingNotice)
            {
                RectangleF notice = layout.NoticeInput;
                UiTextField.Draw(spriteBatch, skin, notice, state.NoticeInput, pointer.Over(in notice));
            }
        }

        if (runs)
        {
            RectangleF input = layout.InviteInput;
            UiTextField.Draw(spriteBatch, skin, input, state.InviteMemberInput, pointer.Over(in input));
            RectangleF invite = layout.InviteButton;
            SocialControls.Button(
                spriteBatch, skin, in invite, UiButtonKind.Secondary, pointer.State(in invite, state.InviteMemberInput.Text.Trim().Length > 0));
        }

        RectangleF leave = layout.Leave;
        SocialControls.Button(spriteBatch, skin, in leave, UiButtonKind.Danger, pointer.State(in leave));

        IReadOnlyList<GuildMemberEntry> members = this.CollectFiltered(snapshot, state);
        bool hasChosen = this.TryGetChosen(snapshot, state, out GuildMemberEntry chosen);
        UiRowList rows = this.List.Rows(layout.List, members.Count);
        for (int i = rows.Range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            GuildMemberEntry member = members[i];
            bool isChosen = string.Equals(member.Name, state.SelectedMemberName, StringComparison.OrdinalIgnoreCase);
            SocialRow.Draw(spriteBatch, skin, in row, pointer.Over(in row), isChosen);
            SocialRow.DrawSign(spriteBatch, skin, in row, Sign(member), member.Online);
        }

        this.List.Draw(spriteBatch, skin, layout.List, pointer.Mouse, pointer.Down);
        if (!hasChosen || IsSelf(in frame, chosen))
        {
            return;
        }

        GuildMemberRights rights = GuildMemberRights.Over(snapshot.MyRank, chosen.Rank);
        (RectangleF whisper, RectangleF rank, RectangleF party, RectangleF transfer, RectangleF kick) = layout.Actions(chosen.Online, rights);
        DrawIfAny(spriteBatch, skin, whisper, UiButtonKind.Primary, pointer);
        DrawIfAny(spriteBatch, skin, rank, UiButtonKind.Secondary, pointer);
        DrawIfAny(spriteBatch, skin, party, UiButtonKind.Secondary, pointer);
        DrawIfAny(spriteBatch, skin, transfer, UiButtonKind.Secondary, pointer);
        DrawIfAny(spriteBatch, skin, kick, UiButtonKind.Danger, pointer);
    }

    public void DrawGeometry(GeometryBatch batch, in SocialFrame frame, in RectangleF content)
    {
        RectangleF banner = GuildLayout.For(in content, invites: false).Banner;
        SocialGlyphs.DrawGuildCrest(batch, new Vector2(MathF.Floor(banner.X + 24f), MathF.Floor(banner.Y + (banner.Height * 0.5f))));
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in RectangleF content)
    {
        SocialSnapshot snapshot = frame.Snapshot;
        GuildLayout layout = GuildLayout.For(in content, GuildPermissions.CanInvite(snapshot.MyRank));
        this.DrawBanner(spriteBatch, fonts, in frame, in layout);
        layout.Filter.DrawText(spriteBatch, skin, fonts, frame.State.MemberSearchInput, frame.State.GuildOnlineOnly);
        string myRank = _myRank.Get(
            (snapshot.MyRank, GameText.Current.Version),
            static k => GameText.Format("social.guild.my_rank_line", new TextArg("rank", SocialTimeFormatter.RankName(k.Rank))));
        SocialControls.Line(
            spriteBatch, fonts.Ui, myRank, layout.Summary.X, layout.Summary.Y, layout.Summary.Width, UiPalette.TextMuted, UiMetrics.CaptionScale);
        this.DrawRows(spriteBatch, fonts, in frame, in layout);
        this.DrawNotice(spriteBatch, skin, fonts, in frame, in layout);
        this.DrawChosen(spriteBatch, fonts, in frame, in layout);
        this.DrawGuildCard(spriteBatch, skin, fonts, in frame, in layout);
    }

    private static SocialSign Sign(GuildMemberEntry member) => member.Rank switch
    {
        GuildRank.Leader => SocialSign.Leader,
        GuildRank.Officer => SocialSign.Officer,
        GuildRank.Member or GuildRank.None or _ => member.Online ? SocialSign.Online : SocialSign.Offline,
    };

    private static bool IsSelf(in SocialFrame frame, GuildMemberEntry member) =>
        string.Equals(member.Name, frame.SelfName, StringComparison.OrdinalIgnoreCase);

    private static void DrawIfAny(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bounds, UiButtonKind kind, SocialPointer pointer)
    {
        if (bounds.Width > 0f)
        {
            SocialControls.Button(spriteBatch, skin, in bounds, kind, pointer.State(in bounds));
        }
    }

    private static void LabelIfAny(SpriteBatch spriteBatch, GameFontSet fonts, in RectangleF bounds, string key, SocialPointer pointer)
    {
        if (bounds.Width > 0f)
        {
            UiButton.DrawLabel(spriteBatch, fonts.Ui, GameText.Get(key), in bounds, pointer.State(in bounds), UiMetrics.CaptionScale);
        }
    }

    private void DrawBanner(SpriteBatch spriteBatch, GameFontSet fonts, in SocialFrame frame, in GuildLayout layout)
    {
        SocialSnapshot snapshot = frame.Snapshot;
        RectangleF banner = layout.Banner;
        float x = banner.X + 44f;
        float width = layout.Chat.X - UiMetrics.Space2 - x;
        string title = _bannerTitle.Get((snapshot.GuildTag, snapshot.GuildName), static k => $"[{k.Tag}] {k.Name}");
        SocialControls.Line(spriteBatch, fonts.Ui, title, x, banner.Y + 8f, width, UiPalette.TextPrimary, UiMetrics.TitleScale);

        int online = 0;
        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            online += snapshot.Members[i].Online ? 1 : 0;
        }

        string meta = _bannerMeta.Get(
            (online, snapshot.Members.Count, snapshot.GuildTotalPower, snapshot.GuildLeaderboardRank, snapshot.GuildCreatedUnixSeconds, GameText.Current.Version),
            static k => GameText.Format(
                "social.guild.banner_stats",
                new TextArg("online", k.Online),
                new TextArg("count", k.Total),
                new TextArg("max", SocialLimits.MaxGuildMembers),
                new TextArg("power", PowerNumberFormatter.FormatCompact(k.Power)),
                new TextArg("founded", SocialTimeFormatter.FormatFoundedDate(k.Created)),
                new TextArg("rank", k.Rank > 0 ? GameText.Format("social.guild.bxh_rank", new TextArg("rank", k.Rank)) : "-")));
        SocialControls.Line(spriteBatch, fonts.Ui, meta, x, banner.Y + 33f, width, UiPalette.TextMuted, UiMetrics.CaptionScale);
        frame.Pointer.OfferCutText(
            meta, fonts.Ui.MeasureString(meta, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width, width, in banner);
        RectangleF chat = layout.Chat;
        UiButton.DrawLabel(spriteBatch, fonts.Ui, GameText.Get("social.guild.chat_btn"), in chat, frame.Pointer.State(in chat), UiMetrics.CaptionScale);
    }

    private void DrawRows(SpriteBatch spriteBatch, GameFontSet fonts, in SocialFrame frame, in GuildLayout layout)
    {
        IReadOnlyList<GuildMemberEntry> members = this.CollectFiltered(frame.Snapshot, frame.State);
        if (members.Count == 0)
        {
            SocialControls.Hint(spriteBatch, fonts.Ui, GameText.Get("social.empty.search"), layout.List);
            return;
        }

        int version = GameText.Current.Version;
        UiRowList rows = this.List.Rows(layout.List, members.Count);
        for (int i = rows.Range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            GuildMemberEntry member = members[i];
            int at = (i - rows.Range.First) % CachedRows;
            string status = member.Online
                ? GameText.Get("social.online")
                : _seen[at].Get(
                    (SocialTimeFormatter.LastOnlineBucket(member.LastOnlineUnixSeconds, frame.NowUtc), version),
                    static k => SocialTimeFormatter.FormatBucket(k.Bucket));
            string sub = _subs[at].Get(
                (member.Rank, member.Power, member.ClassId, version),
                static k => $"{SocialTimeFormatter.RankName(k.Rank)} · {SocialTimeFormatter.LevelAndClass(k.Power, k.ClassId)}");
            SocialRow.DrawLines(
                spriteBatch, fonts.Ui, in row, row.Right - SocialRow.StatusWidth(fonts.Ui, status), member.Name,
                member.Online ? UiPalette.TextPrimary : UiPalette.TextMuted, sub, frame.Pointer);
            SocialRow.DrawStatus(spriteBatch, fonts.Ui, in row, status, member.Online ? UiPalette.SuccessText : UiPalette.TextMuted);
        }
    }

    private void DrawNotice(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in GuildLayout layout)
    {
        SocialModalState state = frame.State;
        SocialSnapshot snapshot = frame.Snapshot;
        bool edits = GuildPermissions.CanEditNotice(snapshot.MyRank);
        RectangleF inner = SocialModalLayout.Inner(layout.NoticeCard);
        SocialControls.Line(
            spriteBatch, fonts.Ui, GameText.Get("social.guild.notice_title"), inner.X, inner.Y - 2f,
            layout.NoticeEdit.X - UiMetrics.Space2 - inner.X, UiPalette.TextPrimary);
        if (edits)
        {
            RectangleF edit = layout.NoticeEdit;
            UiButton.DrawLabel(
                spriteBatch, fonts.Ui, GameText.Get(state.IsEditingNotice ? "social.guild.notice_save" : "social.guild.notice_edit"), in edit,
                frame.Pointer.State(in edit), UiMetrics.CaptionScale);
        }

        if (edits && state.IsEditingNotice)
        {
            UiTextField.DrawText(spriteBatch, skin, fonts.Ui, layout.NoticeInput, state.NoticeInput, GameText.Get("social.guild.notice_placeholder"));
            return;
        }

        bool any = snapshot.GuildNotice.Length > 0;
        SocialControls.Paragraph(
            spriteBatch, fonts.Ui, any ? snapshot.GuildNotice : GameText.Get("social.guild.notice_empty"),
            new RectangleF(inner.X, inner.Y + 24f, inner.Width, inner.Height - 24f), any ? UiPalette.TextPrimary : UiPalette.TextMuted);
    }

    private void DrawChosen(SpriteBatch spriteBatch, GameFontSet fonts, in SocialFrame frame, in GuildLayout layout)
    {
        SocialSnapshot snapshot = frame.Snapshot;
        if (!this.TryGetChosen(snapshot, frame.State, out GuildMemberEntry chosen))
        {
            SocialControls.Hint(spriteBatch, fonts.Ui, GameText.Get("social.guild.select_member_hint"), layout.MemberCard);
            return;
        }

        int version = GameText.Current.Version;
        RectangleF card = layout.MemberCard;
        float x = card.X + UiMetrics.CardInset;
        float width = card.Width - (UiMetrics.CardInset * 2f);
        SocialControls.Line(spriteBatch, fonts.Ui, chosen.Name, x, card.Y + GuildLayout.MemberNameTop, width, UiPalette.TextPrimary, UiMetrics.TitleScale);
        string meta = _chosenMeta.Get(
            (chosen.Rank, chosen.Power, chosen.ClassId, version),
            static k => $"{SocialTimeFormatter.RankName(k.Rank)} · {SocialTimeFormatter.LevelAndClass(k.Power, k.ClassId)}");
        SocialControls.Line(spriteBatch, fonts.Ui, meta, x, card.Y + GuildLayout.MemberMetaTop, width, UiPalette.TextPrimary, UiMetrics.CaptionScale);
        string seen = chosen.Online
            ? GameText.Get("social.online")
            : _chosenSeen.Get(
                (SocialTimeFormatter.LastOnlineBucket(chosen.LastOnlineUnixSeconds, frame.NowUtc), version),
                static k => GameText.Format("social.last_seen_label", new TextArg("time", SocialTimeFormatter.FormatBucket(k.Bucket))));
        SocialControls.Line(
            spriteBatch, fonts.Ui, seen, x, card.Y + GuildLayout.MemberPresenceTop, width, chosen.Online ? UiPalette.SuccessText : UiPalette.TextMuted,
            UiMetrics.CaptionScale);

        if (IsSelf(in frame, chosen))
        {
            return;
        }

        GuildMemberRights rights = GuildMemberRights.Over(snapshot.MyRank, chosen.Rank);
        (RectangleF whisper, RectangleF rank, RectangleF party, RectangleF transfer, RectangleF kick) = layout.Actions(chosen.Online, rights);
        LabelIfAny(spriteBatch, fonts, whisper, "social.action.whisper", frame.Pointer);
        LabelIfAny(spriteBatch, fonts, rank, rights.CanPromote ? "social.action.promote" : "social.action.demote", frame.Pointer);
        LabelIfAny(spriteBatch, fonts, party, "social.action.invite_party", frame.Pointer);
        LabelIfAny(spriteBatch, fonts, transfer, "social.action.make_leader", frame.Pointer);
        LabelIfAny(spriteBatch, fonts, kick, "social.action.kick", frame.Pointer);
    }

    private void DrawGuildCard(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in GuildLayout layout)
    {
        SocialSnapshot snapshot = frame.Snapshot;
        SocialModalState state = frame.State;
        if (GuildPermissions.CanInvite(snapshot.MyRank))
        {
            UiTextField.DrawText(spriteBatch, skin, fonts.Ui, layout.InviteInput, state.InviteMemberInput, GameText.Get("social.guild.invite_placeholder"));
            RectangleF invite = layout.InviteButton;
            UiButton.DrawLabel(
                spriteBatch, fonts.Ui, GameText.Get("social.guild.invite_btn"), in invite,
                frame.Pointer.State(in invite, state.InviteMemberInput.Text.Trim().Length > 0), UiMetrics.CaptionScale);
        }

        RectangleF leave = layout.Leave;
        UiButton.DrawLabel(
            spriteBatch, fonts.Ui,
            GameText.Get(GuildMemberRights.Disbands(snapshot.MyRank, snapshot.Members.Count) ? "social.guild.disband" : "social.guild.leave"),
            in leave, frame.Pointer.State(in leave), UiMetrics.CaptionScale);
    }

    private bool ClickAction(in SocialFrame frame, in GuildLayout layout, GuildMemberEntry chosen, Vector2 mouse)
    {
        if (IsSelf(in frame, chosen))
        {
            return false;
        }

        GuildMemberRights rights = GuildMemberRights.Over(frame.Snapshot.MyRank, chosen.Rank);
        (RectangleF whisper, RectangleF rank, RectangleF party, RectangleF transfer, RectangleF kick) = layout.Actions(chosen.Online, rights);
        if (whisper.Contains(mouse))
        {
            frame.Chat.BeginWhisper(chosen.Name);
            frame.State.Dismiss();
        }
        else if (party.Contains(mouse))
        {
            frame.State.PendingPartyInvite = chosen.Name;
        }
        else if (rank.Contains(mouse))
        {
            _ = frame.Social.TryGuild(rights.CanPromote ? GuildAction.Promote : GuildAction.Demote, chosen.Name);
        }
        else if (transfer.Contains(mouse))
        {
            frame.State.OpenConfirm(SocialConfirmKind.TransferLeader, chosen.Name);
        }
        else if (kick.Contains(mouse))
        {
            frame.State.OpenConfirm(SocialConfirmKind.KickMember, chosen.Name);
        }
        else
        {
            return false;
        }

        return true;
    }

    private bool TryGetChosen(SocialSnapshot snapshot, SocialModalState state, out GuildMemberEntry member)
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
