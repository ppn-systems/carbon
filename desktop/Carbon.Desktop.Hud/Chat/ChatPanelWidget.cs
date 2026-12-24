// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Desktop.Hud.Chat.Autocomplete;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>
/// The chat panel (ADR-058): bottom-left, always on screen, a translucent background that fades after
/// <see cref="ChatPanelState.IdleFadeSeconds"/> idle and returns on hover, a new line or Enter; tabs with unread counts;
/// channel colours; long lines wrapped inside the panel; a clickable sender name opening a context menu; Accept/Decline
/// on offers. Wrapped rows are rebuilt only when the log, tab, width, font or language change, so a steady frame draws
/// without allocating.
/// </summary>
internal sealed class ChatPanelWidget
{
    internal const float TextScale = 0.9f;
    private const float TabScale = 0.8f;
    private const float BadgeHeight = 12f;
    private const float MenuWidth = 132f;
    private const float MenuItemHeight = 24f;
    private const float OfferButtonWidth = 76f;
    private const float OfferButtonGap = 6f;
    private const int WheelRows = 3;
    private const float FeeIconSize = 14f;
    private const float FeeBadgeWidth = 34f;
    private const float CollapsedAlpha = 0.7f;

    private static readonly ColorRgba s_panelFill = new(10, 14, 22, 182);
    private static readonly ColorRgba s_panelBorder = new(74, 88, 114, 155);
    private static readonly ColorRgba s_tabActiveFill = new(28, 36, 52, 215);
    private static readonly ColorRgba s_tabHoverFill = new(255, 255, 255, 20);
    private static readonly ColorRgba s_divider = new(96, 112, 138, 110);
    private static readonly ColorRgba s_idleInputFill = new(8, 11, 18, 150);
    private static readonly ColorRgba s_menuHover = new(218, 174, 86, 46);
    private static readonly ColorRgba s_scrollTrack = new(255, 255, 255, 22);
    private static readonly ColorRgba s_scrollThumb = new(218, 174, 86, 190);
    private static readonly ColorRgba s_blockDanger = new(252, 165, 165, 255);

    private readonly ChatPanelState _state;
    private readonly List<ChatRow> _rows = new(256);
    private readonly List<(int Start, int Length)> _wrap = new(8);
    private readonly List<ChatLine> _incoming = new(32);
    private readonly ChatTextMeasure _measure;
    private readonly CachedText _whisperInputLabel = new();
    private readonly ChatAutocompleteController _autocomplete = new();
    private Vector2? _hoverMouse;
    private BitmapFont? _measureFont;
    private long _builtVersion = -1;
    private ChatTab _builtTab;
    private float _builtWidth;
    private BitmapFont? _builtFont;
    private int _builtRevision = -1;
    private ILocalizer? _builtLocalizer;
    private float _rowHeight = 14f;
    private float _blink;

