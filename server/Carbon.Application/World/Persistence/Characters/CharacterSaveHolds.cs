// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Players.Ports;

namespace Carbon.Application.World.Persistence.Characters;

/// <summary>
/// Which characters this world may not write now, and which it alone may write. There is one per world: the ledger of all
/// worlds knows an owner by this object. Call under the world lock.
/// </summary>
internal sealed class CharacterSaveHolds(CharacterWriteLedger writes) : ISaveHolds
{
    /// <summary>Characters whose saves wait for a guild vault commit (ADR-085).</summary>
    private readonly HashSet<Guid> _held = [];

    /// <summary>Stops handing this character to the store until <see cref="Release"/>.</summary>
    public void Hold(Guid characterId) => _ = _held.Add(characterId);

    /// <summary>Lets the character be saved again.</summary>
    public void Release(Guid characterId) => _ = _held.Remove(characterId);

    /// <summary>Gets whether the character's saves are held.</summary>
    public bool IsHeld(Guid characterId) => _held.Contains(characterId);

    /// <summary>This world alone may save the character, with its plots, until <see cref="Settle"/>.</summary>
    public void Owe(Guid characterId) => writes.Owe(characterId, this);

    /// <summary>The owed save is committed.</summary>
    public void Settle(Guid characterId) => writes.Settle(characterId);

    /// <summary>Gets whether the character's saves are held here or another world has to save it first.</summary>
    public bool IsHeldOrOwedElsewhere(Guid characterId) => _held.Contains(characterId) || writes.IsOwedElsewhere(characterId, this);
}
