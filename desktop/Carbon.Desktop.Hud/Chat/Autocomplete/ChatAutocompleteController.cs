// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>
/// Manages chat slash-command autocomplete state, live player/catalog aggregation, keyboard stepping,
/// mouse selection, and overlay rendering separately from <see cref="ChatPanelWidget"/> (ADR-065).
/// </summary>
internal sealed class ChatAutocompleteController
{
    private readonly List<string> _chatPlayers = new(16);
    private readonly List<string> _mergedPlayers = new(32);
    private readonly List<string> _scratchPlayers = new(32);
    private readonly List<string> _itemCodes = new(64);
    private readonly List<string> _enchantmentCodes = new(32);
    private readonly List<string> _statusEffectKeys = new(16);
    private readonly List<CommandSuggestion> _suggestions = new(16);

    private ItemCatalog? _cachedItemCatalog;
    private EnchantmentCatalog? _cachedEnchantmentCatalog;
    private StatusEffectCatalog? _cachedStatusEffectCatalog;
    private IReadOnlyList<string> _cachedMonsterIds = [];
    private IReadOnlyList<string> _cachedWorldIds = [];

    private IReadOnlyList<CommandTreeEntry> _availableCommands = [];
    private IReadOnlyList<CommandTreeEntry>? _lastSuggestedCommands;
    private string _syntaxHint = string.Empty;
    private string _lastSuggestedInput = string.Empty;
    private int _lastCommandCount = -1;
    private int _contextVersion;
    private int _lastContextVersion = -1;
    private int _selectedIndex;
    private int _scrollOffset;

    /// <summary>Gets the active completion suggestions (tests).</summary>
    internal IReadOnlyList<CommandSuggestion> Suggestions => _suggestions;

    /// <summary>Gets whether the popup has active suggestions or syntax hints for the current typing state.</summary>
    internal bool IsActive(ChatPanelState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.IsTyping && state.Input.StartsWith('/');
    }

    /// <summary>Updates the synced server command list.</summary>
    internal void SyncSessionCommands(IReadOnlyList<CommandTreeEntry> availableCommands) =>
        _availableCommands = availableCommands ?? [];

    /// <summary>
    /// Refreshes cached argument catalogs and live player names (local character, AoI players, online friends/guild,
    /// and chat senders) without allocating per frame.
    /// </summary>
    internal void SyncCompletionSources(IWorldReadModel? world, ISocialSession? social)
    {
        bool dirty = false;

        ItemCatalog? itemCatalog = world?.Items?.Rules?.ItemCatalog;
        if (!ReferenceEquals(itemCatalog, _cachedItemCatalog))
        {
            _cachedItemCatalog = itemCatalog;
            if (itemCatalog is not null)
            {
                CommandArgumentCatalog.CollectItemCodes(itemCatalog, _itemCodes);
            }
            else
            {
                _itemCodes.Clear();
            }

            dirty = true;
        }

        EnchantmentCatalog? enchantCatalog = world?.Items?.Rules?.Enchantments;
        if (!ReferenceEquals(enchantCatalog, _cachedEnchantmentCatalog))
        {
            _cachedEnchantmentCatalog = enchantCatalog;
            if (enchantCatalog is not null)
            {
                CommandArgumentCatalog.CollectEnchantmentCodes(enchantCatalog, _enchantmentCodes);
            }
            else
            {
                _enchantmentCodes.Clear();
            }

            dirty = true;
        }

        StatusEffectCatalog? statusCatalog = world?.StatusEffectDefinitions;
        if (!ReferenceEquals(statusCatalog, _cachedStatusEffectCatalog))
        {
            _cachedStatusEffectCatalog = statusCatalog;
            if (statusCatalog is not null)
            {
                CommandArgumentCatalog.CollectStatusEffectKeys(statusCatalog, _statusEffectKeys);
            }
            else
            {
                _statusEffectKeys.Clear();
            }

            dirty = true;
        }

        IReadOnlyList<string> monsterIds = world?.MonsterIds ?? [];
        if (!ReferenceEquals(monsterIds, _cachedMonsterIds))
        {
            _cachedMonsterIds = monsterIds;
            dirty = true;
        }

        IReadOnlyList<string> worldIds = world?.KnownWorldIds ?? [];
        if (!ReferenceEquals(worldIds, _cachedWorldIds))
        {
            _cachedWorldIds = worldIds;
            dirty = true;
        }

        _scratchPlayers.Clear();
        if (world is not null)
        {
            _ = AddUniquePlayerCandidate(_scratchPlayers, world.ActiveCharacterName);
            if (world.RemoteEntities is { } remote)
            {
                for (int i = 0; i < remote.Count; i++)
                {
                    if (remote[i].Kind == EntityKind.Player)
                    {
                        _ = AddUniquePlayerCandidate(_scratchPlayers, remote[i].Name);
                    }
                }
            }
        }

        if (social?.Snapshot is { } snapshot)
        {
            if (snapshot.Friends is { } friends)
            {
                for (int i = 0; i < friends.Count; i++)
                {
                    if (friends[i].Online)
                    {
                        _ = AddUniquePlayerCandidate(_scratchPlayers, friends[i].Name);
                    }
                }
            }

            if (snapshot.Members is { } members)
            {
                for (int i = 0; i < members.Count; i++)
                {
                    if (members[i].Online)
                    {
                        _ = AddUniquePlayerCandidate(_scratchPlayers, members[i].Name);
                    }
                }
            }
        }

        for (int i = 0; i < _chatPlayers.Count; i++)
        {
            _ = AddUniquePlayerCandidate(_scratchPlayers, _chatPlayers[i]);
        }

        if (!ListsEqualOrdinal(_mergedPlayers, _scratchPlayers))
        {
            _mergedPlayers.Clear();
            for (int i = 0; i < _scratchPlayers.Count; i++)
            {
                _mergedPlayers.Add(_scratchPlayers[i]);
            }

            dirty = true;
        }

        if (dirty)
        {
            _contextVersion++;
        }
    }

