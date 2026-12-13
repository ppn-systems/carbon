// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Permissions;

/// <summary>
/// Live singleplayer runtime toggle overriding the local session's effective RBAC role when Allow Cheats changes (ADR-065).
/// </summary>
public interface ISingleplayerCheatsOverride
{
    /// <summary>Gets whether Allow Cheats is currently enabled for singleplayer sessions.</summary>
    bool IsSingleplayerAllowCheatsEnabled => false;

    /// <summary>Updates the live singleplayer Allow Cheats override and appends affected connection IDs.</summary>
    int SetSingleplayerAllowCheats(bool allowCheats, List<ulong> affectedConnections);
}
