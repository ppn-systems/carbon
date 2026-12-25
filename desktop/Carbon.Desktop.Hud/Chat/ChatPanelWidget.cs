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
/// The chat panel (ADR-058): bottom-left. A closed chat is only the newest lines over the world and one unread chip; hover
/// or typing bring the box (<see cref="ChatPanelState.HasBox"/>) with its tabs, scrollbar and input; tabs with unread counts;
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
    private const float BoxSlide = 8f;

    private static readonly ColorRgba s_inputFill = new(255, 255, 255, 20);
    private static readonly ColorRgba s_idleInputFill = new(255, 255, 255, 12);
    private static readonly ColorRgba s_menuHover = new(224, 202, 152, 46);
    private static readonly ColorRgba s_scrollTrack = new(255, 255, 255, 22);
    private static readonly ColorRgba s_scrollThumb = new(224, 202, 152, 190);
    private static readonly ColorRgba s_blockDanger = new(252, 165, 165, 255);

    private readonly ChatPanelState _state;
    private readonly ChatLogPainter _log;
    private readonly ChatTabStrip _tabs;
    private readonly ChatInputBox _input;
    private readonly ChatQuietLines _quiet;
    private readonly ChatUnreadChip _chip;
    private bool _reduceMotion;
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
        _quiet = new ChatQuietLines(state, _log);
        _chip = new ChatUnreadChip(state);
    }

    /// <summary>Gets the lines of the closed chat (tests).</summary>
    internal ChatQuietLines Quiet => _quiet;

    /// <summary>Gets the drawn rows (tests).</summary>
    internal IReadOnlyList<ChatRow> Rows => _log.Rows;

    /// <summary>Gets whether the player-action context menu or slash-command autocomplete popup is open.</summary>
    internal bool HasOverlay => _state.IsMenuOpen || _autocomplete.IsActive(_state);

    /// <summary>Drains the lines the server pushed and advances line ages and the box.</summary>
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
        RectangleF full = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        _quiet.Collect(in full);
        bool hovered = mouse is Vector2 m && this.HoverRect(viewportWidth, viewportHeight).Contains(m);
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

        if (command.Kind == ChatCommandKind.Send && command.Text.Length > ChatLimits.MaxTextLength)
        {
            this.UseChannel(command);
            _state.LeaveWhisperTabFor(command.Channel);
            _state.RefuseTooLong(typed);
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
        RectangleF panel = this.RestingBoxRect(viewportWidth, viewportHeight);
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
                    return _state.HasBox && panel.Contains(mouse);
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

        // Without its box the chat takes no click: it falls through to the world.
        if (!_state.HasBox || !panel.Contains(mouse))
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

        return true;
    }

    /// <summary>Scrolls the log when the wheel turns over the panel.</summary>
    /// <param name="slotDelta">Wheel delta in hotbar-slot steps (negative = wheel up).</param>
    /// <param name="mouse">Mouse on the canvas.</param>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <param name="viewportHeight">Canvas height.</param>
    /// <returns><see langword="true"/> when the panel scrolled.</returns>
    internal bool HandleScroll(int slotDelta, Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        if (slotDelta == 0 || !_state.HasBox || !this.RestingBoxRect(viewportWidth, viewportHeight).Contains(mouse))
        {
            return false;
        }

        _state.ScrollRows = Math.Max(0, _state.ScrollRows - (slotDelta * WheelRows));
        return true;
    }

    /// <summary>Draws the box, input and button backgrounds, or the offer buttons and the chip of a closed chat.</summary>
    internal void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth, int viewportHeight, bool reduceMotion = false)
    {
        _reduceMotion = reduceMotion;
        RectangleF full = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        if (full.Width <= 0f || full.Height <= 0f)
        {
            return;
        }

        this.EnsureRows(font, ChatPanelLayout.GetLogRect(in full).Width);
        _quiet.Collect(in full);
        if (!_state.ShowsBox)
        {
            _quiet.DrawSkin(spriteBatch, skin, in full);
            _chip.DrawSkin(spriteBatch, skin, font, in full);
            return;
        }

        RectangleF panel = this.BoxRect(viewportWidth, viewportHeight);
        HudPlate.Draw(spriteBatch, skin, in panel);
        RectangleF log = ChatPanelLayout.GetLogRect(in panel);
        _log.DrawSkin(spriteBatch, skin, in log);

        float act = _state.BoxOpen;
        RectangleF input = ChatPanelLayout.GetInputRect(in panel);
        if (_state.IsTyping)
        {
            skin.DrawFill(spriteBatch, in input, s_inputFill);
            skin.DrawFill(spriteBatch, new RectangleF(input.X, input.Bottom - 2f, input.Width, 2f), UiPalette.Ember);
        }
        else
        {
            skin.DrawFill(spriteBatch, in input, ChatLogPainter.Fade(s_idleInputFill, act));
        }
    }

    /// <summary>Draws active tab accents, scrollbar thumb, channel pill, caret bar and unread badges, or the line strips.</summary>
    internal void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, int viewportWidth, int viewportHeight)
    {
        RectangleF full = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        if (full.Width <= 0f || full.Height <= 0f)
        {
            return;
        }

        if (!_state.ShowsBox)
        {
            _quiet.DrawGeometry(batch, in full);
            return;
        }

        RectangleF panel = this.BoxRect(viewportWidth, viewportHeight);
        float act = _state.BoxOpen;
        batch.FillRectangle(new RectangleF(panel.X + ChatPanelLayout.Pad, panel.Y + 4f + ChatPanelLayout.TabHeight + 2f, panel.Width - (ChatPanelLayout.Pad * 2f), 1f), ChatLogPainter.Fade(UiPalette.Hairline, act));
        batch.FillRectangle(new RectangleF(panel.X + ChatPanelLayout.Pad, panel.Bottom - ChatPanelLayout.InputHeight - 6f, panel.Width - (ChatPanelLayout.Pad * 2f), 1f), ChatLogPainter.Fade(UiPalette.Hairline, act));
        _tabs.DrawHighlights(batch, in panel, _hoverMouse, act);
        this.DrawScrollbar(batch, in panel, act);
        _input.DrawGeometry(batch, art, in panel);
        _tabs.DrawBadgePills(batch, in panel, _log.Font, act);
    }

    /// <summary>Draws the tab labels, the log, the input line and the menu; a tab label too long for the UI font uses the condensed caption font at scale 1.</summary>
    internal void DrawText(SpriteBatch spriteBatch, BitmapFont font, BitmapFont captionFont, int viewportWidth, int viewportHeight, long diamonds = long.MaxValue)
    {
        RectangleF full = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        if (full.Width <= 0f || full.Height <= 0f)
        {
            return;
        }

        if (!_state.ShowsBox)
        {
            _quiet.DrawText(spriteBatch, font, in full);
            _chip.DrawText(spriteBatch, font, in full);
            return;
        }

        RectangleF panel = this.BoxRect(viewportWidth, viewportHeight);
        float act = _state.BoxOpen;
        _tabs.DrawText(spriteBatch, font, captionFont, in panel, act);
        RectangleF log = ChatPanelLayout.GetLogRect(in panel);
        _log.DrawText(spriteBatch, font, in log, act);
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
                RectangleF panel = this.BoxRect(viewportWidth, viewportHeight);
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

    /// <summary>Gets the box as drawn and hit now: as tall as its lines, sliding in from below and out again.</summary>
    internal RectangleF BoxRect(int viewportWidth, int viewportHeight)
    {
        RectangleF box = this.RestingBoxRect(viewportWidth, viewportHeight);
        if (_reduceMotion)
        {
            return box;
        }

        float open = _state.BoxOpen;
        float away = _state.HasBox ? 1f - UiMotion.EaseOutBack(open) : UiMotion.EaseInCubic(1f - open);
        return new RectangleF(box.X, box.Y + MathF.Round(BoxSlide * away), box.Width, box.Height);
    }

    /// <summary>Gets the box where it comes to rest; rows are hit there.</summary>
    internal RectangleF RestingBoxRect(int viewportWidth, int viewportHeight)
    {
        RectangleF full = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        return ChatPanelLayout.GetBoxRect(in full, _log.Rows.Count * _log.RowHeight);
    }

    // The box while there is one, else the foot of the panel up to the lines standing over the world.
    private RectangleF HoverRect(int viewportWidth, int viewportHeight)
    {
        if (_state.ShowsBox)
        {
            return this.BoxRect(viewportWidth, viewportHeight);
        }

        RectangleF full = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        return ChatPanelLayout.GetQuietRect(in full, _quiet.Height);
    }

    private void DrawScrollbar(GeometryBatch batch, in RectangleF panel, float act)
    {
        RectangleF log = ChatPanelLayout.GetLogRect(in panel);
        int capacity = Math.Max(0, (int)MathF.Floor(log.Height / _log.RowHeight));
        if (_log.Rows.Count <= capacity || capacity <= 0)
        {
            return;
        }

        RectangleF track = ChatPanelLayout.GetScrollbarTrackRect(in log);
        batch.FillRectangle(in track, ChatLogPainter.Fade(s_scrollTrack, act));
        float thumbH = MathF.Max(14f, track.Height * ((float)capacity / _log.Rows.Count));
        int maxScroll = Math.Max(1, _log.Rows.Count - capacity);
        float progress = 1f - ((float)_state.ScrollRows / maxScroll);
        batch.FillRectangle(new RectangleF(track.X, track.Y + ((track.Height - thumbH) * progress), track.Width, thumbH), ChatLogPainter.Fade(s_scrollThumb, act));
    }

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
