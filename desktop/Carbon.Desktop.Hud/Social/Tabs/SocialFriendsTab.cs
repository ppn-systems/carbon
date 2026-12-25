// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Social.Guilds;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>The friends page: the list with its search, adding by name, and what can be done with the chosen friend.</summary>
internal sealed class SocialFriendsTab : ISocialPage
{
    // More rows than the list can show.
    private const int CachedRows = 12;

    private readonly List<FriendEntry> _filtered = new(SocialLimits.MaxFriends);
    private readonly CachedText _summaryText = new();
    private readonly CachedLabel<(string Tag, string Name)>[] _titles = CachedLabel<(string Tag, string Name)>.Rows(CachedRows);
    private readonly CachedLabel<(ulong Power, byte ClassId, int Version)>[] _subs = CachedLabel<(ulong Power, byte ClassId, int Version)>.Rows(CachedRows);
    private readonly CachedLabel<(long Bucket, int Version)>[] _seen = CachedLabel<(long Bucket, int Version)>.Rows(CachedRows);
    private readonly CachedLabel<(string Tag, string Name)> _chosenTitle = new();
    private readonly CachedLabel<(ulong Power, byte ClassId, string Title, int Version)> _chosenMeta = new();
    private readonly CachedLabel<(long Bucket, int Version)> _chosenSeen = new();

    private SocialSnapshot? _filteredSnapshot;
    private bool _filteredOnline;
    private string? _filteredText;

    public SocialList List { get; } = new();

    public void Reset() => this.List.Reset();

    public IReadOnlyList<FriendEntry> CollectFiltered(SocialSnapshot snapshot, SocialModalState state)
    {
        string text = state.FriendSearchInput.Text;
        bool sameFilter = _filteredOnline == state.FriendsOnlineOnly && string.Equals(_filteredText, text, StringComparison.Ordinal);
        if (ReferenceEquals(_filteredSnapshot, snapshot) && sameFilter)
        {
            return _filtered;
        }

        if (!sameFilter)
        {
            this.List.Reset();
        }

        _filteredSnapshot = snapshot;
        _filteredOnline = state.FriendsOnlineOnly;
        _filteredText = text;
        _filtered.Clear();
        string query = text.Trim();
        for (int i = 0; i < snapshot.Friends.Count; i++)
        {
            FriendEntry entry = snapshot.Friends[i];
            if ((!state.FriendsOnlineOnly || entry.Online) && (query.Length == 0 || entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase)))
            {
                _filtered.Add(entry);
            }
        }

