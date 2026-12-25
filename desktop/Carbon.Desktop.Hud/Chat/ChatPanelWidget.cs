// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Chat.Autocomplete;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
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
    private const int WheelRows = 3;

    private readonly ChatPanelState _state;
    private readonly ChatLogPainter _log;
    private readonly ChatInputBox _input;
    private readonly ChatQuietLines _quiet;
    private readonly ChatBoxView _box;
    private readonly ChatNameMenuView _menu;
    private readonly ChatPanelPainter _painter;
    private readonly ChatAutocompleteController _autocomplete = new();
    private readonly ChatLineIntake _intake;
    private readonly ChatTypingKeys _keys;
    private readonly ChatClickRouter _clicks;
    private IChatActions _actions = new NoChatActions();
    private ChatSubmission _submission;
    private Vector2? _hoverMouse;

    /// <summary>Initializes a new instance of the <see cref="ChatPanelWidget"/> class.</summary>
    /// <param name="state">The panel state.</param>
    internal ChatPanelWidget(ChatPanelState state)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _log = new ChatLogPainter(state);
        _input = new ChatInputBox(state, _log);
        _quiet = new ChatQuietLines(state, _log);
        _box = new ChatBoxView(state, _log);
        _menu = new ChatNameMenuView(state.Menu);
        _painter = new ChatPanelPainter(state, _box, _log, new ChatTabStrip(state), _input, _quiet, new ChatUnreadChip(state));
        _intake = new ChatLineIntake(state, _autocomplete);
        _keys = new ChatTypingKeys(state, _autocomplete);
        _clicks = new ChatClickRouter(state, _log, _box, _menu, _autocomplete);
        _submission = new ChatSubmission(state, _actions);
    }

    /// <summary>Gets the lines of the closed chat (tests).</summary>
    internal ChatQuietLines Quiet => _quiet;

    /// <summary>Gets the drawn rows (tests).</summary>
    internal IReadOnlyList<ChatRow> Rows => _log.Rows;

    /// <summary>Gets whether the player-action context menu or slash-command autocomplete popup is open.</summary>
    internal bool HasOverlay => _state.Menu.IsOpen || _autocomplete.IsActive(_state);

    /// <summary>Gets whether a line still offers Accept/Decline.</summary>
    internal bool HasOpenOffer => _state.Offers.HasOpen;

    /// <summary>Gives the chat what its commands and name menu reach beyond the chat session.</summary>
    internal void Connect(IChatActions actions)
    {
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        _submission = new ChatSubmission(_state, actions);
    }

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
        _state.Fee.Diamonds = session.WorldFeeDiamonds;
        _autocomplete.SyncSessionCommands(session.AvailableCommands);
        _autocomplete.SyncCompletionSources(world, social);
        _intake.Drain(session);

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
        _keys.Handle(session, upPressed, downPressed, tabPressed, shiftHeld);
    }

    /// <summary>Sends or runs the typed line.</summary>
    /// <param name="session">Chat session.</param>
    /// <param name="diamonds">The player's diamond balance.</param>
    internal void Submit(IChatSession session, long diamonds) => _submission.Submit(session, diamonds);

    /// <summary>Handles a left click; returns whether the panel used it.</summary>
    internal bool HandleClick(IChatSession session, Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(session);
        return _clicks.Click(session, _actions, mouse, viewportWidth, viewportHeight);
    }

    /// <summary>Scrolls the log when the wheel turns over the panel.</summary>
    /// <param name="slotDelta">Wheel delta in hotbar-slot steps (negative = wheel up).</param>
    /// <param name="mouse">Mouse on the canvas.</param>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <param name="viewportHeight">Canvas height.</param>
    /// <returns><see langword="true"/> when the panel scrolled.</returns>
    internal bool HandleScroll(int slotDelta, Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        if (slotDelta == 0 || !_state.HasBox || !_box.RestingRect(viewportWidth, viewportHeight).Contains(mouse))
        {
            return false;
        }

        _state.View.Scroll(-(slotDelta * WheelRows));
        return true;
    }

    /// <summary>Draws the box, input and button backgrounds, or the offer buttons and the chip of a closed chat.</summary>
    internal void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth, int viewportHeight, bool reduceMotion = false)
    {
        _box.ReduceMotion = reduceMotion;
        _painter.DrawSkin(spriteBatch, skin, font, viewportWidth, viewportHeight);
    }

    /// <summary>Draws active tab accents, scrollbar thumb, channel pill, caret bar and unread badges, or the line strips.</summary>
    internal void DrawGeometry(GeometryBatch batch, IVectorArtLibrary? art, int viewportWidth, int viewportHeight) =>
        _painter.DrawGeometry(batch, art, viewportWidth, viewportHeight, _hoverMouse);

    /// <summary>Draws the tab labels, the log and the input line.</summary>
    internal void DrawText(SpriteBatch spriteBatch, BitmapFont font, BitmapFont captionFont, int viewportWidth, int viewportHeight, long diamonds = long.MaxValue) =>
        _painter.DrawText(spriteBatch, font, captionFont, viewportWidth, viewportHeight, diamonds);

    /// <summary>Draws the name menu or the completion popup above all main HUD layers.</summary>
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
        if (_state.Menu.IsOpen)
        {
            _menu.Draw(spriteBatch, geometry, skin, font, in screenProj, viewportWidth, viewportHeight, _hoverMouse);
        }
        else if (_autocomplete.IsActive(_state))
        {
            RectangleF panel = _box.Rect(viewportWidth, viewportHeight);
            _autocomplete.Draw(_state, spriteBatch, geometry, captionFont ?? font, in screenProj, in panel, _hoverMouse);
        }
    }

    /// <summary>Gets the box as drawn and hit now.</summary>
    internal RectangleF BoxRect(int viewportWidth, int viewportHeight) => _box.Rect(viewportWidth, viewportHeight);

    /// <summary>Gets the box where it comes to rest; rows are hit there.</summary>
    internal RectangleF RestingBoxRect(int viewportWidth, int viewportHeight) => _box.RestingRect(viewportWidth, viewportHeight);

    /// <summary>Rebuilds the wrapped rows when the log, tab, width, font or language changed.</summary>
    internal void EnsureRows(BitmapFont font, float width) => _log.EnsureRows(font, width);

    /// <summary>Rebuilds the wrapped rows with an explicit measure (tests).</summary>
    internal void EnsureRows(ChatTextMeasure measure, float width, object? fontKey = null) => _log.EnsureRows(measure, width, fontKey);

    /// <summary>Gets the channel label of the input line.</summary>
    internal string GetInputChannelLabel() => _input.GetChannelLabel();

    /// <summary>Accepts the newest unanswered offer (screenshot automation: a client with nobody at the keyboard).</summary>
    internal bool AcceptOpenOffer(IChatSession session)
    {
        for (int i = _state.Log.Count - 1; i >= 0; i--)
        {
            if (_state.Log[i] is { HasOpenOffer: true } line)
            {
                ChatOfferAnswer.Send(_state, session, line, accept: true);
                return true;
            }
        }

        return false;
    }

    // The box while there is one, else the foot of the panel up to the lines standing over the world.
    private RectangleF HoverRect(int viewportWidth, int viewportHeight)
    {
        if (_state.ShowsBox)
        {
            return _box.Rect(viewportWidth, viewportHeight);
        }

        RectangleF full = ChatPanelLayout.GetPanelRect(viewportWidth, viewportHeight);
        return ChatPanelLayout.GetQuietRect(in full, _quiet.Height);
    }
}
