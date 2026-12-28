// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Permissions;

/// <summary>
/// The rights of a local world, which only its owner has (ADR-065, ADR-203 D4): the Allow Cheats toggle that changes the
/// owner's effective role, and who the owner is.
/// </summary>
public interface ISingleplayerCheatsOverride
{
    /// <summary>Gets whether Allow Cheats is currently enabled for singleplayer sessions.</summary>
    bool IsSingleplayerAllowCheatsEnabled => false;

    /// <summary>Gets whether <paramref name="connectionId"/> is signed in as the owner of the local world.</summary>
    bool IsOwner(ulong connectionId);

    /// <summary>Updates the live singleplayer Allow Cheats override and appends affected connection IDs.</summary>
    int SetSingleplayerAllowCheats(bool allowCheats, List<ulong> affectedConnections);
}
