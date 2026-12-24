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
using Carbon.Desktop.Hud.Chat.Autocomplete;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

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
    private const float MenuWidth = 132f;
    private const float MenuItemHeight = 24f;
    private const int WheelRows = 3;
    private const float CollapsedAlpha = 0.7f;

    private static readonly ColorRgba s_panelFill = new(10, 14, 22, 182);
    private static readonly ColorRgba s_panelBorder = new(74, 88, 114, 155);
    private static readonly ColorRgba s_divider = new(96, 112, 138, 110);
    private static readonly ColorRgba s_idleInputFill = new(8, 11, 18, 150);
    private static readonly ColorRgba s_menuHover = new(218, 174, 86, 46);
    private static readonly ColorRgba s_scrollTrack = new(255, 255, 255, 22);
    private static readonly ColorRgba s_scrollThumb = new(218, 174, 86, 190);
    private static readonly ColorRgba s_blockDanger = new(252, 165, 165, 255);

    private readonly ChatPanelState _state;
    private readonly ChatLogPainter _log;
    private readonly ChatTabStrip _tabs;
    private readonly ChatInputBox _input;
    private readonly List<ChatLine> _incoming = new(32);
    private readonly ChatAutocompleteController _autocomplete = new();
    private Vector2? _hoverMouse;

    /// <summary>Initializes a new instance of the <see cref="ChatPanelWidget"/> class.</summary>
    /// <param name="state">The panel state.</param>
    internal ChatPanelWidget(ChatPanelState state)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _log = new ChatLogPainter(state);
        _tabs = new ChatTabStrip(state);
        _input = new ChatInputBox(state, _log);
    }

    /// <summary>Gets the drawn rows (tests).</summary>
    internal IReadOnlyList<ChatRow> Rows => _log.Rows;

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
        _input.Step(dt);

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
            _state.CloseMenu();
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
        if (_log.TryHitRow(in log, mouse, out int rowIndex, out float rowY))
        {
            ChatRow row = _log.Rows[rowIndex];
            if (row.IsOfferButtons)
            {
                if (ChatLogPainter.GetOfferButtonRect(in log, rowY, accept: true, _log.RowHeight).Contains(mouse))
                {
                    return this.AnswerOffer(session, row.Line, accept: true);
                }

                if (ChatLogPainter.GetOfferButtonRect(in log, rowY, accept: false, _log.RowHeight).Contains(mouse))
                {
                    return this.AnswerOffer(session, row.Line, accept: false);
                }
            }
            else if (row.HasName && _log.Font is not null && _log.HitName(in row, in log, mouse.X))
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
            skin.DrawInset(spriteBatch, panel, ChatLogPainter.Fade(s_panelFill, act), ChatLogPainter.Fade(s_panelBorder, act));
        }

        RectangleF log = ChatPanelLayout.GetLogRect(in panel);
        _log.DrawSkin(spriteBatch, skin, in log);

        if (_state.IsTyping)
        {
            skin.DrawInset(spriteBatch, ChatPanelLayout.GetInputRect(in panel), UiPalette.SlotFill, UiPalette.BorderActive);
        }
        else if (act > 0.01f)
        {
            skin.DrawInset(spriteBatch, ChatPanelLayout.GetInputRect(in panel), ChatLogPainter.Fade(s_idleInputFill, act), ChatLogPainter.Fade(UiPalette.BorderSubtle, act * 0.7f));
        }
    }

    /// <summary>Draws active tab accents, scrollbar thumb, channel pill, caret bar, and unread badges.</summary>
    internal void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, int viewportWidth, int viewportHeight)
    {
        RectangleF panel = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight, _state.IsCollapsed);
        float act = this.FrameAlpha;
        if (panel.Width > 0f && panel.Height > 0f && act > 0.01f)
        {
            batch.FillRectangle(new RectangleF(panel.X + ChatPanelLayout.Pad, panel.Y + 4f + ChatPanelLayout.TabHeight + 2f, panel.Width - (ChatPanelLayout.Pad * 2f), 1f), ChatLogPainter.Fade(s_divider, act));
            batch.FillRectangle(new RectangleF(panel.X + ChatPanelLayout.Pad, panel.Bottom - ChatPanelLayout.InputHeight - 6f, panel.Width - (ChatPanelLayout.Pad * 2f), 1f), ChatLogPainter.Fade(s_divider, act));

            _tabs.DrawHighlights(batch, in panel, _hoverMouse, act);

            if (!_state.IsCollapsed)
            {
                RectangleF log = ChatPanelLayout.GetLogRect(in panel);
                int capacity = Math.Max(0, (int)MathF.Floor(log.Height / _log.RowHeight));
                if (_log.Rows.Count > capacity && capacity > 0)
                {
                    RectangleF track = ChatPanelLayout.GetScrollbarTrackRect(in log);
                    batch.FillRectangle(in track, ChatLogPainter.Fade(s_scrollTrack, act));
                    float ratio = (float)capacity / _log.Rows.Count;
                    float thumbH = MathF.Max(14f, track.Height * ratio);
                    int maxScroll = Math.Max(1, _log.Rows.Count - capacity);
                    float progress = 1f - ((float)_state.ScrollRows / maxScroll);
                    float thumbY = track.Y + ((track.Height - thumbH) * progress);
                    batch.FillRectangle(new RectangleF(track.X, thumbY, track.Width, thumbH), ChatLogPainter.Fade(s_scrollThumb, act));
                }
            }
        }

        if (panel.Width > 0f && panel.Height > 0f)
        {
            _input.DrawGeometry(batch, art, in panel);
        }

        _tabs.DrawBadgePills(batch, in panel, _log.Font, act);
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
            _tabs.DrawText(spriteBatch, font, captionFont, in panel, act);
        }

        RectangleF log = ChatPanelLayout.GetLogRect(in panel);
        float textAlpha = 0.6f + (0.4f * act);
        _log.DrawText(spriteBatch, font, in log, textAlpha);
        _input.DrawText(spriteBatch, font, in panel, diamonds);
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
            string key = i switch
            {
                0 => "chat.menu.whisper",
                1 => "chat.menu.block",
                2 => "player_trade.icon.trade",
                3 => "social.menu.add_friend",
                4 => "party.icon",
                _ => "social.menu.invite",
            };
            ColorRgba color = i == 1 ? s_blockDanger : UiPalette.TextPrimary;
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(key), in item, color, UiPalette.TextOutline, TabScale);
        }

        spriteBatch.End();
    }



    /// <summary>Gets the frame and tab alpha: the idle fade, held at <see cref="CollapsedAlpha"/> while collapsed so the tabs stay.</summary>
    private float FrameAlpha => _state.IsCollapsed ? MathF.Max(_state.Activity, CollapsedAlpha) : _state.Activity;



    private bool AnswerOffer(IChatSession session, ChatLine line, bool accept)
    {
        _state.CloseOffer(line);
        _ = session.TryAnswer(line.NoticeId, accept);
        return true;
    }

    /// <summary>Rebuilds the wrapped rows when the log, tab, width, font or language changed.</summary>
    internal void EnsureRows(BitmapFont font, float width) => _log.EnsureRows(font, width);

    /// <summary>Rebuilds the wrapped rows with an explicit measure (tests).</summary>
    internal void EnsureRows(ChatTextMeasure measure, float width, object? fontKey = null) => _log.EnsureRows(measure, width, fontKey);

    /// <summary>Gets the channel label of the input line.</summary>
    internal string GetInputChannelLabel() => _input.GetChannelLabel();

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


}
