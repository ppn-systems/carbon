// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Identity.Characters;

namespace Carbon.Application.World.Players.Gear;

/// <summary>Changes the look of a character who is already in the world, with what the race brings. Under the world lock.</summary>
internal sealed class LookChange(
    LookChoice looks,
    WorldTables tables,
    DerivedStats derived,
    ICharacterChanges changes)
{
    /// <summary>Applies <paramref name="look"/> when the server allows it.</summary>
    public void ApplyLocked(PlayerState state, CharacterLook? look)
    {
        CharacterRecord record = state.SourceCharacter;
        if (looks.TryApply(ref record, look))
        {
            state.SourceCharacter = record;
            state.RaceModifiers = tables.Races.GetStatModifiers(record.Look);
            derived.Recompute(state);
            changes.MarkDirty(state, inventoryChanged: false);
        }
    }
}
