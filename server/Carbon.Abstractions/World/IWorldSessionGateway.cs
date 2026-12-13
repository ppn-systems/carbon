// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;

namespace Carbon.Abstractions.World;

/// <summary>
/// Role-segregated session entry, teardown, and pending character snapshot port consumed by identity handlers (ISP).
/// </summary>
public interface IWorldSessionGateway
{
    /// <summary>Gets the world generation seed.</summary>
    ulong WorldSeed { get; }

    /// <summary>Gets the tile size in world units.</summary>
    float TileSize { get; }

    /// <summary>Gets the macro terrain frequency.</summary>
    float Frequency { get; }

    /// <summary>Gets the default safe starter spawn world position.</summary>
    Vector2 DefaultSpawnWorldPosition { get; }

    /// <summary>Returns whether any player belonging to <paramref name="accountId"/> is currently active in the world (ADR-075).</summary>
    bool IsAccountOnline(Guid accountId);

    /// <summary>Spawns the selected character into the authoritative simulation and binds the session to <paramref name="connectionId"/>.</summary>
    EnterWorldOutcome TryEnterWorld(ulong connectionId, CharacterRecord character);

    /// <summary>Computes the progression zone tier at the given world-unit coordinates.</summary>
    byte GetZoneTier(float positionX, float positionY);

    /// <summary>Removes the session bound to <paramref name="connectionId"/> and despawns its entity.</summary>
    bool LeaveWorld(ulong connectionId);

    /// <summary>
    /// Retrieves the latest unflushed in-memory <see cref="CharacterRecord"/> for <paramref name="characterId"/>
    /// (active session or pending dirty cache) to prevent stale DB reads during write-behind flush windows.
    /// </summary>
    bool TryGetPendingCharacterSnapshot(Guid characterId, out CharacterRecord? character);

    /// <summary>
    /// Resets AoI visibility tracking for <paramref name="connectionId"/> so every entity currently in view
    /// re-emits <c>EntitySpawn</c> on the next fixed tick.
    /// </summary>
    void RefreshPlayerVisibility(ulong connectionId) { }
}