        return _filtered;
    }

    public void SubmitAddFriend(ISocialSession social, SocialModalState state)
    {
        string target = state.AddFriendInput.Text.Trim();
        if (target.Length > 0)
        {
            // The name stays until the server accepts it, so a wrong one can be corrected.
            _ = social.TryFriend(FriendAction.Request, target);
        }
    }

    public bool Click(in SocialFrame frame, in RectangleF content, Vector2 mouse)
    {
        SocialModalState state = frame.State;
        FriendsLayout layout = FriendsLayout.For(in content);
        if (layout.Filter.Search.Contains(mouse))
        {
            state.FocusInput(state.FriendSearchInput);
            return true;
        }

        if (layout.AddInput.Contains(mouse))
        {
            state.FocusInput(state.AddFriendInput);
            return true;
        }

        state.BlurAllInputs();
        if (layout.Filter.All.Contains(mouse) || layout.Filter.Online.Contains(mouse))
        {
            state.FriendsOnlineOnly = layout.Filter.Online.Contains(mouse);
            return true;
        }

        if (layout.AddButton.Contains(mouse))
        {
            this.SubmitAddFriend(frame.Social, state);
            return true;
        }

        IReadOnlyList<FriendEntry> friends = this.CollectFiltered(frame.Snapshot, state);
        if (this.List.Press(layout.List, mouse))
        {
            return true;
        }

        if (this.List.Rows(layout.List, friends.Count).TryHit(mouse, out int index))
        {
            state.SelectedFriendName = friends[index].Name;
            return true;
        }

        return this.TryGetChosen(frame.Snapshot, state, out FriendEntry chosen) && this.ClickAction(in frame, in layout, chosen, mouse);
    }

    public void Drag(in SocialFrame frame, in RectangleF content, Vector2 mouse) => this.List.Drag(FriendsLayout.For(in content).List, mouse);

    public bool Wheel(in SocialFrame frame, in RectangleF content, Vector2 mouse, int notches)
    {
        FriendsLayout layout = FriendsLayout.For(in content);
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
        FriendsLayout layout = FriendsLayout.For(in content);
        UiSurface.DrawCard(spriteBatch, skin, layout.ListCard);
        UiSurface.DrawCard(spriteBatch, skin, layout.AddCard);
        UiSurface.DrawCard(spriteBatch, skin, layout.DetailCard);
        layout.Filter.DrawSkin(spriteBatch, skin, state.FriendSearchInput, state.FriendsOnlineOnly, pointer);

        RectangleF input = layout.AddInput;
        UiTextField.Draw(spriteBatch, skin, input, state.AddFriendInput, pointer.Over(in input));
        RectangleF add = layout.AddButton;
        SocialControls.Button(spriteBatch, skin, in add, UiButtonKind.Secondary, pointer.State(in add, state.AddFriendInput.Text.Trim().Length > 0));

        IReadOnlyList<FriendEntry> friends = this.CollectFiltered(frame.Snapshot, state);
        _ = this.TryGetChosen(frame.Snapshot, state, out FriendEntry chosen);
        UiRowList rows = this.List.Rows(layout.List, friends.Count);
        for (int i = rows.Range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            bool isChosen = string.Equals(friends[i].Name, state.SelectedFriendName, StringComparison.OrdinalIgnoreCase);
            SocialRow.Draw(spriteBatch, skin, in row, pointer.Over(in row), isChosen);
            SocialRow.DrawSign(spriteBatch, skin, in row, friends[i].Online ? SocialSign.Online : SocialSign.Offline);
        }

        this.List.Draw(spriteBatch, skin, layout.List, pointer.Mouse, pointer.Down);
        if (chosen.Name is null)
        {
            return;
        }

        bool canInvite = CanInviteToGuild(frame.Social, chosen.Name);
        (RectangleF party, RectangleF whisper, RectangleF guild, RectangleF remove) = layout.Actions(canInvite);
        if (chosen.Online)
        {
            SocialControls.Button(spriteBatch, skin, in party, UiButtonKind.Secondary, pointer.State(in party));
        }

        SocialControls.Button(spriteBatch, skin, in whisper, UiButtonKind.Primary, pointer.State(in whisper, chosen.Online));
        if (canInvite)
        {
            SocialControls.Button(spriteBatch, skin, in guild, UiButtonKind.Secondary, pointer.State(in guild));
        }

        SocialControls.Button(spriteBatch, skin, in remove, UiButtonKind.Danger, pointer.State(in remove));
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in RectangleF content)
    {
        SocialModalState state = frame.State;
        SocialSnapshot snapshot = frame.Snapshot;
        FriendsLayout layout = FriendsLayout.For(in content);
        layout.Filter.DrawText(spriteBatch, skin, fonts, state.FriendSearchInput, state.FriendsOnlineOnly);
        SocialControls.Line(
            spriteBatch,
            fonts.Ui,
            _summaryText.Format(
                "social.friends.count_summary",
                new TextArg("online", snapshot.FriendsOnline),
                new TextArg("total", snapshot.Friends.Count),
                new TextArg("max", SocialLimits.MaxFriends)),
            layout.Summary.X,
            layout.Summary.Y,
            layout.Summary.Width,
            UiPalette.TextMuted,
            UiMetrics.CaptionScale);
        this.DrawRows(spriteBatch, fonts, in frame, in layout);
        this.DrawAdd(spriteBatch, skin, fonts, in frame, in layout);
        this.DrawChosen(spriteBatch, fonts, in frame, in layout);
    }

    internal static bool CanInviteToGuild(ISocialSession social, string playerName)
    {
        SocialSnapshot snapshot = social.Snapshot;
        if (!snapshot.InGuild || !GuildPermissions.CanInvite(snapshot.MyRank) || social.GetGuildTag(playerName).Length > 0)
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

    private void DrawRows(SpriteBatch spriteBatch, GameFontSet fonts, in SocialFrame frame, in FriendsLayout layout)
    {
        SocialSnapshot snapshot = frame.Snapshot;
        IReadOnlyList<FriendEntry> friends = this.CollectFiltered(snapshot, frame.State);
        if (friends.Count == 0)
        {
            SocialControls.Hint(spriteBatch, fonts.Ui, GameText.Get(snapshot.Friends.Count == 0 ? "social.empty.friends" : "social.empty.search"), layout.List);
            return;
        }

        int version = GameText.Current.Version;
        UiRowList rows = this.List.Rows(layout.List, friends.Count);
        for (int i = rows.Range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            FriendEntry entry = friends[i];
            int at = (i - rows.Range.First) % CachedRows;
            string title = _titles[at].Get((frame.Social.GetGuildTag(entry.Name), entry.Name), static k => k.Tag.Length > 0 ? $"[{k.Tag}] {k.Name}" : k.Name);
            string sub = _subs[at].Get((entry.Power, entry.ClassId, version), static k => SocialTimeFormatter.LevelAndClass(k.Power, k.ClassId));
            string status = entry.Online
                ? GameText.Get("social.online")
                : _seen[at].Get(
                    (SocialTimeFormatter.LastOnlineBucket(entry.LastOnlineUnixSeconds, frame.NowUtc), version),
                    static k => SocialTimeFormatter.FormatBucket(k.Bucket));
            SocialRow.DrawLines(
                spriteBatch, fonts.Ui, in row, row.Right - SocialRow.StatusWidth(fonts.Ui, status), title,
                entry.Online ? UiPalette.TextPrimary : UiPalette.TextMuted, sub, frame.Pointer);
            SocialRow.DrawStatus(spriteBatch, fonts.Ui, in row, status, entry.Online ? UiPalette.SuccessText : UiPalette.TextMuted);
        }
    }

    private void DrawAdd(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in FriendsLayout layout)
    {
        SocialModalState state = frame.State;
        RectangleF inner = SocialModalLayout.Inner(layout.AddCard);
        SocialControls.Line(spriteBatch, fonts.Ui, GameText.Get("social.friends.add_title"), inner.X, inner.Y, inner.Width, UiPalette.TextPrimary);
        SocialControls.Line(
            spriteBatch, fonts.Ui, GameText.Get("social.friends.add_hint"), inner.X, inner.Y + 22f, inner.Width, UiPalette.TextMuted, UiMetrics.CaptionScale);
        UiTextField.DrawText(spriteBatch, skin, fonts.Ui, layout.AddInput, state.AddFriendInput, GameText.Get("social.friends.add_placeholder"));
        RectangleF add = layout.AddButton;
        UiButton.DrawLabel(
            spriteBatch, fonts.Ui, GameText.Get("social.friends.add_btn"), in add, frame.Pointer.State(in add, state.AddFriendInput.Text.Trim().Length > 0));
    }

    private void DrawChosen(SpriteBatch spriteBatch, GameFontSet fonts, in SocialFrame frame, in FriendsLayout layout)
    {
        SocialPointer pointer = frame.Pointer;
        if (!this.TryGetChosen(frame.Snapshot, frame.State, out FriendEntry chosen))
        {
            SocialControls.Hint(spriteBatch, fonts.Ui, GameText.Get("social.friends.select_hint"), layout.DetailCard);
            return;
        }

        int version = GameText.Current.Version;
        RectangleF inner = SocialModalLayout.Inner(layout.DetailCard);
        string name = _chosenTitle.Get((frame.Social.GetGuildTag(chosen.Name), chosen.Name), static k => k.Tag.Length > 0 ? $"[{k.Tag}] {k.Name}" : k.Name);
        SocialControls.Line(spriteBatch, fonts.Ui, name, inner.X, inner.Y, inner.Width, UiPalette.TextPrimary, UiMetrics.TitleScale);
        string meta = _chosenMeta.Get(
            (chosen.Power, chosen.ClassId, frame.Social.GetPlayerTitle(chosen.Name), version),
            static k => k.Title.Length > 0
                ? $"{SocialTimeFormatter.LevelAndClass(k.Power, k.ClassId)} · {AchievementText.Title(k.Title)}"
                : SocialTimeFormatter.LevelAndClass(k.Power, k.ClassId));
        SocialControls.Line(spriteBatch, fonts.Ui, meta, inner.X, inner.Y + 28f, inner.Width, UiPalette.TextPrimary);
        string activity = chosen.Online
            ? GameText.Get("social.online")
            : _chosenSeen.Get(
                (SocialTimeFormatter.LastOnlineBucket(chosen.LastOnlineUnixSeconds, frame.NowUtc), version),
                static k => GameText.Format("social.last_seen_label", new TextArg("time", SocialTimeFormatter.FormatBucket(k.Bucket))));
        SocialControls.Line(
            spriteBatch, fonts.Ui, activity, inner.X, inner.Y + 50f, inner.Width, chosen.Online ? UiPalette.SuccessText : UiPalette.TextMuted,
            UiMetrics.CaptionScale);

        bool canInvite = CanInviteToGuild(frame.Social, chosen.Name);
        (RectangleF party, RectangleF whisper, RectangleF guild, RectangleF remove) = layout.Actions(canInvite);
        if (chosen.Online)
        {
            UiButton.DrawLabel(spriteBatch, fonts.Ui, GameText.Get("social.action.invite_party"), in party, pointer.State(in party));
        }

        UiButton.DrawLabel(spriteBatch, fonts.Ui, GameText.Get("social.action.whisper"), in whisper, pointer.State(in whisper, chosen.Online));
        if (canInvite)
        {
            UiButton.DrawLabel(spriteBatch, fonts.Ui, GameText.Get("social.action.invite_guild"), in guild, pointer.State(in guild));
        }

        UiButton.DrawLabel(spriteBatch, fonts.Ui, GameText.Get("social.action.remove_friend"), in remove, pointer.State(in remove));
    }

    private bool ClickAction(in SocialFrame frame, in FriendsLayout layout, FriendEntry chosen, Vector2 mouse)
    {
        bool canInvite = CanInviteToGuild(frame.Social, chosen.Name);
        (RectangleF party, RectangleF whisper, RectangleF guild, RectangleF remove) = layout.Actions(canInvite);
        if (chosen.Online && whisper.Contains(mouse))
        {
            frame.Chat.BeginWhisper(chosen.Name);
            frame.State.Close();
        }
        else if (chosen.Online && party.Contains(mouse))
        {
            frame.State.PendingPartyInvite = chosen.Name;
        }
        else if (canInvite && guild.Contains(mouse))
        {
            _ = frame.Social.TryGuild(GuildAction.Invite, chosen.Name);
        }
        else if (remove.Contains(mouse))
        {
            frame.State.OpenConfirm(SocialConfirmKind.RemoveFriend, chosen.Name);
        }
        else
        {
            return false;
        }

        return true;
    }

    private bool TryGetChosen(SocialSnapshot snapshot, SocialModalState state, out FriendEntry friend)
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
}
