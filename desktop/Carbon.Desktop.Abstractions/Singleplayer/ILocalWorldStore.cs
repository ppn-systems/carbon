// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Economy.Rules;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>
/// Manages local offline singleplayer worlds on disk (ADR-064).
/// </summary>
public interface ILocalWorldStore
{
    /// <summary>Lists all valid local worlds, ordered by most recently played first.</summary>
    IReadOnlyList<LocalWorldEntry> List();

    /// <summary>Creates and persists a new local world directory and metadata file.</summary>
    LocalWorldEntry Create(string name, ulong seed, bool allowCheats = false, GameMode defaultGameMode = GameMode.Survival, WorldRules? rules = null);

    /// <summary>Updates <see cref="LocalWorldEntry.LastPlayedUtc"/> to now and returns the updated entry.</summary>
    LocalWorldEntry TouchLastPlayed(string id);

    /// <summary>Updates editable metadata (name, cheat allowance, and optionally default game mode and rules) for the local world identified by <paramref name="id"/>.</summary>
    LocalWorldEntry Update(string id, string newName, bool allowCheats, GameMode? defaultGameMode = null, WorldRules? rules = null);

    /// <summary>Deletes the local world folder identified by <paramref name="id"/> if it exists.</summary>
    bool Delete(string id);
}
