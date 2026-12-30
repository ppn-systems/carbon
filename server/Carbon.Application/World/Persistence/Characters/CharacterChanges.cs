// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Codex;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Quests;

namespace Carbon.Application.World.Persistence.Characters;

/// <summary>What follows a change to a character: it is saved, the items held are discovered and the quest is read again.</summary>
internal sealed class CharacterChanges(
    CharacterExchanges exchanges,
    CodexDiscoveries codex,
    QuestGoals quests) : ICharacterChanges
{
    /// <inheritdoc/>
    public void MarkDirty(PlayerState state, bool inventoryChanged = true)
    {
        state.MarkDirty(inventoryChanged);
        if (inventoryChanged)
        {
            codex.RecordInventoryItemsLocked(state);
        }

        quests.RefreshLocked(state);
    }

    /// <inheritdoc/>
    public void MarkExchanged(PlayerState state) => exchanges.MarkExchanged(state.SourceCharacter.Id);
}
