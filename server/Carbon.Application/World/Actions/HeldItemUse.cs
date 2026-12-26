// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Actions;

/// <summary>
/// What goes with using an item from the bag: others see it used, the changed slot is sent, and the item counts as
/// discovered. Called only under the world lock.
/// </summary>
internal sealed class HeldItemUse(
    PlayerActs acts,
    WorldTables tables,
    BagReplicator replicator,
    CodexDiscoveries codex,
    ICharacterChanges characters)
{
    private readonly PlayerActs _acts = acts ?? throw new ArgumentNullException(nameof(acts));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly BagReplicator _replicator = replicator ?? throw new ArgumentNullException(nameof(replicator));
    private readonly CodexDiscoveries _codex = codex ?? throw new ArgumentNullException(nameof(codex));
    private readonly ICharacterChanges _characters = characters ?? throw new ArgumentNullException(nameof(characters));

    /// <summary>Shows the use of <paramref name="held"/>, aimed where the click was.</summary>
    public void Show(PlayerState state, in ItemSlot held, bool isMeal)
    {
        ItemRules rules = _tables.ItemRules;
        _ = rules.Items.TryGet(held.ItemId, out ItemArchetype? item);
        _ = rules.ItemCatalog.TryGet(held.ItemId, out ItemCatalogEntry? entry);
        _acts.Tell(state, ItemActRules.OfHeld(item, entry, isMeal), state.PendingAttackAim, (ushort)held.ItemId);
    }

    /// <summary>Takes one from the slot in hand and sends the slot; false when the slot held nothing.</summary>
    public bool TryTakeOne(PlayerState state)
    {
        if (!state.Inventory.TryConsumeOne(state.Session.SelectedHotbarSlot, out _))
        {
            return false;
        }

        this.StageSlot(state, state.Session.SelectedHotbarSlot);
        return true;
    }

    /// <summary>Sends the owner a slot the use changed.</summary>
    public void StageSlot(PlayerState state, ushort slotIndex) => _replicator.StageSlot(state, slotIndex);

    /// <summary>Records the item in the codex and marks the character for saving.</summary>
    public void Used(PlayerState state, uint itemId, bool inventoryChanged)
    {
        _codex.RecordItemDiscoveredLocked(state, itemId);
        _characters.MarkDirty(state, inventoryChanged);
    }
}
