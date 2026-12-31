// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>
/// What the active character marked on this client: favourite items, by item id, and pinned recipes. Both are kept in
/// the hero's file per character id and never reach the server.
/// </summary>
public sealed class CharacterMarks
{
    /// <summary>The most recipes one character pins.</summary>
    public const int MaxPins = 3;

    private readonly HashSet<uint> _unsavedFavorites = [];
    private readonly List<uint> _unsavedPins = [];
    private HeroStore? _heroes;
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

    /// <summary>Shows the marks of <paramref name="characterId"/> kept in <paramref name="heroes"/>.</summary>
    public void Bind(HeroStore heroes, Guid characterId)
    {
        ArgumentNullException.ThrowIfNull(heroes);
        if (characterId == Guid.Empty || (ReferenceEquals(heroes, _heroes) && characterId == _characterId))
        {
            return;
        }

        _heroes = heroes;
        _characterId = characterId;
        _favorites = heroes.Favorites.TryGet(characterId, out HashSet<uint> favorites) ? favorites : [];
        _pins = heroes.Pins.TryGet(characterId, out List<uint> pins) ? pins : [];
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

        this.Version++;
        if (_heroes is not null)
        {
            _heroes.Favorites.Set(_characterId, _favorites);
            _heroes.Save(_heroes.Favorites, _characterId);
        }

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

        this.Version++;
        if (_heroes is not null)
        {
            _heroes.Pins.Set(_characterId, _pins);
            _heroes.Save(_heroes.Pins, _characterId);
        }

        return true;
    }
}
