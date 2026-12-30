// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Social.Guilds;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Social.Guilds;

namespace Carbon.Desktop.Hud.Social.Guild;

/// <summary>The roster's card: the search and its chips, the rows of members, and what stands there when there are none.</summary>
/// <param name="roster">Who is listed and chosen.</param>
internal sealed class GuildMemberList(GuildRoster roster)
{
    // More rows than the list can show.
    private const int CachedRows = 12;
    private const float YouTop = 7f;

    private readonly CachedLabel<(GuildRank Rank, ulong Power, byte ClassId, int Version)>[] _subs =
        CachedLabel<(GuildRank Rank, ulong Power, byte ClassId, int Version)>.Rows(CachedRows);
    private readonly CachedLabel<(long Bucket, int Version)>[] _seen = CachedLabel<(long Bucket, int Version)>.Rows(CachedRows);
    private readonly CachedLabel<(bool Invites, int Version)> _alone = new();
    private int _filterStamp;

    public SocialList List { get; } = new();

    /// <summary>Takes a press on the search, before the other fields lose the focus.</summary>
    public bool PressSearch(in SocialFrame frame, in GuildLayout layout, Vector2 mouse)
    {
        if (!layout.Filter.Search.Contains(mouse))
        {
            return false;
        }

        frame.State.FocusInput(frame.State.MemberSearchInput);
        return true;
    }

    public bool Press(in SocialFrame frame, in GuildLayout layout, Vector2 mouse)
    {
        if (layout.Filter.All.Contains(mouse) || layout.Filter.Online.Contains(mouse))
        {
            frame.State.GuildOnlineOnly = layout.Filter.Online.Contains(mouse);
            return true;
        }

        IReadOnlyList<GuildMemberEntry> members = this.Listed(in frame);
        if (this.List.Press(layout.List, mouse))
        {
            return true;
        }

        if (!this.List.Rows(layout.List, members.Count).TryHit(mouse, out int index))
        {
            return false;
        }

        frame.State.SelectedMemberName = members[index].Name;
        return true;
    }

    public bool Wheel(in SocialFrame frame, in GuildLayout layout, Vector2 mouse, int notches)
    {
        if (!layout.ListCard.Contains(mouse))
        {
            return false;
        }

        _ = this.List.Rows(layout.List, this.Listed(in frame).Count);
        this.List.Wheel(notches);
        return true;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in SocialFrame frame, in GuildLayout layout)
    {
        SocialModalState state = frame.State;
        SocialPointer pointer = frame.Pointer;
        UiSurface.DrawCard(spriteBatch, skin, layout.ListCard);
        layout.Filter.DrawSkin(spriteBatch, skin, state.MemberSearchInput, state.GuildOnlineOnly, pointer);
        IReadOnlyList<GuildMemberEntry> members = this.Listed(in frame);
        string chosen = roster.TryGetChosen(frame.Snapshot, state, frame.SelfName, out GuildMemberEntry member) ? member.Name : string.Empty;
        UiRowList rows = this.List.Rows(layout.List, members.Count);
        for (int i = rows.Range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            SocialRow.Draw(spriteBatch, skin, in row, pointer.Over(in row), GuildRoster.IsNamed(members[i], chosen));
            SocialRow.DrawSign(spriteBatch, skin, in row, Sign(members[i]), members[i].Online);
        }

        this.List.Draw(spriteBatch, skin, layout.List, pointer.Mouse, pointer.Down);
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in GuildLayout layout)
    {
        SocialModalState state = frame.State;
        layout.Filter.DrawText(spriteBatch, skin, fonts, state.MemberSearchInput, state.GuildOnlineOnly);
        IReadOnlyList<GuildMemberEntry> members = this.Listed(in frame);
        string? missing = GuildRoster.Missing(
            frame.Snapshot, members, state.MemberSearchInput.Text.Trim(), state.GuildOnlineOnly, frame.SelfName);
        if (members.Count == 0)
        {
            SocialControls.Hint(spriteBatch, fonts.Ui, GameText.Get(missing!), layout.List);
            return;
        }

        int version = GameText.Current.Version;
        UiRowList rows = this.List.Rows(layout.List, members.Count);
        for (int i = rows.Range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            this.DrawRow(spriteBatch, fonts.Ui, in frame, members[i], in row, (i - rows.Range.First) % CachedRows);
        }

        RectangleF below = new(layout.List.X, layout.List.Y + SocialList.Pitch, layout.List.Width, SocialList.Pitch * 2f);
        if (frame.Snapshot.Members.Count == 1)
        {
            string alone = _alone.Get(
                (GuildPermissions.CanInvite(frame.Snapshot.MyRank), version),
                static k => k.Invites
                    ? $"{GameText.Get("social.guild.alone")}\n{GameText.Get("social.guild.alone_invite")}"
                    : GameText.Get("social.guild.alone"));
            SocialControls.Hint(spriteBatch, fonts.Ui, alone, below);
        }
        else if (missing is not null)
        {
            SocialControls.Hint(spriteBatch, fonts.Ui, GameText.Get(missing), below);
        }
    }

    private static SocialSign Sign(GuildMemberEntry member) => member.Rank switch
    {
        GuildRank.Leader => SocialSign.Leader,
        GuildRank.Officer => SocialSign.Officer,
        GuildRank.Member or GuildRank.None or _ => member.Online ? SocialSign.Online : SocialSign.Offline,
    };

    // A changed filter starts the list at its top.
    private IReadOnlyList<GuildMemberEntry> Listed(in SocialFrame frame)
    {
        IReadOnlyList<GuildMemberEntry> members = roster.List(frame.Snapshot, frame.State);
        if (_filterStamp != roster.FilterStamp)
        {
            _filterStamp = roster.FilterStamp;
            this.List.Reset();
        }

        return members;
    }

    private void DrawRow(
        SpriteBatch spriteBatch, BitmapFont font, in SocialFrame frame, GuildMemberEntry member, in RectangleF row, int slot)
    {
        int version = GameText.Current.Version;
        string status = member.Online
            ? GameText.Get("social.online")
            : _seen[slot].Get(
                (SocialTimeFormatter.LastOnlineBucket(member.LastOnlineUnixSeconds, frame.NowUtc), version),
                static k => SocialTimeFormatter.FormatBucket(k.Bucket));
        string sub = _subs[slot].Get(
            (member.Rank, member.Power, member.ClassId, version),
            static k => $"{SocialTimeFormatter.RankName(k.Rank)} · {SocialTimeFormatter.LevelAndClass(k.Power, k.ClassId)}");
        float right = row.Right - SocialRow.StatusWidth(font, status);
        SocialRow.DrawLines(
            spriteBatch, font, in row, right, member.Name, member.Online ? UiPalette.TextPrimary : UiPalette.TextMuted, sub, frame.Pointer);
        if (GuildRoster.IsNamed(member, frame.SelfName))
        {
            float x = SocialRow.TextX(in row) + font.MeasureString(member.Name, TextLayoutOptions.Default, UiMetrics.BodyScale).Width + UiMetrics.Space2;
            SocialControls.Line(spriteBatch, font, GameText.Get("social.guild.you"), x, row.Y + YouTop, right - x, UiPalette.TextMuted, UiMetrics.CaptionScale);
        }

        SocialRow.DrawStatus(spriteBatch, font, in row, status, member.Online ? UiPalette.SuccessText : UiPalette.TextMuted);
    }
}
