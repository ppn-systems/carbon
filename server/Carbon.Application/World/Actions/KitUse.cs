// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Core;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Actions;

/// <summary>
/// A placeable kit or sapling in the hand: it takes the wait of a swing, whether or not anything is put down. Called only
/// under the world lock.
/// </summary>
internal sealed class KitUse(SwingCadence cadence, HandPlacement placement, HeldItemUse use, WorldTables tables)
{
    private readonly SwingCadence _cadence = cadence ?? throw new ArgumentNullException(nameof(cadence));
    private readonly HandPlacement _placement = placement ?? throw new ArgumentNullException(nameof(placement));
    private readonly HeldItemUse _use = use ?? throw new ArgumentNullException(nameof(use));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));

    /// <summary>Returns whether the item is a kit, and so the press went to it.</summary>
    public bool TryUse(PlayerState state, in ItemSlot held)
    {
        if (held.Quantity <= 0 ||
            !_tables.ItemRules.Items.TryGet(held.ItemId, out ItemArchetype? kit) ||
            kit.Category != ItemCategory.Placeable)
        {
            return false;
        }

        _cadence.Start(state);
        if (_placement.Place(state, kit))
        {
            _use.Show(state, in held, isMeal: false);
        }

        return true;
    }
}
