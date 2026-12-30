// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social;

/// <summary>
/// The social window (ADR-060, ADR-066): its frame, tabs, answer line, question and tooltip. What stands under a tab is
/// the tab's page.
/// </summary>
internal sealed class SocialModalWidget(SocialModalState state)
{
    private readonly SocialModalState _state = state ?? throw new ArgumentNullException(nameof(state));
    private readonly UiTabStrip _tabs = new();
    private readonly UiConfirmDialog _dialog = new();
    private readonly SocialConfirm _confirm = new();
    private readonly CachedText _invitesTabText = new();
    private readonly CachedText _blockedTabText = new();
    private readonly CachedLabel<(string Tag, int Version)> _guildTabText = new();
    private readonly List<RectangleF> _controls = new(64);
    private readonly SocialPointer _pointer = new();

    private NineSliceUiSkin? _skin;
    private ISocialSession? _social;
    private IChatSession? _chatSession;
    private string _selfName = string.Empty;
    private DateTimeOffset _nowUtc = DateTimeOffset.UtcNow;
    private long _balance;
    private float _time;
    private int _shownOpen = -1;
    private SocialTab _shownTab;
    private int _answerOpen = -1;
    private int _answersSeen;
    private ChatLine? _answer;
    private ChatLine? _answerTextFor;
    private int _answerTextVersion;
    private string _answerText = string.Empty;

    public SocialFriendsTab Friends { get; } = new();

    public SocialGuildTab Guild { get; } = new();

    public SocialGuildBrowserTab Browser { get; } = new();

    public SocialInvitesTab Invites { get; } = new();

    public SocialBlockedTab Blocked { get; } = new();

    /// <summary>Gets the buttons and rows the last frame drew, in canvas units.</summary>
    public IReadOnlyList<RectangleF> Controls => _controls;

    /// <summary>Gets the question the window asks before it destroys or hands over something.</summary>
    public UiConfirmDialog Dialog => _dialog;

