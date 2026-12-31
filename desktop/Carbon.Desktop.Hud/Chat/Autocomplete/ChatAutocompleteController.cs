// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>
/// Keeps the selection and scrolling of chat slash-command autocomplete, and draws it, separately from <see cref="ChatPanelWidget"/> (ADR-065).
/// </summary>
internal sealed class ChatAutocompleteController
{
    private readonly ChatCompletionSources _sources;
    private readonly List<CommandSuggestion> _suggestions = new(16);
    private readonly List<CommandHintPart> _hint = new(8);

    private IReadOnlyList<CommandTreeEntry> _availableCommands = [];
    private IReadOnlyList<CommandTreeEntry>? _lastSuggestedCommands;
    private string? _lastSuggestedInput;
    private int _lastSuggestedCaret;
    private int _lastCommandCount = -1;
    private int _lastSourcesVersion = -1;
    private int _selectedIndex;
    private int _scrollOffset;

    /// <summary>Initializes a new instance of the <see cref="ChatAutocompleteController"/> class.</summary>
    /// <param name="profile">Names the local character, if any.</param>
    /// <param name="terrain">Holds the players in view and the known worlds, if any.</param>
    /// <param name="inventory">Holds the item and enchantment catalogs, if any.</param>
    /// <param name="combat">Holds the status effects and monsters, if any.</param>
    internal ChatAutocompleteController(
        ICharacterProfile? profile = null,
        IWorldTerrainView? terrain = null,
        IWorldInventoryView? inventory = null,
        IWorldCombatView? combat = null) =>
        _sources = new ChatCompletionSources(profile, terrain, inventory, combat);

    /// <summary>Gets the active completion suggestions (tests).</summary>
    internal IReadOnlyList<CommandSuggestion> Suggestions => _suggestions;

    /// <summary>Gets whether the popup has active suggestions or syntax hints for the current typing state.</summary>
    internal bool IsActive(ChatPanelState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.InputLine.IsTyping && state.Draft.Text.StartsWith('/');
    }

    /// <summary>Updates the synced server command list.</summary>
    internal void SyncSessionCommands(IReadOnlyList<CommandTreeEntry> availableCommands) =>
        _availableCommands = availableCommands ?? [];

    /// <summary>Refreshes the players and catalog codes that arguments are completed from.</summary>
    internal void SyncCompletionSources(ISocialSession? social) => _sources.Sync(social);

    /// <summary>Records an active player name seen in chat for Tab/argument completion.</summary>
    internal void RecordKnownPlayer(string senderName) => _sources.RecordKnownPlayer(senderName);

    /// <summary>Recomputes suggestions only when the input text, command list, or completion context changed.</summary>
    internal void RefreshIfNeeded(ChatPanelState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!state.InputLine.IsTyping || !state.Draft.Text.StartsWith('/'))
        {
            _suggestions.Clear();
            _hint.Clear();
            _lastSuggestedInput = null;
            _selectedIndex = 0;
            _scrollOffset = 0;
            return;
        }

        bool sameInput = _lastSuggestedCaret == state.Draft.Caret && string.Equals(_lastSuggestedInput, state.Draft.Text, StringComparison.Ordinal);
        if (sameInput &&
            ReferenceEquals(_lastSuggestedCommands, _availableCommands) &&
            _lastCommandCount == _availableCommands.Count &&
            _lastSourcesVersion == _sources.Version)
        {
            return;
        }

        if (!sameInput)
        {
            _selectedIndex = 0;
            _scrollOffset = 0;
        }