    /// <summary>Records an active player name seen in chat for Tab/argument completion.</summary>
    internal void RecordKnownPlayer(string senderName)
    {
        if (!IsValidPlayerSender(senderName))
        {
            return;
        }

        for (int i = 0; i < _chatPlayers.Count; i++)
        {
            if (string.Equals(_chatPlayers[i], senderName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        if (_chatPlayers.Count >= 64)
        {
            _chatPlayers.RemoveAt(0);
        }

        _chatPlayers.Add(senderName);
        if (AddUniquePlayerCandidate(_mergedPlayers, senderName))
        {
            _contextVersion++;
        }
    }

    /// <summary>Recomputes suggestions only when the input text, command list, or completion context changed.</summary>
    internal void RefreshIfNeeded(ChatPanelState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!state.IsTyping || !state.Input.StartsWith('/'))
        {
            _suggestions.Clear();
            _syntaxHint = string.Empty;
            _lastSuggestedInput = string.Empty;
            _selectedIndex = 0;
            _scrollOffset = 0;
            return;
        }

        if (string.Equals(_lastSuggestedInput, state.Input, StringComparison.Ordinal) &&
            ReferenceEquals(_lastSuggestedCommands, _availableCommands) &&
            _lastCommandCount == _availableCommands.Count &&
            _lastContextVersion == _contextVersion)
        {
            return;
        }

        if (!string.Equals(_lastSuggestedInput, state.Input, StringComparison.Ordinal))
        {
            _selectedIndex = 0;
            _scrollOffset = 0;
        }

        CommandCompletionContext context = new(
            _mergedPlayers,
            _itemCodes,
            _statusEffectKeys,
            _enchantmentCodes,
            _cachedMonsterIds,
            _cachedWorldIds);
        CommandSuggestionProvider.Populate(state.Input, _availableCommands, in context, _suggestions, out _syntaxHint);
        _lastSuggestedInput = state.Input;
        _lastSuggestedCommands = _availableCommands;
        _lastCommandCount = _availableCommands.Count;
        _lastContextVersion = _contextVersion;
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

    /// <summary>Hit-tests a left click against the visible autocomplete popup and applies any clicked row.</summary>
    internal AutocompleteHitKind TryHandleClick(ChatPanelState state, in RectangleF panel, Vector2 mouse)
    {
        if (!this.IsActive(state))
        {
            return AutocompleteHitKind.Miss;
        }

        this.RefreshIfNeeded(state);
        int hit = ChatAutocompleteOverlay.HitTest(in panel, _syntaxHint, _suggestions, _scrollOffset, mouse);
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
            _syntaxHint,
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

        string updated = CommandSuggestionProvider.ApplySuggestion(state.Input, _suggestions[index]);
        state.SetInput(updated);
        state.History.ResetNavigation();
        _selectedIndex = 0;
        _scrollOffset = 0;
        _lastSuggestedInput = string.Empty;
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
        if (next < scroll)
        {
            scroll = next;
        }
        else if (next >= scroll + ChatAutocompleteOverlay.MaxVisibleRows)
        {
            scroll = next - ChatAutocompleteOverlay.MaxVisibleRows + 1;
        }

        _scrollOffset = scroll;
    }

    private static bool IsValidPlayerSender(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        ReadOnlySpan<char> trimmed = name.AsSpan().Trim();
        return trimmed.Length > 0 && !(trimmed[0] == '[' && trimmed[^1] == ']');
    }

    private static bool AddUniquePlayerCandidate(List<string> destination, string? candidate)
    {
        if (!IsValidPlayerSender(candidate))
        {
            return false;
        }

        for (int i = 0; i < destination.Count; i++)
        {
            if (string.Equals(destination[i], candidate, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        destination.Add(candidate!);
        return true;
    }

    private static bool ListsEqualOrdinal(List<string> a, List<string> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }

        for (int i = 0; i < a.Count; i++)
        {
            if (!string.Equals(a[i], b[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}
