// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Codex;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;

namespace Carbon.Application.World.Persistence;

/// <summary>What follows a change to a character: it is saved, the items held are discovered and the quest is read again.</summary>
internal sealed class CharacterChanges(
    Late<CharacterPersistenceService> persistence,
    WorldCodexCoordinator codex,
    Late<QuestService> quests) : ICharacterChanges
{
    /// <inheritdoc/>
    public void MarkDirty(PlayerState state, bool inventoryChanged = true)
    {
        persistence.Value.MarkDirty(state, inventoryChanged);
        if (inventoryChanged)
        {
            codex.RecordInventoryItemsLocked(state);
        }

        quests.Value.RefreshQuestLocked(state);
    }

    /// <inheritdoc/>
    public void MarkExchanged(PlayerState state) => persistence.Value.MarkExchanged(state.SourceCharacter.Id);
}
