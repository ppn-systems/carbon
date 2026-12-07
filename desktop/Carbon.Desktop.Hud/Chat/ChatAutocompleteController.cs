// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>
/// Manages chat slash-command autocomplete state, known-player LRU tracking, keyboard stepping,
/// mouse selection, and overlay rendering separately from <see cref="ChatPanelWidget"/> (ADR-065).
/// </summary>
internal sealed class ChatAutocompleteController
{
    private readonly List<string> _knownPlayers = new(16);
    private readonly List<CommandSuggestion> _suggestions = new(16);
    private IReadOnlyList<CommandTreeEntry> _availableCommands = [];
    private IReadOnlyList<CommandTreeEntry>? _lastSuggestedCommands;
    private string _syntaxHint = string.Empty;
    private string _lastSuggestedInput = string.Empty;
    private int _lastCommandCount = -1;

    /// <summary>Gets whether the popup has active suggestions or syntax hints for the current typing state.</summary>
    internal bool IsActive(ChatPanelState state) => state.IsTyping && state.Input.StartsWith('/');

    /// <summary>Updates the synced server command list and records any sender name for player completion.</summary>
    internal void SyncSessionCommands(IReadOnlyList<CommandTreeEntry> availableCommands) =>
        _availableCommands = availableCommands;

    /// <summary>Records an active player name seen in chat for Tab/argument completion.</summary>
    internal void RecordKnownPlayer(string senderName)
    {
        for (int i = 0; i < _knownPlayers.Count; i++)
        {
            if (string.Equals(_knownPlayers[i], senderName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        if (_knownPlayers.Count >= 64)
        {
            _knownPlayers.RemoveAt(0);
        }

        _knownPlayers.Add(senderName);
    }

    /// <summary>Recomputes suggestions only when the input text, command list instance, or count changed.</summary>
    internal void RefreshIfNeeded(ChatPanelState state)
    {
        if (!state.IsTyping || !state.Input.StartsWith('/'))
        {
            _suggestions.Clear();
            _syntaxHint = string.Empty;
            _lastSuggestedInput = string.Empty;
            return;
        }

        if (string.Equals(_lastSuggestedInput, state.Input, StringComparison.Ordinal) &&
            ReferenceEquals(_lastSuggestedCommands, _availableCommands) &&
            _lastCommandCount == _availableCommands.Count)
        {
            return;
        }

        CommandSuggestionProvider.Populate(state.Input, _availableCommands, _knownPlayers, _suggestions, out _syntaxHint);
        _lastSuggestedInput = state.Input;
        _lastSuggestedCommands = _availableCommands;
        _lastCommandCount = _availableCommands.Count;
        if (_suggestions.Count == 0 || state.SelectedSuggestionIndex >= _suggestions.Count)
        {
            state.SelectedSuggestionIndex = 0;
            state.SuggestionScrollOffset = 0;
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
            StepSelection(state, -1, _suggestions.Count);
            return true;
        }

        if (downPressed)
        {
            StepSelection(state, 1, _suggestions.Count);
            return true;
        }

        if (tabPressed)
        {
            if (shiftHeld && _suggestions.Count > 1)
            {
                StepSelection(state, -1, _suggestions.Count);
                return true;
            }

            this.ApplySuggestionAt(state, state.SelectedSuggestionIndex);
            return true;
        }

        return false;
    }

    /// <summary>Hit-tests a left click against the visible autocomplete popup and applies any clicked row.</summary>
    internal AutocompleteHit TryHandleClick(ChatPanelState state, in RectangleF panel, Vector2 mouse)
    {
        if (!this.IsActive(state))
        {
            return AutocompleteHit.Miss;
        }

        this.RefreshIfNeeded(state);
        int hit = ChatAutocompleteOverlay.HitTest(in panel, _syntaxHint, _suggestions, state.SuggestionScrollOffset, mouse);
        if (hit >= 0 && hit < _suggestions.Count)
        {
            this.ApplySuggestionAt(state, hit);
            return AutocompleteHit.Applied;
        }

        return hit == -2 ? AutocompleteHit.Consumed : AutocompleteHit.Miss;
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
            _syntaxHint,
            _suggestions,
            state.SelectedSuggestionIndex,
            state.SuggestionScrollOffset,
            hoverMouse);
    }

    private void ApplySuggestionAt(ChatPanelState state, int index)
    {
        if ((uint)index >= (uint)_suggestions.Count)
        {
            return;
        }

        string updated = CommandSuggestionProvider.ApplySuggestion(state.Input, _suggestions[index]);
        state.SetInput(updated);
        state.History.ResetNavigation();
        _lastSuggestedInput = string.Empty;
        this.RefreshIfNeeded(state);
    }

    private static void StepSelection(ChatPanelState state, int delta, int count)
    {
        if (count <= 0)
        {
            return;
        }

        int next = (((state.SelectedSuggestionIndex + delta) % count) + count) % count;
        state.SelectedSuggestionIndex = next;
        int scroll = state.SuggestionScrollOffset;
        if (next < scroll)
        {
            scroll = next;
        }
        else if (next >= scroll + ChatAutocompleteOverlay.MaxVisibleRows)
        {
            scroll = next - ChatAutocompleteOverlay.MaxVisibleRows + 1;
        }

        state.SuggestionScrollOffset = scroll;
    }
}
