// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social;

/// <summary>
/// Full-screen centered 2-column Social hub modal (ADR-060, ADR-066):
/// Friends | Guild (Overview or Directory/BXH &amp; Create) | Invites &amp; Applications | Blocked.
/// Coordinates 3-pass rendering + top-overlay confirmation dialog and forwards input to active tabs.
/// </summary>
internal sealed class SocialModalWidget(SocialModalState state)
{
    private readonly SocialModalState _state = state ?? throw new ArgumentNullException(nameof(state));
    private readonly SocialFriendsTab _friends = new();
    private readonly SocialGuildTab _guild = new();
    private readonly SocialGuildBrowserTab _browser = new();
    private readonly SocialInvitesTab _invites = new();
    private readonly SocialBlockedTab _blocked = new();
    private readonly CachedText _friendsTabText = new();
    private readonly CachedText _invitesTabText = new();
    private readonly CachedText _blockedTabText = new();
    private readonly CachedLabel<string> _guildTabTag = new();
    private readonly List<RectangleF> _controls = new(64);
    private readonly string[] _tabLabelsScratch = new string[4];

    private readonly SocialPointer _pointer = new();

    private NineSliceUiSkin? _skin;
    private long _localBalance;
    private ISocialSession? _social;
    private IChatSession? _chatSession;
    private string _selfName = string.Empty;
    private DateTimeOffset _nowUtc = DateTimeOffset.UtcNow;
    private int _answerOpen = -1;
    private int _answersSeen;
    private ChatLine? _answer;
    private ChatLine? _answerTextFor;
    private int _answerTextVersion;
    private string _answerText = string.Empty;

    /// <summary>
    /// Gets the latest answer the server gave since the window opened, or <see langword="null"/>. An accepted friend
    /// request or guild invite empties the name field it was typed in.
    /// </summary>
    internal ChatLine? ReadAnswer(ChatPanelState chat)
    {
        if (_answerOpen != _state.OpenCount)
        {
            _answerOpen = _state.OpenCount;
            _answersSeen = chat.AnswerCount;
            _answer = null;
        }

        if (_answersSeen != chat.AnswerCount && chat.LatestAnswer is { } latest)
        {
            _answersSeen = chat.AnswerCount;
            _answer = latest;
            SocialTextInput? accepted = latest.NoticeKind == SystemNoticeKind.FriendRequestSent ? _state.AddFriendInput
                : latest.NoticeKind == SystemNoticeKind.GuildInviteSent ? _state.InviteMemberInput
                : null;
            if (accepted is not null && latest.Args.Length > 0 && string.Equals(accepted.Text.Trim(), latest.Args[0], StringComparison.OrdinalIgnoreCase))
            {
                accepted.Clear();
            }
        }

        return _answer;
    }

    public void Update(
        ISocialSession social,
        string selfName,
        float frameDt,
        Vector2? mouseCanvasPos,
        IChatSession? chatSession = null,
        long localBalance = 0L)
    {
        ArgumentNullException.ThrowIfNull(social);
        _ = mouseCanvasPos;
        _ = localBalance;
        _social = social;
        _chatSession = chatSession;
        _selfName = selfName ?? string.Empty;
        _nowUtc = DateTimeOffset.UtcNow;
        _state.Step(frameDt);

        SocialSnapshot snap = social.Snapshot;
        if (!snap.InGuild && _state.DirectoryRefreshPending)
        {
            _state.DirectoryRefreshPending = false;
            _ = social.TryRequestGuildDirectory(_state.DirectorySearchInput.Text, _state.DirectorySort, _state.DirectoryPage);
        }
        else if (snap.InGuild)
        {
            _state.DirectoryRefreshPending = false;
        }
    }

