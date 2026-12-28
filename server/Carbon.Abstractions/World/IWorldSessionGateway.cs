// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;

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

    /// <summary>
    /// Spawns the selected character into the authoritative simulation and binds the session to <paramref name="connectionId"/>.
    /// Every other session of the character ends in the same step, and the newest unsaved state wins over
    /// <paramref name="character"/>. A valid <paramref name="look"/> is put on that state and saved with it.
    /// </summary>
    /// <returns>
    /// <see cref="Carbon.Contracts.Common.OpStatus.Conflict"/> when a commit holds the character, or when a save finished
    /// after <paramref name="saveStamp"/> was taken, so the row read since may be stale: read it again.
    /// </returns>
    EnterWorldOutcome TryEnterWorld(ulong connectionId, CharacterRecord character, CharacterLook? look = null, long? saveStamp = null);

    /// <summary>Gets a mark to take before reading a character's row, for <see cref="TryEnterWorld"/>.</summary>
    long GetCharacterSaveStamp(Guid characterId);

    /// <summary>Computes the progression zone tier at the given world-unit coordinates.</summary>
    byte GetZoneTier(float positionX, float positionY);

    /// <summary>
    /// Removes the session bound to <paramref name="connectionId"/> and despawns its entity. A player in combat stays in
    /// the world for a while first (ADR-124 D5), until <see cref="TryEnterWorld"/> takes it over or its time is up.
    /// </summary>
    bool LeaveWorld(ulong connectionId);

    /// <summary>
    /// Takes the hero of a local world's owner out of the world so that another can be played (ADR-204 D3), saving it as
    /// on leaving. Refused in a fight, a rift or the tower, and while anybody else is in any world.
    /// </summary>
    /// <returns>As <c>LeaveHero</c> says.</returns>
    OpStatus LeaveForAnotherHero(ulong connectionId);

    /// <summary>
    /// Retrieves the latest unflushed in-memory <see cref="CharacterRecord"/> for <paramref name="characterId"/>
    /// (active session or pending dirty cache) to prevent stale DB reads during write-behind flush windows.
    /// </summary>
    bool TryGetPendingCharacterSnapshot(Guid characterId, out CharacterRecord? character);
}
