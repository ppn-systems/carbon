// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.Configuration.Servers;

/// <summary>
/// Persists player-added multiplayer servers separately from the shipped server list (ADR-064).
/// </summary>
public interface IUserServerStore
{
    /// <summary>Loads saved user-added servers (empty list when missing or unreadable).</summary>
    IReadOnlyList<GameServer> Load();

    /// <summary>Replaces the saved user-added server list.</summary>
    /// <param name="servers">User-added servers to persist.</param>
    void Save(IReadOnlyList<GameServer> servers);

    /// <summary>Gets whether the last <see cref="Load"/> found a list it could not read.</summary>
    bool LoadFailed => false;
}