    /// <summary>
    /// Gets the latest answer the server gave since the window opened, or <see langword="null"/>. An accepted friend
    /// request or guild invite empties the name field it was typed in.
    /// </summary>
    public ChatLine? ReadAnswer(ChatPanelState chat)
    {
        if (_answerOpen != _state.OpenCount)
        {
            _answerOpen = _state.OpenCount;
            _answersSeen = chat.Answers.Count;
            _answer = null;
        }

        if (_answersSeen != chat.Answers.Count && chat.Answers.Latest is { } latest)
        {
            _answersSeen = chat.Answers.Count;
            _answer = latest;
            TextFieldBuffer? accepted = latest.NoticeKind == SystemNoticeKind.FriendRequestSent ? _state.AddFriendInput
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
        ChatPanelState chat,
        string selfName,
        float frameDt,
        IChatSession? chatSession = null,
        long balance = 0L)
    {
        ArgumentNullException.ThrowIfNull(social);
        _social = social;
        _chatSession = chatSession;
        _selfName = selfName ?? string.Empty;
        _balance = balance;
        _nowUtc = DateTimeOffset.UtcNow;
        _time += frameDt;
        _state.Step(frameDt);
        if (_state.IsOpen)
        {
            this.Sync();
            this.Page(social.Snapshot).Observe(this.Frame(social, chat));
        }

        if (!social.Snapshot.InGuild && _state.DirectoryRefreshPending)
        {
            _state.DirectoryRefreshPending = false;
            _ = social.TryRequestGuildDirectory(_state.DirectorySearchInput.Text, _state.DirectorySort, _state.DirectoryPage);
        }
        else if (social.Snapshot.InGuild)
        {
            _state.DirectoryRefreshPending = false;
        }
    }

    public bool HandleClick(
        ISocialSession social,
        ChatPanelState chat,
        Vector2 mouse,
        int viewportWidth,
        int viewportHeight,
        IChatSession? chatSession = null,
        long balance = 0L)
    {
        ArgumentNullException.ThrowIfNull(social);
        ArgumentNullException.ThrowIfNull(chat);
        _social = social;
        _chatSession = chatSession ?? _chatSession;
        _balance = balance;
        if (!_state.IsOpen || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        _ = this.ReadAnswer(chat);
        this.Sync();
        if (_state.HasConfirmDialog)
        {
            this.HandleConfirmClick(social, mouse, viewportWidth, viewportHeight);
            return true;
        }

        RectangleF window = SocialModalLayout.WindowRect(viewportWidth, viewportHeight);
        if (!window.Contains(mouse) || SocialModalLayout.CloseRect(in window).Contains(mouse))
        {
            _state.Dismiss();
            return true;
        }

        int tab = UiTabStrip.HitTest(SocialModalLayout.TabStrip(in window), SocialModalLayout.TabCount, mouse);
        if (tab >= 0)
        {
            _state.SelectTab((SocialTab)tab);
            this.Sync();
            return true;
        }

        RectangleF content = SocialModalLayout.ContentRect(in window);
        _ = this.Page(social.Snapshot).Click(this.Frame(social, chat), in content, mouse);
        return true;
    }

    /// <summary>Follows the held pointer, which moves the thumb of a scroll bar.</summary>
    public void HandleDrag(ISocialSession social, ChatPanelState chat, Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        if (!_state.IsOpen || _state.HasConfirmDialog)
        {
            return;
        }

        _social = social;
        RectangleF content = SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(viewportWidth, viewportHeight));
        this.Page(social.Snapshot).Drag(this.Frame(social, chat), in content, mouse);
    }

    public bool HandleScroll(int notches, Vector2 mouse, int viewportWidth, int viewportHeight, ChatPanelState chat)
    {
        if (!_state.IsOpen || _social is not { } social || _state.HasConfirmDialog)
        {
            return false;
        }

        RectangleF window = SocialModalLayout.WindowRect(viewportWidth, viewportHeight);
        if (!window.Contains(mouse))
        {
            return false;
        }

        this.Sync();
        RectangleF content = SocialModalLayout.ContentRect(in window);
        return this.Page(social.Snapshot).Wheel(this.Frame(social, chat), in content, mouse, notches);
    }

    public bool HandleEnterPressed(ISocialSession social, long balance)
    {
        if (!_state.IsOpen)
        {
            return false;
        }

        if (_state.HasConfirmDialog)
        {
            // Enter never confirms what destroys: that takes the button focused, which arrives as a click.
            if (SocialConfirm.ConfirmKind(_state.ConfirmKind) != UiButtonKind.Danger)
            {
                this.Confirm(social);
            }

            return true;
        }

        TextFieldBuffer? focused = _state.FocusedInput;
        if (focused is null)
        {
            return false;
        }

        if (ReferenceEquals(focused, _state.AddFriendInput))
        {
            this.Friends.SubmitAddFriend(social, _state);
        }
        else if (ReferenceEquals(focused, _state.InviteMemberInput))
        {
            this.Guild.Invite.Submit(social, _state);
        }
        else if (ReferenceEquals(focused, _state.NoticeInput))
        {
            this.Guild.Notice.Save(social, _state);
        }
        else if (ReferenceEquals(focused, _state.DirectorySearchInput))
        {
            _state.DirectoryPage = 0;
            _state.DirectoryRefreshPending = true;
        }
        else if (ReferenceEquals(focused, _state.CreateNameInput) || ReferenceEquals(focused, _state.CreateTagInput))
        {
            this.Browser.Create.Submit(social, _state, balance);
        }
        else
        {
            return false;
        }

        return true;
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
            _state.IsEditingNotice = false;
            return true;
        }

        return false;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        ChatPanelState chat,
        long balance = 0L,
        bool pointerDown = false,
        bool reduceMotion = false)
    {
        if (viewportWidth <= 0 || viewportHeight <= 0 || _social is not { } social)
        {
            return;
        }

        this.Sync();
        _skin = skin;
        _balance = balance;
        _pointer.Mouse = _state.HasConfirmDialog ? null : mouse;
        _pointer.Down = pointerDown;
        _dialog.Update(
            _state.HasConfirmDialog,
            _state.HasConfirmDialog ? _confirm.Content(_state.ConfirmKind, _state.ConfirmTarget) : default,
            _time,
            reduceMotion);

        RectangleF window = SocialModalLayout.WindowRect(viewportWidth, viewportHeight);
        _controls.Clear();
        skin.Requests.ControlSink = _controls;
        RectangleF close = SocialModalLayout.CloseRect(in window);
        UiWindowFrame.Draw(spriteBatch, skin, in window, _pointer.State(in close), 1f);
        _controls.Add(close);

        _tabs.Draw(spriteBatch, skin, SocialModalLayout.TabStrip(in window), SocialModalLayout.TabCount, (int)_state.ActiveTab, _time, reduceMotion);
        for (int i = 0; i < SocialModalLayout.TabCount; i++)
        {
            _controls.Add(SocialModalLayout.TabRect(in window, (SocialTab)i));
        }

        RectangleF content = SocialModalLayout.ContentRect(in window);
        this.Page(social.Snapshot).DrawSkin(spriteBatch, skin, this.Frame(social, chat), in content);
        skin.Requests.ControlSink = null;
    }

