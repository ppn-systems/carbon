// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Gear;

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

    /// <summary>Gets the consumable in <paramref name="held"/>, when there is one.</summary>
    public bool TryGetConsumable(in ItemSlot held, [NotNullWhen(true)] out ItemArchetype? item)
    {
        item = null;
        return !held.IsEmpty && held.Quantity > 0 &&
            _tables.ItemRules.Items.TryGet(held.ItemId, out item) &&
            item.Category == ItemCategory.Consumable;
    }

    /// <summary>Shows the use of <paramref name="held"/> as the act its kind of item asks for.</summary>
    public void Show(PlayerState state, in ItemSlot held, bool isMeal)
    {
        ItemRules rules = _tables.ItemRules;
        _ = rules.Items.TryGet(held.ItemId, out ItemArchetype? item);
        _ = rules.ItemCatalog.TryGet(held.ItemId, out ItemCatalogEntry? entry);
        this.Show(state, ItemActRules.OfHeld(item, entry, isMeal), in held);
    }

    /// <summary>Shows <paramref name="act"/> with the held item, aimed where the click was.</summary>
    public void Show(PlayerState state, PlayerAct act, in ItemSlot held) =>
        _acts.Tell(state, act, state.PendingAttackAim, (ushort)held.ItemId);

    /// <summary>Takes one from the slot in hand and sends the slot; false when the slot held nothing.</summary>
    public bool TryTakeOne(PlayerState state)
    {
        if (!state.Inventory.TryConsumeOne(state.Session.SelectedHotbarSlot, out _))
        {
            return false;
        }

        _replicator.StageSlot(state, state.Session.SelectedHotbarSlot);
        return true;
    }

    /// <summary>Records the item in the codex and marks the character for saving.</summary>
    public void Used(PlayerState state, uint itemId, bool inventoryChanged)
    {
        _codex.RecordItemDiscoveredLocked(state, itemId);
        _characters.MarkDirty(state, inventoryChanged);
    }
}
