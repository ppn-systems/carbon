// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.World;

/// <summary>Hears players entering and leaving the world (the chat roster, ADR-058). Called outside the world lock.</summary>
public interface IPlayerPresenceObserver
{
    /// <summary>A player entered the world, or moved to another zone (called again with the new network id).</summary>
    /// <param name="connectionId">The player's connection.</param>
    /// <param name="characterId">Character id.</param>
    /// <param name="characterName">Character name.</param>
    /// <param name="networkId">The player's entity network id.</param>
    /// <param name="power">Current character power (ADR-080).</param>
    /// <param name="classId">Character class id byte (ADR-066).</param>
    void OnPlayerEntered(ulong connectionId, Guid characterId, string characterName, ulong networkId, ulong power = 100UL, byte classId = 255);

    /// <summary>A player's power changed while online (ADR-080).</summary>
    /// <param name="connectionId">The player's connection.</param>
    /// <param name="characterId">Character id.</param>
    /// <param name="power">New character power.</param>
    void OnPlayerLevelChanged(ulong connectionId, Guid characterId, ulong power);

    /// <summary>A player left the world.</summary>
    /// <param name="connectionId">The player's connection.</param>
    void OnPlayerLeft(ulong connectionId);
}
