// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players.Ports;

namespace Carbon.Application.World.Players.Economy;

/// <summary>Marks a bag that gave or took something that is saved apart from the character.</summary>
internal sealed class BagExchanges(ICharacterChanges changes, IExchangeMarks exchanges)
{
    /// <summary>The bag changed, and what it exchanged with is a chunk.</summary>
    public void WithChunkLocked(PlayerState state)
    {
        changes.MarkDirty(state, inventoryChanged: true);
        this.MarkLocked(state);
    }

    private void MarkLocked(PlayerState state) => exchanges.MarkExchanged(state.SourceCharacter.Id);
}