        CommandCompletionContext context = _sources.Context;
        CommandCompletion.Populate(state.Draft.Text[..state.Draft.Caret], _availableCommands, in context, _suggestions, _hint);
        _lastSuggestedInput = state.Draft.Text;
        _lastSuggestedCaret = state.Draft.Caret;
        _lastSuggestedCommands = _availableCommands;
        _lastCommandCount = _availableCommands.Count;
        _lastSourcesVersion = _sources.Version;
        if (_suggestions.Count == 0 || _selectedIndex >= _suggestions.Count)
        {
            _selectedIndex = 0;
            _scrollOffset = 0;
        }
    }

    /// <summary>Handles Up/Down/Tab/Shift+Tab completion navigation while typing a slash command.</summary>
    internal bool TryHandleTypingKeys(ChatPanelState state, bool upPressed, bool downPressed, bool tabPressed, bool shiftHeld)
    {
        if (!this.IsActive(state))
        {
            return false;
        }

        this.RefreshIfNeeded(state);
        if (_suggestions.Count == 0 || state.History.IsNavigating)
        {
            return false;
        }

        if (upPressed)
        {
            this.StepSelection(-1, _suggestions.Count);
            return true;
        }

        if (downPressed)
        {
            this.StepSelection(1, _suggestions.Count);
            return true;
        }

        if (tabPressed)
        {
            if (shiftHeld && _suggestions.Count > 1)
            {
                this.StepSelection(-1, _suggestions.Count);
                return true;
            }

            this.ApplySuggestionAt(state, _selectedIndex);
            return true;
        }

        return false;
    }

    /// <summary>Whether <paramref name="mouse"/> is on the popup as last drawn.</summary>
    internal bool Covers(ChatPanelState state, in RectangleF panel, Vector2 mouse) =>
        this.IsActive(state) && ChatAutocompleteOverlay.HitTest(in panel, _hint, _suggestions, _scrollOffset, mouse) != -1;

    /// <summary>Hit-tests a left click against the visible autocomplete popup and applies any clicked row.</summary>
    internal AutocompleteHitKind TryHandleClick(ChatPanelState state, in RectangleF panel, Vector2 mouse)
    {
        if (!this.IsActive(state))
        {
            return AutocompleteHitKind.Miss;
        }

        this.RefreshIfNeeded(state);
        int hit = ChatAutocompleteOverlay.HitTest(in panel, _hint, _suggestions, _scrollOffset, mouse);
        if (hit >= 0 && hit < _suggestions.Count)
        {
            this.ApplySuggestionAt(state, hit);
            return AutocompleteHitKind.Applied;
        }

        return hit == -2 ? AutocompleteHitKind.Consumed : AutocompleteHitKind.Miss;
    }

    /// <summary>Draws the autocomplete popup and syntax hint strip in overlay order.</summary>
    internal void Draw(
        ChatPanelState state,
        SpriteBatch spriteBatch,
        GeometryBatch geometry,
        BitmapFont font,
        in Matrix4x4 screenProj,
        in RectangleF panel,
        Vector2? hoverMouse)
    {
        if (!this.IsActive(state))
        {
            return;
        }

        this.RefreshIfNeeded(state);
        ChatAutocompleteOverlay.Draw(
            spriteBatch,
            geometry,
            font,
            in screenProj,
            in panel,
            _hint,
            _suggestions,
            _selectedIndex,
            _scrollOffset,
            hoverMouse);
    }

    private void ApplySuggestionAt(ChatPanelState state, int index)
    {
        if ((uint)index >= (uint)_suggestions.Count)
        {
            return;
        }

        (string line, int caret) = CommandCompletion.Apply(state.Draft.Text, state.Draft.Caret, _suggestions[index]);
        state.InputLine.Complete(line, caret);
        state.History.ResetNavigation();
        _selectedIndex = 0;
        _scrollOffset = 0;
        _lastSuggestedInput = null;
        this.RefreshIfNeeded(state);
    }

    private void StepSelection(int delta, int count)
    {
        if (count <= 0)
        {
            return;
        }

        int next = (((_selectedIndex + delta) % count) + count) % count;
        _selectedIndex = next;
        int scroll = _scrollOffset;
        int rows = ChatAutocompleteOverlay.SuggestionRows(ChatAutocompleteOverlay.HintRows(_hint));
        if (next < scroll)
        {
            scroll = next;
        }
        else if (next >= scroll + rows)
        {
            scroll = next - rows + 1;
        }

        _scrollOffset = scroll;
    }
}
