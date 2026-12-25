// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Persistence;

namespace Carbon.Application.World.Players;

/// <summary>Marks a bag that gave or took something that is saved apart from the character.</summary>
internal sealed class BagExchanges(CharacterChanges changes, CharacterPersistenceService persistence)
{
    /// <summary>The bag changed, and what it exchanged with is a chunk.</summary>
    public void WithChunkLocked(PlayerState state)
    {
        changes.MarkDirty(state, inventoryChanged: true);
        this.MarkLocked(state);
    }

    /// <summary>The change itself is already marked.</summary>
    public void MarkLocked(PlayerState state) => persistence.MarkExchanged(state.SourceCharacter.Id);
}