    /// <summary>Initializes a new instance of the <see cref="ChatPanelWidget"/> class.</summary>
    /// <param name="state">The panel state.</param>
    internal ChatPanelWidget(ChatPanelState state)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _measure = this.Measure;
    }

    /// <summary>Gets the drawn rows (tests).</summary>
    internal IReadOnlyList<ChatRow> Rows => _rows;

    /// <summary>Gets whether the player-action context menu or slash-command autocomplete popup is open.</summary>
    internal bool HasOverlay => _state.IsMenuOpen || _autocomplete.IsActive(_state);

    /// <summary>Drains the lines the server pushed and advances the idle fade.</summary>
    /// <param name="session">Chat session.</param>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="mouse">Mouse on the canvas, if any.</param>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <param name="viewportHeight">Canvas height.</param>
    /// <param name="world">Optional live world read model for player and catalog command completions.</param>
    /// <param name="social">Optional social session for online friend/guild player command completions.</param>
    internal void Update(
        IChatSession session,
        float dt,
        Vector2? mouse,
        int viewportWidth,
        int viewportHeight,
        IWorldReadModel? world = null,
        ISocialSession? social = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        _state.WorldFee = session.WorldFeeDiamonds;
        _autocomplete.SyncSessionCommands(session.AvailableCommands);
        _autocomplete.SyncCompletionSources(world, social);
        _incoming.Clear();
        session.DrainIncoming(_incoming);
        for (int i = 0; i < _incoming.Count; i++)
        {
            ChatLine incoming = _incoming[i];
            if (incoming.SenderName.Length > 0 && !incoming.SenderName.StartsWith('['))
            {
                _autocomplete.RecordKnownPlayer(incoming.SenderName);
            }

            _state.Add(incoming);
        }

        _incoming.Clear();
        _hoverMouse = mouse;
        bool hovered = mouse is Vector2 m && ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight, _state.IsCollapsed).Contains(m);
        _state.Step(dt, hovered);
        _blink += dt;

        _autocomplete.RefreshIfNeeded(_state);
    }

    /// <summary>Processes Up/Down history &amp; autocomplete selection plus Tab/Shift+Tab completion while typing (ADR-065).</summary>
    internal void HandleTypingKeys(IChatSession session, bool upPressed, bool downPressed, bool tabPressed, bool shiftHeld)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!_state.IsTyping || (!upPressed && !downPressed && !tabPressed))
        {
            return;
        }

        _autocomplete.SyncSessionCommands(session.AvailableCommands);
        if (_autocomplete.TryHandleTypingKeys(_state, upPressed, downPressed, tabPressed, shiftHeld))
        {
            return;
        }

        if (upPressed && _state.History.TryStepPrevious(_state.Input, out string previous))
        {
            _state.SetInput(previous);
            _autocomplete.RefreshIfNeeded(_state);
        }
        else if (downPressed && _state.History.TryStepNext(out string next))
        {
            _state.SetInput(next);
            _autocomplete.RefreshIfNeeded(_state);
        }
    }

    /// <summary>Sends or runs the typed line and stops typing (a channel switch keeps the input open).</summary>
    /// <param name="session">Chat session.</param>
    /// <param name="diamonds">The player's diamond balance (a World line they cannot pay stays in the input and flashes the fee).</param>
    /// <param name="social">Friends and guilds, for <c>/friend</c>, <c>/gcreate</c> and the other social commands (ADR-060).</param>
    /// <param name="duel">Challenges the named player, for <c>/duel</c> (ADR-084).</param>
    /// <param name="war">Challenges the guild with the tag, for <c>/war</c> (ADR-097).</param>
    /// <param name="party">Sends a party request, for <c>/invite</c> and the other party commands (ADR-101).</param>
    internal void Submit(IChatSession session, long diamonds = long.MaxValue, ISocialSession? social = null, Action<string>? duel = null, Action<string>? war = null, Action<PartyAction, string>? party = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        string typed = _state.TakeInput();
        ChatCommand command = ChatCommand.Parse(typed, _state.InputChannel, _state.WhisperTarget, _state.TypingReplyTarget);
        if (command.Kind == ChatCommandKind.Send && command.Channel == ChatChannel.World && _state.WorldFee > 0 && diamonds < _state.WorldFee)
        {
            // The server checks again; this keeps the text so nothing typed is lost.
            this.UseChannel(command);
            _state.LeaveWhisperTabFor(command.Channel);
            _state.RestoreInput(typed);
            _state.FlashFeeRefusal();
            return;
        }

        // A plain line on a whisper with nobody to send it to stays in the input, whose label says how to name someone.
        if (command.Kind == ChatCommandKind.Invalid && command.Channel == ChatChannel.Whisper && command.Text.Length > 0 && !command.Text.StartsWith('/'))
        {
            _state.RestoreInput(typed);
            return;
        }

        _state.ScrollRows = 0;
        // A whisper is recalled with its command, so the up key cannot put its words on another channel or person.
        _state.History.Record(command.Kind == ChatCommandKind.Send && command.Channel == ChatChannel.Whisper
            ? $"/w {command.TargetName} {command.Text}"
            : typed);
        switch (command.Kind)
        {
            case ChatCommandKind.Send:
                this.UseChannel(command);
                _ = session.TrySend(command.Channel, command.TargetName, command.Text);

                break;
            case ChatCommandKind.ServerCommand:
                _ = session.TrySendCommand(command.Text);
                break;
            case ChatCommandKind.SwitchChannel:
                this.UseChannel(command);
                _state.LeaveWhisperTabFor(command.Channel);
                _state.BeginTyping();
                break;
            case ChatCommandKind.Block:
            case ChatCommandKind.Unblock:
                _ = session.TrySetBlocked(command.TargetName, command.Kind == ChatCommandKind.Block);
                break;
            case ChatCommandKind.Friend:
            case ChatCommandKind.Unfriend:
                _ = social?.TryFriend(command.Kind == ChatCommandKind.Friend ? FriendAction.Request : FriendAction.Remove, command.TargetName);
                break;
            case ChatCommandKind.GuildCreate:
                _ = social?.TryGuild(GuildAction.Create, string.Empty, command.TargetName, command.Text);
                break;
            case ChatCommandKind.GuildInvite:
                _ = social?.TryGuild(GuildAction.Invite, command.TargetName);
                break;
            case ChatCommandKind.GuildLeave:
                _ = social?.TryGuild(GuildAction.Leave, string.Empty);
                break;
            case ChatCommandKind.Duel:
                duel?.Invoke(command.TargetName);
                break;
            case ChatCommandKind.GuildWar:
                war?.Invoke(command.TargetName);
                break;
            case ChatCommandKind.PartyInvite:
                party?.Invoke(PartyAction.Invite, command.TargetName);
                break;
            case ChatCommandKind.PartyKick:
                party?.Invoke(PartyAction.Kick, command.TargetName);
                break;
            case ChatCommandKind.PartyPromote:
                party?.Invoke(PartyAction.Promote, command.TargetName);
                break;
            case ChatCommandKind.PartyLeave:
                party?.Invoke(PartyAction.Leave, string.Empty);
                break;
            case ChatCommandKind.PartyDisband:
                party?.Invoke(PartyAction.Disband, string.Empty);
                break;
            case ChatCommandKind.Invalid:
                _state.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.MessageRejected });
                break;
            case ChatCommandKind.None:
                break;
            default:
                break;
        }
    }

    /// <summary>Handles a left click; returns whether the panel used it.</summary>
    /// <param name="session">Chat session.</param>
    /// <param name="mouse">Mouse on the canvas.</param>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <param name="viewportHeight">Canvas height.</param>
    /// <param name="social">Friends and guilds, for the name menu's Add friend and Invite to guild (ADR-060).</param>
    /// <param name="trade">Player trade, for the name menu's Trade (ADR-059).</param>
    /// <param name="party">Sends a party request, for the name menu's Invite to party (ADR-101).</param>
    /// <returns><see langword="true"/> when the click hit the panel or its menu.</returns>
    internal bool HandleClick(IChatSession session, Vector2 mouse, int viewportWidth, int viewportHeight, ISocialSession? social = null, IPlayerTradeSession? trade = null, Action<PartyAction, string>? party = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        RectangleF panel = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight, _state.IsCollapsed);
        if (_state.IsMenuOpen)
        {
            int item = this.HitMenuItem(mouse, viewportWidth, viewportHeight);
            string name = _state.MenuName;
            ulong senderId = _state.MenuSenderId;
            int report = _state.MenuItemCount - 1;
            _state.CloseMenu();
            if (item == report)
            {
                _state.BeginReport(name);
                return true;
            }

            switch (item)
            {
                case 0:
                    _state.BeginWhisper(name);
                    return true;
                case 1:
                    _ = session.TrySetBlocked(name, block: true);
                    return true;
                case 2:
                    // The server checks distance and state, and answers a refused request in chat.
                    _ = senderId != 0UL && trade?.TryRequest(senderId) == true;
                    return true;
                case 3:
                    _ = social?.TryFriend(FriendAction.Request, name);
                    return true;
                case 4:
                    party?.Invoke(PartyAction.Invite, name);
                    return true;
                case 5:
                    _ = social?.TryGuild(GuildAction.Invite, name);
                    return true;
                default:
                    return panel.Contains(mouse);
            }
        }

        if (!_state.IsMenuOpen)
        {
            _autocomplete.SyncSessionCommands(session.AvailableCommands);
            AutocompleteHitKind hit = _autocomplete.TryHandleClick(_state, in panel, mouse);
            if (hit != AutocompleteHitKind.Miss)
            {
                return true;
            }
        }

        if (!panel.Contains(mouse))
        {
            return false;
        }

        for (int t = 0; t < ChatTabs.Count; t++)
        {
            if (ChatPanelLayout.GetTabRect(in panel, (ChatTab)t).Contains(mouse))
            {
                _state.SelectTab((ChatTab)t);
                return true;
            }
        }

        RectangleF log = ChatPanelLayout.GetLogRect(in panel);
        if (this.TryHitRow(in log, mouse, out int rowIndex, out float rowY))
        {
            ChatRow row = _rows[rowIndex];
            if (row.IsOfferButtons)
            {
                if (GetOfferButtonRect(in log, rowY, accept: true, _rowHeight).Contains(mouse))
                {
                    return this.AnswerOffer(session, row.Line, accept: true);
                }

                if (GetOfferButtonRect(in log, rowY, accept: false, _rowHeight).Contains(mouse))
                {
                    return this.AnswerOffer(session, row.Line, accept: false);
                }
            }
            else if (row.HasName && _measureFont is not null && this.HitName(in row, in log, mouse.X))
            {
                _state.OpenMenu(row.Line.SenderName, new Vector2(mouse.X, MathF.Max(panel.Y, mouse.Y - (MenuItemHeight * _state.MenuItemCount))), row.Line.SenderId);
                return true;
            }
        }

        // Clicks on a faded panel fall through to the world.
        return _state.Activity > 0.05f || _state.IsTyping;
    }

    /// <summary>Scrolls the log when the wheel turns over the panel.</summary>
    /// <param name="slotDelta">Wheel delta in hotbar-slot steps (negative = wheel up).</param>
    /// <param name="mouse">Mouse on the canvas.</param>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <param name="viewportHeight">Canvas height.</param>
    /// <returns><see langword="true"/> when the panel scrolled.</returns>
    internal bool HandleScroll(int slotDelta, Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        if (slotDelta == 0 || !ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight, _state.IsCollapsed).Contains(mouse))
        {
            return false;
        }

        _state.ScrollRows = Math.Max(0, _state.ScrollRows - (slotDelta * WheelRows));
        _state.Wake();
        return true;
    }

    /// <summary>Draws the panel, tab, input and button backgrounds.</summary>
    internal void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth, int viewportHeight)
    {
        RectangleF panel = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight, _state.IsCollapsed);
        if (panel.Width <= 0f || panel.Height <= 0f)
        {
            return;
        }

        this.EnsureRows(font, ChatPanelLayout.GetLogRect(in panel).Width);
        float act = this.FrameAlpha;

        // Idle, no box is drawn: the outlined lines stand on their own and the frame and tabs fade out.
        if (act > 0.01f)
        {
            skin.DrawInset(spriteBatch, panel, Fade(s_panelFill, act), Fade(s_panelBorder, act));
        }

        RectangleF log = ChatPanelLayout.GetLogRect(in panel);
        int first = this.FirstVisibleRow(in log, out int visible);
        for (int j = 0; j < visible; j++)
        {
            ChatRow row = _rows[first + j];
            if (row.IsOfferButtons)
            {
                float y = RowY(in log, visible, j, _rowHeight);
                skin.DrawButton(spriteBatch, GetOfferButtonRect(in log, y, accept: true, _rowHeight), UiPalette.ConfirmFill, UiPalette.ConfirmBorder);
                skin.DrawButton(spriteBatch, GetOfferButtonRect(in log, y, accept: false, _rowHeight), UiPalette.DangerFill, UiPalette.DangerBorder);
            }
        }

        if (_state.IsTyping)
        {
            skin.DrawInset(spriteBatch, ChatPanelLayout.GetInputRect(in panel), UiPalette.SlotFill, UiPalette.BorderActive);
        }
        else if (act > 0.01f)
        {
            skin.DrawInset(spriteBatch, ChatPanelLayout.GetInputRect(in panel), Fade(s_idleInputFill, act), Fade(UiPalette.BorderSubtle, act * 0.7f));
        }
    }

    /// <summary>Draws active tab accents, scrollbar thumb, channel pill, caret bar, and unread badges.</summary>
    internal void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, int viewportWidth, int viewportHeight)
    {
        RectangleF panel = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight, _state.IsCollapsed);
        float act = this.FrameAlpha;
        if (panel.Width > 0f && panel.Height > 0f && act > 0.01f)
        {
            batch.FillRectangle(new RectangleF(panel.X + ChatPanelLayout.Pad, panel.Y + 4f + ChatPanelLayout.TabHeight + 2f, panel.Width - (ChatPanelLayout.Pad * 2f), 1f), Fade(s_divider, act));
            batch.FillRectangle(new RectangleF(panel.X + ChatPanelLayout.Pad, panel.Bottom - ChatPanelLayout.InputHeight - 6f, panel.Width - (ChatPanelLayout.Pad * 2f), 1f), Fade(s_divider, act));

            for (int t = 0; t < ChatTabs.Count; t++)
            {
                ChatTab tab = (ChatTab)t;
                RectangleF rect = ChatPanelLayout.GetTabRect(in panel, tab);
                bool active = tab == _state.ActiveTab;
                bool hovered = !active && _hoverMouse is Vector2 m && rect.Contains(m);
                if (active)
                {
                    batch.FillRectangle(in rect, Fade(s_tabActiveFill, act));
                    ColorRgba accent = TabAccentColor(tab);
                    batch.FillRectangle(new RectangleF(rect.X + 2f, rect.Bottom - 2f, MathF.Max(0f, rect.Width - 4f), 2f), Fade(accent, act));
                }
                else if (hovered)
                {
                    batch.FillRectangle(in rect, Fade(s_tabHoverFill, act));
                }
            }

            if (!_state.IsCollapsed)
            {
                RectangleF log = ChatPanelLayout.GetLogRect(in panel);
                int capacity = Math.Max(0, (int)MathF.Floor(log.Height / _rowHeight));
                if (_rows.Count > capacity && capacity > 0)
                {
                    RectangleF track = ChatPanelLayout.GetScrollbarTrackRect(in log);
                    batch.FillRectangle(in track, Fade(s_scrollTrack, act));
                    float ratio = (float)capacity / _rows.Count;
                    float thumbH = MathF.Max(14f, track.Height * ratio);
                    int maxScroll = Math.Max(1, _rows.Count - capacity);
                    float progress = 1f - ((float)_state.ScrollRows / maxScroll);
                    float thumbY = track.Y + ((track.Height - thumbH) * progress);
                    batch.FillRectangle(new RectangleF(track.X, thumbY, track.Width, thumbH), Fade(s_scrollThumb, act));
                }
            }
        }

        if (_state.IsTyping && panel.Width > 0f && panel.Height > 0f && _measureFont is { } font)
        {
            RectangleF input = ChatPanelLayout.GetInputRect(in panel);
            float textX = input.X + 6f;
            if (!_state.Input.StartsWith('/'))
            {
                string label = this.GetInputChannelLabel();
                ColorRgba channelColor = ChatLineFormatter.ColorOf(_state.InputChannel == ChatChannel.None ? ChatChannel.Nearby : _state.InputChannel);
                float labelW = this.Measure(label);
                RectangleF pill = new(textX, input.Y + 3f, labelW + 10f, input.Height - 6f);
                batch.FillRectangle(in pill, channelColor.WithAlpha(42));
                batch.DrawRectangle(in pill, channelColor.WithAlpha(180), 1f);
                textX = pill.Right + 6f;
            }

            if (((int)(_blink * 2f) & 1) == 0)
            {
                float available = input.Right - textX - 8f - (_state.ShowsWorldFee ? FeeBadgeWidth : 0f);
                ReadOnlySpan<char> shown = this.SliceVisibleTail(_state.Input.AsSpan(), available);
                float caretX = textX + this.Measure(shown) + 1.5f;
                float caretH = MathF.Max(10f, font.LineHeight * TextScale);
                float caretY = input.Y + MathF.Floor((input.Height - caretH) * 0.5f);
                batch.FillRectangle(new RectangleF(caretX, caretY, 1.5f, caretH), UiPalette.TextWarm);
            }
        }

        this.DrawBadgePills(batch, viewportWidth, viewportHeight);
        if (!_state.ShowsWorldFee || art is null || !art.TryGetUiIcon("diamond", out CompiledItemVectorArt? diamond))
        {
            return;
        }

        RectangleF badge = GetFeeBadgeRect(in panel);
        VectorRigRenderer.DrawItemIcon(batch, diamond, new Vector2(badge.X + (FeeIconSize * 0.5f), badge.Y + (badge.Height * 0.5f)), FeeIconSize);
    }

    /// <summary>Draws the tab labels, the log, the input line and the menu; a tab label too long for the UI font uses the condensed caption font at scale 1.</summary>
    internal void DrawText(SpriteBatch spriteBatch, BitmapFont font, BitmapFont captionFont, int viewportWidth, int viewportHeight, long diamonds = long.MaxValue)
    {
        RectangleF panel = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight, _state.IsCollapsed);
        if (panel.Width <= 0f || panel.Height <= 0f)
        {
            return;
        }

        float act = this.FrameAlpha;
        if (act > 0.01f)
        {
            this.DrawTabs(spriteBatch, font, captionFont, in panel, act);
        }

        RectangleF log = ChatPanelLayout.GetLogRect(in panel);
        float textAlpha = 0.6f + (0.4f * act);
        int first = this.FirstVisibleRow(in log, out int visible);
        for (int j = 0; j < visible; j++)
        {
            ChatRow row = _rows[first + j];
            float y = RowY(in log, visible, j, _rowHeight);
            if (row.IsOfferButtons)
            {
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("chat.offer.accept"), GetOfferButtonRect(in log, y, accept: true, _rowHeight), UiPalette.TextPrimary, UiPalette.TextOutline, TabScale);
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("chat.offer.decline"), GetOfferButtonRect(in log, y, accept: false, _rowHeight), UiPalette.TextPrimary, UiPalette.TextOutline, TabScale);
                continue;
            }

            this.DrawRow(spriteBatch, font, in row, new Vector2(log.X, y), textAlpha);
        }

        if (_state.IsTyping)
        {
            this.DrawInput(spriteBatch, font, ChatPanelLayout.GetInputRect(in panel));
        }

        if (_state.ShowsWorldFee)
        {
            this.DrawFeeNumber(spriteBatch, font, GetFeeBadgeRect(in panel), diamonds);
        }
    }

    /// <summary>Draws the right-click popup context menu in top Z-order above all main HUD layers.</summary>
    internal void DrawMenuOverlay(
        SpriteBatch spriteBatch,
        GeometryBatch geometry,
        NineSliceUiSkin skin,
        BitmapFont font,
        in Matrix4x4 screenProj,
        int viewportWidth,
        int viewportHeight,
        BitmapFont? captionFont = null)
    {
        if (!_state.IsMenuOpen)
        {
            if (_autocomplete.IsActive(_state))
            {
                RectangleF panel = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight, _state.IsCollapsed);
                _autocomplete.Draw(_state, spriteBatch, geometry, captionFont ?? font, in screenProj, in panel, _hoverMouse);
            }

            return;
        }

        RectangleF menu = this.GetMenuRect(viewportWidth, viewportHeight);
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        skin.DrawCard(spriteBatch, in menu, UiPalette.BorderOuter);
        spriteBatch.End();

        if (_hoverMouse is Vector2 menuMouse)
        {
            int hoveredItem = this.HitMenuItem(menuMouse, viewportWidth, viewportHeight);
            if (hoveredItem >= 0)
            {
                geometry.Begin(screenProj);
                RectangleF item = new(menu.X + 3f, menu.Y + 2f + (hoveredItem * MenuItemHeight), menu.Width - 6f, MenuItemHeight);
                geometry.FillRectangle(in item, s_menuHover);
                geometry.End();
            }
        }

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        for (int i = 0; i < _state.MenuItemCount; i++)
        {
            RectangleF item = new(menu.X, menu.Y + 2f + (i * MenuItemHeight), menu.Width, MenuItemHeight);
            string key = i == _state.MenuItemCount - 1 ? "chat.menu.report" : i switch
            {
                0 => "chat.menu.whisper",
                1 => "chat.menu.block",
                2 => "player_trade.icon.trade",
                3 => "social.menu.add_friend",
                4 => "party.icon",
                _ => "social.menu.invite",
            };
            ColorRgba color = i == 1 || i == _state.MenuItemCount - 1 ? s_blockDanger : UiPalette.TextPrimary;
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(key), in item, color, UiPalette.TextOutline, TabScale);
        }

        spriteBatch.End();
    }

    /// <summary>Rebuilds the wrapped rows when the log, tab, width, font or language changed.</summary>
    /// <param name="font">The font the log is drawn with.</param>
    /// <param name="width">Log width.</param>
    internal void EnsureRows(BitmapFont font, float width)
    {
        ArgumentNullException.ThrowIfNull(font);
        _measureFont = font;
        _rowHeight = MathF.Ceiling(font.LineHeight * TextScale) + 1f;
        this.EnsureRows(_measure, width, font);
    }

    /// <summary>Rebuilds the wrapped rows with an explicit measure (tests).</summary>
    internal void EnsureRows(ChatTextMeasure measure, float width, object? fontKey = null)
    {
        ArgumentNullException.ThrowIfNull(measure);
        ChatLog log = _state.Log;
        bool onlyNewLines = _builtTab == _state.ActiveTab && Math.Abs(_builtWidth - width) < 0.01f && _builtRevision == _state.LayoutRevision &&
            ReferenceEquals(_builtFont, fontKey) && ReferenceEquals(_builtLocalizer, GameText.Current);
        if (onlyNewLines && _builtVersion == log.Version)
        {
            return;
        }

        int oldCount = _rows.Count;
        _rows.Clear();
        for (int i = 0; i < log.Count; i++)
        {
            ChatLine line = log[i];
            if (!ChatTabs.Shows(_state.ActiveTab, line))
            {
                continue;
            }

            string display = ChatLineFormatter.Format(line, out int nameStart, out int nameLength);
            ColorRgba color = ChatLineFormatter.ColorOf(line);
            _wrap.Clear();
            _ = ChatTextWrapper.Wrap(display, width, measure, _wrap);
            for (int r = 0; r < _wrap.Count; r++)
            {
                (int start, int length) = _wrap[r];
                _rows.Add(new ChatRow(line, display, start, length, nameStart, nameLength, IsOfferButtons: false, color));
            }

            if (line.HasOpenOffer)
            {
                _rows.Add(new ChatRow(line, display, 0, 0, -1, 0, IsOfferButtons: true, color));
            }
        }

        // Keep the view still while the player reads older lines.
        if (onlyNewLines && _state.ScrollRows > 0)
        {
            _state.ScrollRows += Math.Max(0, _rows.Count - oldCount);
        }

        _builtVersion = log.Version;
        _builtTab = _state.ActiveTab;
        _builtWidth = width;
        _builtFont = fontKey as BitmapFont;
        _builtRevision = _state.LayoutRevision;
        _builtLocalizer = GameText.Current;
    }

    /// <summary>Gets the offer button rectangle of a row at <paramref name="rowY"/>.</summary>
    internal static RectangleF GetOfferButtonRect(in RectangleF log, float rowY, bool accept, float rowHeight = 14f) =>
        new(log.X + 4f + (accept ? 0f : OfferButtonWidth + OfferButtonGap), rowY, OfferButtonWidth, MathF.Max(12f, rowHeight));

    /// <summary>Gets the fee badge (diamond icon and number) at the right end of the input row.</summary>
    internal static RectangleF GetFeeBadgeRect(in RectangleF panel)
    {
        RectangleF input = ChatPanelLayout.GetInputRect(in panel);
        return new RectangleF(input.Right - FeeBadgeWidth - 3f, input.Y, FeeBadgeWidth, input.Height);
    }

    private void DrawFeeNumber(SpriteBatch spriteBatch, BitmapFont font, in RectangleF badge, long diamonds)
    {
        Span<char> digits = stackalloc char[6];
        if (!_state.WorldFee.TryFormat(digits, out int written, provider: System.Globalization.CultureInfo.InvariantCulture))
        {
            return;
        }

        // Red while the refusal flashes (blinking) or while the balance cannot pay; diamond cyan otherwise.
        bool flashing = _state.FeeRefusalSeconds > 0f && ((int)(_state.FeeRefusalSeconds * 6f) & 1) == 0;
        ColorRgba color = flashing || diamonds < _state.WorldFee ? UiPalette.DangerText : UiPalette.DiamondText;
        float y = badge.Y + MathF.Floor((badge.Height - (font.LineHeight * TextScale)) * 0.5f);
        spriteBatch.DrawOutlinedString(font, digits[..written], new Vector2(badge.X + FeeIconSize + 2f, y), color, UiPalette.TextOutline, 1, TextScale);
    }

    /// <summary>Gets the frame and tab alpha: the idle fade, held at <see cref="CollapsedAlpha"/> while collapsed so the tabs stay.</summary>
    private float FrameAlpha => _state.IsCollapsed ? MathF.Max(_state.Activity, CollapsedAlpha) : _state.Activity;

    private static float RowY(in RectangleF log, int visible, int j, float rowHeight) => log.Bottom - ((visible - j) * rowHeight);

    private static ColorRgba Fade(ColorRgba c, float alpha) => new(c.R, c.G, c.B, (byte)Math.Clamp(c.A * alpha, 0f, 255f));

    private float Measure(ReadOnlySpan<char> text) =>
        _measureFont is null ? text.Length * 7f : _measureFont.MeasureString(text, TextLayoutOptions.Default, TextScale).Width;

    private int FirstVisibleRow(in RectangleF log, out int visible)
    {
        int capacity = Math.Max(0, (int)MathF.Floor(log.Height / _rowHeight));
        int maxScroll = Math.Max(0, _rows.Count - capacity);
        _state.ScrollRows = Math.Clamp(_state.ScrollRows, 0, maxScroll);
        int end = _rows.Count - _state.ScrollRows;
        visible = Math.Min(capacity, end);
        return end - visible;
    }

    private bool TryHitRow(in RectangleF log, Vector2 mouse, out int rowIndex, out float rowY)
    {
        rowIndex = -1;
        rowY = 0f;
        if (!log.Contains(mouse))
        {
            return false;
        }

        int first = this.FirstVisibleRow(in log, out int visible);
        for (int j = 0; j < visible; j++)
        {
            float y = RowY(in log, visible, j, _rowHeight);
            if (mouse.Y >= y && mouse.Y < y + _rowHeight)
            {
                rowIndex = first + j;
                rowY = y;
                return true;
            }
        }

        return false;
    }

    private bool HitName(in ChatRow row, in RectangleF log, float mouseX)
    {
        int nameFrom = Math.Max(row.NameStart, row.Start);
        int nameTo = Math.Min(row.NameStart + row.NameLength, row.Start + row.Length);
        float x0 = log.X + this.Measure(row.Display.AsSpan(row.Start, nameFrom - row.Start));
        float x1 = x0 + this.Measure(row.Display.AsSpan(nameFrom, nameTo - nameFrom));
        return mouseX >= x0 && mouseX <= x1;
    }

    private bool AnswerOffer(IChatSession session, ChatLine line, bool accept)
    {
        _state.CloseOffer(line);
        _ = session.TryAnswer(line.NoticeId, accept);
        return true;
    }

    /// <summary>Gets whether a line still offers Accept/Decline.</summary>
    internal bool HasOpenOffer => _state.HasOpenOffer;

    /// <summary>Accepts the newest unanswered offer (screenshot automation: a client with nobody at the keyboard).</summary>
    internal bool AcceptOpenOffer(IChatSession session)
    {
        for (int i = _state.Log.Count - 1; i >= 0; i--)
        {
            if (_state.Log[i] is { HasOpenOffer: true } line)
            {
                return this.AnswerOffer(session, line, accept: true);
            }
        }

        return false;
    }

    private void UseChannel(in ChatCommand command)
    {
        _state.InputChannel = command.Channel;
        if (command.Channel == ChatChannel.Whisper)
        {
            _state.WhisperTarget = command.TargetName;
        }
    }

    private int HitMenuItem(Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        RectangleF menu = this.GetMenuRect(viewportWidth, viewportHeight);
        if (!menu.Contains(mouse))
        {
            return -1;
        }

        return Math.Clamp((int)((mouse.Y - menu.Y - 2f) / MenuItemHeight), 0, _state.MenuItemCount - 1);
    }

    private RectangleF GetMenuRect(int viewportWidth, int viewportHeight)
    {
        float x = MathF.Min(_state.MenuAnchor.X, viewportWidth - MenuWidth - 4f);
        float height = (MenuItemHeight * _state.MenuItemCount) + 4f;
        float y = MathF.Min(_state.MenuAnchor.Y, viewportHeight - height - 4f);
        return new RectangleF(x, y, MenuWidth, height);
    }

    private void DrawTabs(SpriteBatch spriteBatch, BitmapFont font, BitmapFont captionFont, in RectangleF panel, float act)
    {
        ColorRgba outline = Fade(UiPalette.TextOutline, act);
        byte captionMask = 0;

        for (int t = 0; t < ChatTabs.Count; t++)
        {
            ChatTab tab = (ChatTab)t;
            RectangleF rect = ChatPanelLayout.GetTabRect(in panel, tab);
            bool muted = tab == ChatTab.Guild && !_state.InGuild;
            ColorRgba color = tab == _state.ActiveTab ? UiPalette.TextWarm : muted ? UiPalette.TextMuted : UiPalette.TextPrimary;
            string full = ChatLineFormatter.TabLabel(tab);
            TextMeasureOutcome m = font.MeasureString(full, TextLayoutOptions.Default, TabScale);
            if (m.Width <= rect.Width - 4f)
            {
                float tx = MathF.Floor(rect.X + ((rect.Width - m.Width) * 0.5f));
                float ty = MathF.Floor(rect.Y + ((rect.Height - m.Height) * 0.5f));
                spriteBatch.DrawOutlinedString(font, full, new Vector2(tx, ty), Fade(color, act), outline, 1, TabScale);
            }
            else
            {
                captionMask |= (byte)(1 << t);
            }
        }

        if (captionMask != 0)
        {
            for (int t = 0; t < ChatTabs.Count; t++)
            {
                if ((captionMask & (1 << t)) == 0)
                {
                    continue;
                }

                ChatTab tab = (ChatTab)t;
                RectangleF rect = ChatPanelLayout.GetTabRect(in panel, tab);
                bool muted = tab == ChatTab.Guild && !_state.InGuild;
                ColorRgba color = tab == _state.ActiveTab ? UiPalette.TextWarm : muted ? UiPalette.TextMuted : UiPalette.TextPrimary;
                NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, captionFont, ChatLineFormatter.TabLabel(tab), in rect, rect.Width - 4f, Fade(color, act), outline, 1f);
            }
        }

        if (_state.HasOpenOffer)
        {
            RectangleF mark = GetOfferMarkRect(in panel);
            float markWidth = font.MeasureString(OfferMark, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
            float markY = mark.Y + MathF.Floor((mark.Height - (font.LineHeight * UiMetrics.CaptionScale)) * 0.5f);
            spriteBatch.DrawOutlinedString(font, OfferMark, new Vector2(MathF.Floor(mark.X + ((mark.Width - markWidth) * 0.5f)), markY), Fade(UiPalette.TextPrimary, act), outline, 1, UiMetrics.CaptionScale);
        }

        Span<char> digits = stackalloc char[4];
        for (int t = 0; t < ChatTabs.Count; t++)
        {
            ChatTab tab = (ChatTab)t;
            int unread = _state.Log.Unread(tab);
            if (unread > 0 && Math.Min(unread, 99).TryFormat(digits, out int written, provider: System.Globalization.CultureInfo.InvariantCulture))
            {
                RectangleF rect = ChatPanelLayout.GetTabRect(in panel, tab);
                ReadOnlySpan<char> badge = digits[..written];
                float w = font.MeasureString(badge, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
                RectangleF pill = GetBadgeRect(in rect, w);
                float y = pill.Y + MathF.Floor((pill.Height - (font.LineHeight * UiMetrics.CaptionScale)) * 0.5f);
                spriteBatch.DrawOutlinedString(font, badge, new Vector2(MathF.Floor(pill.X + ((pill.Width - w) * 0.5f)), y), Fade(UiPalette.TextPrimary, act), outline, 1, UiMetrics.CaptionScale);
            }
        }
    }

    /// <summary>Gets the unread pill over a tab's top-right corner, kept inside the tab so it never reaches the next one.</summary>
    internal static RectangleF GetBadgeRect(in RectangleF tab, float textWidth)
    {
        float w = MathF.Min(tab.Width * 0.5f, MathF.Max(BadgeHeight, MathF.Ceiling(textWidth) + 6f));
        return new RectangleF(tab.Right - w - 1f, tab.Y - (BadgeHeight * 0.5f) - 1f, w, BadgeHeight);
    }

    private const string OfferMark = "!";

    /// <summary>Gets the mark that stays while an offer is open: a small pill over the All tab's top-right corner.</summary>
    internal static RectangleF GetOfferMarkRect(in RectangleF panel) =>
        GetBadgeRect(ChatPanelLayout.GetTabRect(in panel, ChatTab.All), 0f);

    private void DrawBadgePills(GeometryBatch batch, int viewportWidth, int viewportHeight)
    {
        float act = this.FrameAlpha;
        if (act <= 0.01f || _measureFont is null)
        {
            return;
        }

        RectangleF panel = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight, _state.IsCollapsed);
        if (_state.HasOpenOffer)
        {
            RectangleF mark = GetOfferMarkRect(in panel);
            batch.FillCircle(new Vector2(mark.X + (mark.Width * 0.5f), mark.Y + (mark.Height * 0.5f)), mark.Height * 0.5f, Fade(UiPalette.BorderActive, act), 16);
        }

        Span<char> digits = stackalloc char[4];
        Span<Vector2> stadium = stackalloc Vector2[12];
        for (int t = 0; t < ChatTabs.Count; t++)
        {
            int unread = _state.Log.Unread((ChatTab)t);
            if (unread <= 0 || !Math.Min(unread, 99).TryFormat(digits, out int written, provider: System.Globalization.CultureInfo.InvariantCulture))
            {
                continue;
            }

            float w = _measureFont.MeasureString(digits[..written], TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
            RectangleF pill = GetBadgeRect(ChatPanelLayout.GetTabRect(in panel, (ChatTab)t), w);
            float r = pill.Height * 0.5f;
            float leftCx = pill.X + r;
            float rightCx = MathF.Max(leftCx, pill.Right - r);
            float cy = pill.Y + r;
            ColorRgba fill = Fade(UiPalette.BadgeFill, act);
            for (int i = 0; i < 6; i++)
            {
                float angle = MathF.PI * (0.5f + (i / 5f));
                stadium[i] = new Vector2(leftCx + (MathF.Cos(angle) * r), cy + (MathF.Sin(angle) * r));
            }

            for (int i = 0; i < 6; i++)
            {
                float angle = MathF.PI * (-0.5f + (i / 5f));
                stadium[6 + i] = new Vector2(rightCx + (MathF.Cos(angle) * r), cy + (MathF.Sin(angle) * r));
            }

            batch.FillConvexPolygon(stadium, fill);
        }
    }

    private void DrawRow(SpriteBatch spriteBatch, BitmapFont font, in ChatRow row, Vector2 position, float alpha)
    {
        ColorRgba color = Fade(row.Color, alpha);
        ColorRgba outline = Fade(UiPalette.TextOutline, alpha);
        ReadOnlySpan<char> slice = row.Display.AsSpan(row.Start, row.Length);
        if (!row.HasName)
        {
            spriteBatch.DrawOutlinedString(font, slice, position, color, outline, 1, TextScale);
            return;
        }

        int nameFrom = Math.Max(row.NameStart, row.Start) - row.Start;
        int nameTo = Math.Min(row.NameStart + row.NameLength, row.Start + row.Length) - row.Start;
        ReadOnlySpan<char> before = slice[..nameFrom];
        ReadOnlySpan<char> name = slice[nameFrom..nameTo];
        ReadOnlySpan<char> after = slice[nameTo..];
        float x = position.X;
        spriteBatch.DrawOutlinedString(font, before, new Vector2(x, position.Y), color, outline, 1, TextScale);
        x += this.Measure(before);
        spriteBatch.DrawOutlinedString(font, name, new Vector2(x, position.Y), Fade(ChatLineFormatter.NameColor, alpha), outline, 1, TextScale);
        x += this.Measure(name);
        spriteBatch.DrawOutlinedString(font, after, new Vector2(x, position.Y), color, outline, 1, TextScale);
    }

    private void DrawInput(SpriteBatch spriteBatch, BitmapFont font, in RectangleF input)
    {
        float y = input.Y + MathF.Floor((input.Height - (font.LineHeight * TextScale)) * 0.5f);
        float x = input.X + 6f;

        // A typed command names its own channel: the current channel's label would contradict it.
        if (!_state.Input.StartsWith('/'))
        {
            string label = this.GetInputChannelLabel();
            ColorRgba labelColor = ChatLineFormatter.ColorOf(_state.InputChannel == ChatChannel.None ? ChatChannel.Nearby : _state.InputChannel);
            float labelW = this.Measure(label);
            spriteBatch.DrawOutlinedString(font, label, new Vector2(x + 5f, y), labelColor, UiPalette.TextOutline, 1, TextScale);
            x += labelW + 16f;
        }

        // Show the end of a line longer than the box, so the caret stays visible.
        float available = input.Right - x - 8f - (_state.ShowsWorldFee ? FeeBadgeWidth : 0f);
        ReadOnlySpan<char> shown = this.SliceVisibleTail(_state.Input.AsSpan(), available);
        spriteBatch.DrawOutlinedString(font, shown, new Vector2(x, y), UiPalette.TextPrimary, UiPalette.TextOutline, 1, TextScale);
    }

    internal string GetInputChannelLabel()
    {
        if (_state.InputChannel != ChatChannel.Whisper)
        {
            return ChatLineFormatter.InputLabel(_state.InputChannel, _state.WhisperTarget);
        }

        return _state.WhisperTarget.Length == 0
            ? GameText.Get("chat.channel.whisper_none")
            : _whisperInputLabel.Format("chat.channel.whisper", new TextArg("name", _state.WhisperTarget));
    }

    private ReadOnlySpan<char> SliceVisibleTail(ReadOnlySpan<char> text, float available)
    {
        if (this.Measure(text) <= available)
        {
            return text;
        }

        // Smallest start whose tail fits; tail widths only shrink as the start moves right.
        int lo = 0;
        int hi = text.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (this.Measure(text[mid..]) <= available)
            {
                hi = mid;
            }
            else
            {
                lo = mid + 1;
            }
        }

        int start = lo < text.Length && char.IsLowSurrogate(text[lo]) ? lo + 1 : lo;
        return text[start..];
    }

    private static ColorRgba TabAccentColor(ChatTab tab) => tab switch
    {
        ChatTab.World => ChatLineFormatter.WorldColor,
        ChatTab.Nearby => ChatLineFormatter.NearbyColor,
        ChatTab.Whisper => ChatLineFormatter.WhisperColor,
        ChatTab.Guild => ChatLineFormatter.GuildColor,
        ChatTab.System => ChatLineFormatter.SystemColor,
        ChatTab.All or _ => UiPalette.BorderActive,
    };
}
