// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Common;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>
/// Manages local offline singleplayer worlds on disk (ADR-064).
/// </summary>
public interface ILocalWorldStore
{
    /// <summary>Lists all valid local worlds, ordered by most recently played first.</summary>
    IReadOnlyList<LocalWorldEntry> List();

    /// <summary>Creates and persists a new local world directory and metadata file.</summary>
    LocalWorldEntry Create(string name, ulong seed, bool allowCheats = false, GameMode defaultGameMode = GameMode.Survival);

    /// <summary>Updates <see cref="LocalWorldEntry.LastPlayedUtc"/> to now and returns the updated entry.</summary>
    LocalWorldEntry TouchLastPlayed(string id);

    /// <summary>Renames the display name of the local world identified by <paramref name="id"/>.</summary>
    LocalWorldEntry Rename(string id, string newName);

    /// <summary>Updates editable metadata (name, cheat allowance, and optionally default game mode) for the local world identified by <paramref name="id"/>.</summary>
    LocalWorldEntry Update(string id, string newName, bool allowCheats, GameMode? defaultGameMode = null);

    /// <summary>Deletes the local world folder identified by <paramref name="id"/> if it exists.</summary>
    bool Delete(string id);
}