    public void DrawGeometry(GeometryBatch batch, int viewportWidth, int viewportHeight, ChatPanelState chat)
    {
        if (_social is not { } social)
        {
            return;
        }

        RectangleF window = SocialModalLayout.WindowRect(viewportWidth, viewportHeight);
        UiWindowFrame.DrawCloseGlyph(batch, in window, 1f);
        RectangleF content = SocialModalLayout.ContentRect(in window);
        this.Page(social.Snapshot).DrawGeometry(batch, this.Frame(social, chat), in content);
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, int viewportWidth, int viewportHeight, ChatPanelState chat)
    {
        if (_social is not { } social)
        {
            return;
        }

        RectangleF window = SocialModalLayout.WindowRect(viewportWidth, viewportHeight);
        SocialSnapshot snapshot = social.Snapshot;

        _pointer.ClearTooltip();
        RectangleF titleRect = SocialModalLayout.TitleRect(in window);
        string title = GameText.Get("social.modal.title");
        UiWindowFrame.DrawTitle(spriteBatch, fonts.Ui, title, titleRect.X, window.Y, titleRect.Width, 1f);
        this.DrawAnswer(spriteBatch, fonts.Ui, chat, title, in titleRect);
        this.DrawTabLabels(spriteBatch, fonts.Ui, in window, snapshot, this.Invites.CountPendingBadges(snapshot, chat));

        RectangleF content = SocialModalLayout.ContentRect(in window);
        this.Page(snapshot).DrawText(spriteBatch, skin, fonts, this.Frame(social, chat), in content);

        if (_skin is { } tipSkin && _pointer.Tooltip is { } text)
        {
            RectangleF anchor = _pointer.Anchor;
            TextTip.Draw(spriteBatch, tipSkin, fonts.Ui, text, in anchor, viewportWidth, viewportHeight);
        }
    }

    // A new opening or another tab starts its lists at the top.
    private void Sync()
    {
        if (_shownOpen == _state.OpenCount && _shownTab == _state.ActiveTab)
        {
            return;
        }

        _shownOpen = _state.OpenCount;
        _shownTab = _state.ActiveTab;
        this.Friends.Reset();
        this.Guild.Reset();
        this.Browser.Reset();
        this.Invites.Reset();
        this.Blocked.Reset();
    }

    private ISocialPage Page(SocialSnapshot snapshot) => _state.ActiveTab switch
    {
        SocialTab.Guild => snapshot.InGuild ? this.Guild : this.Browser,
        SocialTab.Invites => this.Invites,
        SocialTab.Blocked => this.Blocked,
        SocialTab.Friends or _ => this.Friends,
    };

    private SocialFrame Frame(ISocialSession social, ChatPanelState chat) =>
        new(social, _state, chat, _pointer, _chatSession, _selfName, _balance, _nowUtc, _time);

    private void DrawTabLabels(SpriteBatch spriteBatch, BitmapFont font, in RectangleF window, SocialSnapshot snapshot, int invites)
    {
        RectangleF strip = SocialModalLayout.TabStrip(in window);
        int active = (int)_state.ActiveTab;
        Label(spriteBatch, font, GameText.Get("social.tab.friends"), in strip, SocialTab.Friends, active);
        string guild = snapshot.InGuild
            ? _guildTabText.Get((snapshot.GuildTag, GameText.Current.Version), static k => GameText.Format("social.tab.guild_tag", new TextArg("tag", k.Tag)))
            : GameText.Get("social.tab.guild_browser");
        Label(spriteBatch, font, guild, in strip, SocialTab.Guild, active);
        string invitesLabel = invites > 0
            ? _invitesTabText.Format("social.tab.invites_count", new TextArg("count", invites))
            : GameText.Get("social.tab.invites");
        Label(spriteBatch, font, invitesLabel, in strip, SocialTab.Invites, active);
        int blocked = snapshot.BlockedPlayersOrEmpty.Count;
        string blockedLabel = blocked > 0
            ? _blockedTabText.Format("social.tab.blocked_count", new TextArg("count", blocked))
            : GameText.Get("social.tab.blocked");
        Label(spriteBatch, font, blockedLabel, in strip, SocialTab.Blocked, active);
    }

    private static void Label(SpriteBatch spriteBatch, BitmapFont font, string label, in RectangleF strip, SocialTab tab, int active) =>
        UiTabStrip.DrawText(spriteBatch, font, label, strip, (int)tab, SocialModalLayout.TabCount, (int)tab == active);

    // The answer sits beside the title: what was done in the window is told in it.
    private void DrawAnswer(SpriteBatch spriteBatch, BitmapFont font, ChatPanelState chat, string title, in RectangleF titleRect)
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

        float x = titleRect.X + font.MeasureString(title, TextLayoutOptions.Default, UiMetrics.TitleScale).Width + UiMetrics.Space4;
        UiText.DrawTruncatedOutlinedString(
            spriteBatch, font, _answerText.AsSpan(), new Vector2(MathF.Floor(x), titleRect.Y + 7f), titleRect.Right - x,
            ChatLineFormatter.ColorOf(answer), UiPalette.TextOutline, UiMetrics.BodyScale);
    }

    private void HandleConfirmClick(ISocialSession social, Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        UiDialogPart part = _dialog.Layout(viewportWidth, viewportHeight).HitTest(mouse);
        if (part == UiDialogPart.Confirm)
        {
            this.Confirm(social);
        }
        else if (part is UiDialogPart.Cancel or UiDialogPart.Outside)
        {
            _state.CloseConfirm();
        }
    }

    private void Confirm(ISocialSession social)
    {
        SocialConfirmKind kind = _state.ConfirmKind;
        string target = _state.ConfirmTarget;
        _state.CloseConfirm();
        SocialConfirm.Send(social, kind, target);
    }
}