    public bool HandleClick(
        ISocialSession social,
        ChatPanelState chat,
        Vector2 mouseCanvasPos,
        int viewportWidth,
        int viewportHeight,
        IChatSession? chatSession = null,
        long localBalance = 0L)
    {
        ArgumentNullException.ThrowIfNull(social);
        ArgumentNullException.ThrowIfNull(chat);
        _social = social;
        if (chatSession is not null)
        {
            _chatSession = chatSession;
        }

        if (!_state.IsOpen || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        _ = this.ReadAnswer(chat);

        if (_state.HasConfirmDialog)
        {
            return this.HandleConfirmClick(social, mouseCanvasPos, viewportWidth, viewportHeight);
        }

        RectangleF window = SocialModalLayout.WindowRect(viewportWidth, viewportHeight);
        float scale = SocialModalLayout.Scale(viewportWidth, viewportHeight);

        if (!window.Contains(mouseCanvasPos))
        {
            _state.Close();
            return true;
        }

        if (SocialModalLayout.CloseRect(window, scale).Contains(mouseCanvasPos))
        {
            _state.Close();
            return true;
        }

        for (int i = 0; i < 4; i++)
        {
            if (SocialModalLayout.TabRect(window, scale, i).Contains(mouseCanvasPos))
            {
                _state.SelectTab((SocialTab)i);
                return true;
            }
        }

        RectangleF content = SocialModalLayout.ContentRect(window, scale);
        SocialSnapshot snap = social.Snapshot;
        bool handled = _state.ActiveTab switch
        {
            SocialTab.Friends => _friends.HandleClick(social, _state, chat, content, scale, mouseCanvasPos),
            SocialTab.Guild => snap.InGuild
                ? _guild.HandleClick(social, _state, chat, _selfName, content, scale, mouseCanvasPos)
                : _browser.HandleClick(social, _state, localBalance, content, scale, mouseCanvasPos),
            SocialTab.Invites => _invites.HandleClick(social, _chatSession, _state, chat, content, scale, mouseCanvasPos),
            SocialTab.Blocked => _blocked.HandleClick(social, _chatSession, _state, content, scale, mouseCanvasPos),
            _ => false,
        };

        return handled || window.Contains(mouseCanvasPos);
    }

    public bool HandleScroll(int delta, Vector2 mouseCanvasPos, int viewportWidth, int viewportHeight, ChatPanelState chat)
    {
        if (!_state.IsOpen || _social is null || _state.HasConfirmDialog)
        {
            return false;
        }

        RectangleF window = SocialModalLayout.WindowRect(viewportWidth, viewportHeight);
        if (!window.Contains(mouseCanvasPos))
        {
            return false;
        }

        float scale = SocialModalLayout.Scale(viewportWidth, viewportHeight);
        RectangleF content = SocialModalLayout.ContentRect(window, scale);
        SocialSnapshot snap = _social.Snapshot;

        return _state.ActiveTab switch
        {
            SocialTab.Friends => _friends.HandleScroll(_social, _state, content, scale, mouseCanvasPos, delta),
            SocialTab.Guild => snap.InGuild
                ? _guild.HandleScroll(_social, _state, content, scale, mouseCanvasPos, delta)
                : _browser.HandleScroll(_social, _state, content, scale, mouseCanvasPos, delta),
            SocialTab.Invites => _invites.HandleScroll(_social, _state, chat, content, scale, mouseCanvasPos, delta),
            SocialTab.Blocked => _blocked.HandleScroll(_social, _state, content, scale, mouseCanvasPos, delta),
            _ => true,
        };
    }

    public bool HandleEnterPressed(ISocialSession social, long localBalance)
    {
        if (!_state.IsOpen)
        {
            return false;
        }

        if (_state.HasConfirmDialog)
        {
            // Enter never confirms what destroys: that takes the button focused, which arrives as a click.
            if (SocialConfirmDialog.ConfirmKind(_state.ConfirmKind) == UiButtonKind.Danger)
            {
                return true;
            }

            this.ExecuteConfirmedAction(social);
            return true;
        }

        SocialTextInput? focused = _state.FocusedInput;
        if (focused is null)
        {
            return false;
        }

        if (ReferenceEquals(focused, _state.AddFriendInput))
        {
            _friends.SubmitAddFriend(social, _state);
            return true;
        }

        if (ReferenceEquals(focused, _state.InviteMemberInput))
        {
            _guild.SubmitInvite(social, _state);
            return true;
        }

        if (ReferenceEquals(focused, _state.NoticeInput))
        {
            _guild.SaveNotice(social, _state);
            return true;
        }

        if (ReferenceEquals(focused, _state.DirectorySearchInput))
        {
            _state.DirectoryPage = 0;
            _state.DirectoryRefreshPending = true;
            return true;
        }

        if (ReferenceEquals(focused, _state.CreateNameInput) || ReferenceEquals(focused, _state.CreateTagInput))
        {
            _browser.SubmitCreateGuild(social, _state, localBalance);
            return true;
        }

        return false;
    }

    public bool HandleEscapePressed()
    {
        if (_state.HasConfirmDialog)
        {
            _state.CloseConfirm();
            return true;
        }

        if (_state.FocusedInput is not null)
        {
            _state.BlurAllInputs();
            if (_state.IsEditingNotice)
            {
                _state.IsEditingNotice = false;
            }

            return true;
        }

        return false;
    }

    /// <summary>Gets the buttons and rows the last frame drew, in canvas units.</summary>
    internal IReadOnlyList<RectangleF> Controls => _controls;

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        int viewportWidth,
        int viewportHeight,
        Vector2? mousePos,
        ChatPanelState chat,
        long localBalance = 0L,
        bool pointerDown = false)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0 || _social is not { } social)
        {
            return;
        }

        Vector2? effectiveMouse = _state.HasConfirmDialog ? null : mousePos;
        RectangleF window = SocialModalLayout.WindowRect(viewportWidth, viewportHeight);
        float scale = SocialModalLayout.Scale(viewportWidth, viewportHeight);
        _controls.Clear();
        skin.ControlSink = _controls;
        _skin = skin;
        _localBalance = localBalance;
        _pointer.Mouse = effectiveMouse;
        _pointer.Down = pointerDown;

        RectangleF closeRect = SocialModalLayout.CloseRect(window, scale);
        UiWindowFrame.Draw(spriteBatch, skin, in window, _pointer.State(in closeRect), scale);
        _controls.Add(closeRect);

        for (int i = 0; i < 4; i++)
        {
            RectangleF tabRect = SocialModalLayout.TabRect(window, scale, i);
            SocialSkinPrimitives.DrawButton(spriteBatch, skin, tabRect, UiButtonKind.Secondary, _pointer.State(in tabRect), selected: (int)_state.ActiveTab == i);
        }

        RectangleF content = SocialModalLayout.ContentRect(window, scale);
        SocialSnapshot snap = social.Snapshot;
        switch (_state.ActiveTab)
        {
            case SocialTab.Friends:
                _friends.DrawSkin(spriteBatch, skin, social, _state, content, scale, _pointer);
                break;
            case SocialTab.Guild:
                if (snap.InGuild)
                {
                    _guild.DrawSkin(spriteBatch, skin, social, _state, _selfName, content, scale, _pointer);
                }
                else
                {
                    _browser.DrawSkin(spriteBatch, skin, social, _state, localBalance, content, scale, _pointer);
                }

                break;
            case SocialTab.Invites:
                _invites.DrawSkin(spriteBatch, skin, social, _state, chat, content, scale, _pointer);
                break;
            case SocialTab.Blocked:
                _blocked.DrawSkin(spriteBatch, skin, social, _state, content, scale, _pointer);
                break;
            default:
                break;
        }

        skin.ControlSink = null;
    }

    public void DrawGeometry(
        GeometryBatch batch,
        GameFontSet fonts,
        int viewportWidth,
        int viewportHeight,
        ChatPanelState chat)
    {
        if (_social is null)
        {
            return;
        }

        RectangleF window = SocialModalLayout.WindowRect(viewportWidth, viewportHeight);
        float scale = SocialModalLayout.Scale(viewportWidth, viewportHeight);

        UiWindowFrame.DrawCloseGlyph(batch, in window, scale);

        RectangleF content = SocialModalLayout.ContentRect(window, scale);
        SocialSnapshot snap = _social.Snapshot;
        switch (_state.ActiveTab)
        {
            case SocialTab.Friends:
                _friends.DrawGeometry(batch, _social, _state, fonts, content, scale);
                break;
            case SocialTab.Guild:
                if (snap.InGuild)
                {
                    _guild.DrawGeometry(batch, _social, _state, fonts, content, scale);
                }
                else
                {
                    _browser.DrawGeometry(batch, _social, _state, fonts, _localBalance, content, scale);
                }

                break;
            case SocialTab.Invites:
                _invites.DrawGeometry(batch, _social, _state, chat, content, scale);
                break;
            case SocialTab.Blocked:
                _blocked.DrawGeometry(batch, _social, _state, content, scale);
                break;
            default:
                break;
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        int viewportWidth,
        int viewportHeight,
        ChatPanelState chat,
        long localBalance = 0L)
    {
        if (_social is null)
        {
            return;
        }

        RectangleF window = SocialModalLayout.WindowRect(viewportWidth, viewportHeight);
        float scale = SocialModalLayout.Scale(viewportWidth, viewportHeight);
        SocialSnapshot snap = _social.Snapshot;

        _pointer.ClearTooltip();
        RectangleF titleRect = SocialModalLayout.TitleRect(window, scale);
        string title = GameText.Get("social.modal.title");
        UiWindowFrame.DrawTitle(spriteBatch, fonts.Ui, title, titleRect.X, window.Y, titleRect.Width, scale);
        this.DrawAnswer(spriteBatch, fonts.Ui, chat, title, in titleRect, window.Y, scale);

        int inviteCount = _invites.CountPendingBadges(snap, chat);
        _tabLabelsScratch[0] = snap.Friends.Count > 0
            ? _friendsTabText.Format("social.tab.friends_count", new TextArg("online", snap.FriendsOnline), new TextArg("total", snap.Friends.Count))
            : GameText.Get("social.tab.friends");
        _tabLabelsScratch[1] = snap.InGuild
            ? _guildTabTag.Get(snap.GuildTag, static tag => $"[{tag}]")
            : GameText.Get("social.tab.guild_browser");
        _tabLabelsScratch[2] = inviteCount > 0
            ? _invitesTabText.Format("social.tab.invites_count", new TextArg("count", inviteCount))
            : GameText.Get("social.tab.invites");
        _tabLabelsScratch[3] = snap.BlockedPlayersOrEmpty.Count > 0
            ? _blockedTabText.Format("social.tab.blocked_count", new TextArg("count", snap.BlockedPlayersOrEmpty.Count))
            : GameText.Get("social.tab.blocked");

        for (int i = 0; i < 4; i++)
        {
            RectangleF tr = SocialModalLayout.TabRect(window, scale, i);
            UiButton.DrawLabel(spriteBatch, fonts.Ui, _tabLabelsScratch[i], in tr, _pointer.State(in tr));
        }

        RectangleF content = SocialModalLayout.ContentRect(window, scale);
        switch (_state.ActiveTab)
        {
            case SocialTab.Friends:
                _friends.DrawText(spriteBatch, fonts, _social, _state, content, scale, _nowUtc, _pointer);
                break;
            case SocialTab.Guild:
                if (snap.InGuild)
                {
                    _guild.DrawText(spriteBatch, fonts, _social, _state, _selfName, content, scale, _nowUtc, _pointer);
                }
                else
                {
                    _browser.DrawText(spriteBatch, fonts, _social, _state, localBalance, content, scale, _pointer);
                }

                break;
            case SocialTab.Invites:
                _invites.DrawText(spriteBatch, fonts, _social, _state, chat, content, scale, _nowUtc, _pointer);
                break;
            case SocialTab.Blocked:
                _blocked.DrawText(spriteBatch, fonts, _social, _state, content, scale, _pointer);
                break;
            default:
                break;
        }

        this.DrawTooltip(spriteBatch, fonts.Ui, in window, viewportWidth, viewportHeight);
    }

    // The answer sits beside the title: what was done in the window is told in it.
    private void DrawAnswer(SpriteBatch spriteBatch, BitmapFont font, ChatPanelState chat, string title, in RectangleF titleRect, float windowTop, float scale)
    {
        if (this.ReadAnswer(chat) is not { } answer)
        {
            return;
        }

        if (!ReferenceEquals(_answerTextFor, answer) || _answerTextVersion != GameText.Current.Version)
        {
            _answerTextFor = answer;
            _answerTextVersion = GameText.Current.Version;
            _answerText = ChatLineFormatter.Format(answer, out _, out _);
        }

        float x = titleRect.X + font.MeasureString(title, TextLayoutOptions.Default, UiMetrics.TitleScale).Width + MathF.Round(16f * scale);
        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, _answerText.AsSpan(), new Vector2(MathF.Floor(x), windowTop + MathF.Round(13f * scale)), titleRect.Right - x, ChatLineFormatter.ColorOf(answer), UiPalette.TextOutline, UiMetrics.BodyScale);
    }

    private void DrawTooltip(SpriteBatch spriteBatch, BitmapFont font, in RectangleF window, int viewportWidth, int viewportHeight)
    {
        if (_skin is not { } skin || _pointer.Tooltip is not { } text)
        {
            return;
        }

        TextLayoutOptions wrap = new(280f, wordWrap: true);
        TextMeasureOutcome measured = font.MeasureString(text.AsSpan(), wrap, UiMetrics.BodyScale);
        Vector2 size = new(MathF.Ceiling(measured.Width) + 16f, MathF.Ceiling(measured.Height) + 12f);
        RectangleF anchor = _pointer.Anchor;
        RectangleF box = TooltipPlacement.Place(size, in anchor, in window, viewportWidth, viewportHeight);
        skin.DrawFill(spriteBatch, in box, UiPalette.GlassWindow);
        skin.DrawOutline(spriteBatch, in box, UiPalette.Hairline);
        spriteBatch.DrawOutlinedString(font, text.AsSpan(), new Vector2(box.X + 8f, box.Y + 6f), in wrap, UiPalette.TextPrimary, UiPalette.TextOutline, 1, UiMetrics.BodyScale);
    }

    public void DrawTopOverlayGeometry(GeometryBatch batch, int viewportWidth, int viewportHeight, Vector2? mousePos, bool pointerDown = false) =>
        SocialConfirmDialog.DrawTopOverlayGeometry(batch, _state, viewportWidth, viewportHeight, mousePos, pointerDown);

    public void DrawTopOverlayText(SpriteBatch spriteBatch, GameFontSet fonts, int viewportWidth, int viewportHeight, Vector2? mousePos = null, bool pointerDown = false) =>
        SocialConfirmDialog.DrawTopOverlayText(spriteBatch, fonts, _state, viewportWidth, viewportHeight, mousePos, pointerDown);

    private bool HandleConfirmClick(ISocialSession social, Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        SocialConfirmDialog.ComputeRects(viewportWidth, viewportHeight, out _, out RectangleF boxRect, out RectangleF confirmRect, out RectangleF cancelRect);
        if (confirmRect.Contains(mouse))
        {
            this.ExecuteConfirmedAction(social);
            return true;
        }

        if (cancelRect.Contains(mouse) || !boxRect.Contains(mouse))
        {
            _state.CloseConfirm();
            return true;
        }

        return true;
    }

    private void ExecuteConfirmedAction(ISocialSession social)
    {
        SocialConfirmKind kind = _state.ConfirmKind;
        string target = _state.ConfirmTarget;
        _state.CloseConfirm();
        switch (kind)
        {
            case SocialConfirmKind.RemoveFriend:
                _ = social.TryFriend(FriendAction.Remove, target);
                break;
            case SocialConfirmKind.KickMember:
                _ = social.TryGuild(GuildAction.Kick, target);
                break;
            case SocialConfirmKind.TransferLeader:
                _ = social.TryGuild(GuildAction.TransferLeader, target);
                break;
            case SocialConfirmKind.LeaveGuild:
                _ = social.TryGuild(GuildAction.Leave, string.Empty);
                break;
            case SocialConfirmKind.DisbandGuild:
                _ = social.TryGuild(GuildAction.Disband, string.Empty);
                break;
            case SocialConfirmKind.None:
            default:
                break;
        }
    }

    // ── Shared / test-verified helpers preserved cleanly ─────────────────────

    internal static int MemberMenu(in GuildMemberEntry member, SocialSnapshot snapshot, string selfName, Span<SocialMenuAction> output)
    {
        if (string.Equals(member.Name, selfName, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        int count = 0;
        if (member.Online)
        {
            output[count++] = SocialMenuAction.Whisper;
        }

        GuildRank actor = snapshot.MyRank;
        if (actor == GuildRank.Leader && member.Rank == GuildRank.Member)
        {
            output[count++] = SocialMenuAction.Promote;
        }

        if (actor == GuildRank.Leader && member.Rank == GuildRank.Officer)
        {
            output[count++] = SocialMenuAction.Demote;
        }

        if (actor == GuildRank.Leader)
        {
            output[count++] = SocialMenuAction.MakeLeader;
        }

        if (actor >= GuildRank.Officer && member.Rank >= GuildRank.Member && actor > member.Rank)
        {
            output[count++] = SocialMenuAction.Kick;
        }

        return count;
    }

    internal static int FriendMenu(in FriendEntry friend, SocialSnapshot snapshot, Span<SocialMenuAction> output)
    {
        int count = 0;
        if (friend.Online)
        {
            output[count++] = SocialMenuAction.Whisper;
            if (snapshot.InGuild && snapshot.MyRank >= GuildRank.Officer && !IsGuildMember(snapshot, friend.Name))
            {
                output[count++] = SocialMenuAction.InviteToGuild;
            }
        }

        output[count++] = SocialMenuAction.RemoveFriend;
        return count;
    }

    private static bool IsGuildMember(SocialSnapshot snapshot, string name)
    {
        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            if (string.Equals(snapshot.Members[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    internal static string CreateLabel(uint gold) => gold > 0U
        ? GameText.Format("social.guild.create_cost", new TextArg("gold", gold.ToString("N0", CultureInfo.InvariantCulture)))
        : GameText.Get("social.guild.create");

    internal static string EmptyStateKey(SocialTab tab) => tab switch
    {
        SocialTab.Friends => "social.empty.friends",
        SocialTab.Guild => "social.empty.guild",
        SocialTab.Invites => "social.empty.invites",
        SocialTab.Blocked => "social.empty.blocked",
        _ => "social.empty.friends",
    };
}
