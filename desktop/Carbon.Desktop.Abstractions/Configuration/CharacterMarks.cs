// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// What the active character marked on this client: favourite items, by item id, and pinned recipes. Both are kept in
/// the client settings per character id and never reach the server.
/// </summary>
public sealed class CharacterMarks
{
    /// <summary>The most recipes one character pins.</summary>
    public const int MaxPins = 3;

    private readonly HashSet<uint> _unsavedFavorites = [];
    private readonly List<uint> _unsavedPins = [];
    private UiSettings? _settings;
    private Guid _characterId;
    private HashSet<uint> _favorites;
    private List<uint> _pins;

    /// <summary>Initializes marks that are kept in memory until <see cref="Bind"/> names a character.</summary>
    public CharacterMarks()
    {
        _favorites = _unsavedFavorites;
        _pins = _unsavedPins;
    }

    /// <summary>Gets the favourite item ids.</summary>
    public IReadOnlySet<uint> Favorites => _favorites;

    /// <summary>Gets the pinned recipe ids, oldest first.</summary>
    public IReadOnlyList<uint> Pins => _pins;

    /// <summary>Gets a number that changes whenever a mark or the character does.</summary>
    public int Version { get; private set; }

    /// <summary>Shows the marks of <paramref name="characterId"/> stored in <paramref name="settings"/>.</summary>
    public void Bind(UiSettings settings, Guid characterId)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (characterId == Guid.Empty || (ReferenceEquals(settings, _settings) && characterId == _characterId))
        {
            return;
        }

        _settings = settings;
        _characterId = characterId;
        string key = characterId.ToString("n");
        _favorites = settings.FavoriteItems.TryGetValue(key, out HashSet<uint>? favorites) ? favorites : [];
        _pins = settings.PinnedRecipes.TryGetValue(key, out List<uint>? pins) ? pins : [];
        this.Version++;
    }

    /// <summary>Gets whether <paramref name="itemId"/> is a favourite.</summary>
    public bool IsFavorite(uint itemId) => _favorites.Contains(itemId);

    /// <summary>Marks or unmarks <paramref name="itemId"/> and saves. Returns whether it is a favourite now.</summary>
    public bool ToggleFavorite(uint itemId)
    {
        bool added = _favorites.Add(itemId);
        if (!added)
        {
            _ = _favorites.Remove(itemId);
        }

        this.Save();
        return added;
    }

    /// <summary>Gets whether <paramref name="recipeId"/> is pinned.</summary>
    public bool IsPinned(uint recipeId) => _pins.Contains(recipeId);

    /// <summary>
    /// Pins or unpins <paramref name="recipeId"/> and saves. Returns <see langword="false"/>, changing nothing, when it is
    /// not pinned and <see cref="MaxPins"/> recipes already are.
    /// </summary>
    public bool TryTogglePin(uint recipeId)
    {
        if (!_pins.Remove(recipeId))
        {
            if (_pins.Count >= MaxPins)
            {
                return false;
            }

            _pins.Add(recipeId);
        }

        this.Save();
        return true;
    }

    private void Save()
    {
        this.Version++;
        if (_settings is null)
        {
            return;
        }

        string key = _characterId.ToString("n");
        _settings.FavoriteItems[key] = _favorites;
        _settings.PinnedRecipes[key] = _pins;
        _settings.Save();
    }
}
