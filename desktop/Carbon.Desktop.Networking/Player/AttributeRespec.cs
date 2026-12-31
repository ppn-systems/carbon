// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Networking.Player;

/// <summary>Resetting the spent attributes: whether there is anything to reset, what it takes and what comes back.</summary>
internal sealed class AttributeRespec
{
    private readonly ReplicatedWorld _world;
    private readonly LocalPlayerState _local;
    private readonly SyncedProgressionConfig _progression;
    private readonly InventoryBag _bag;
    private readonly SyncedItemCatalog _items;
    private readonly GameplayCommandSender _commands;
    private readonly SessionFeedback _feedback;

    /// <summary>Initializes the respec.</summary>
    public AttributeRespec(
        ReplicatedWorld world,
        LocalPlayerState local,
        SyncedProgressionConfig progression,
        InventoryBag bag,
        SyncedItemCatalog items,
        GameplayCommandSender commands,
        SessionFeedback feedback)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _progression = progression ?? throw new ArgumentNullException(nameof(progression));
        _bag = bag ?? throw new ArgumentNullException(nameof(bag));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    }

    /// <summary>Asks for the reset, or says why there is none; the caller has checked that a request can be sent.</summary>
    public bool TrySend()
    {
        ulong refundedPotential;
        lock (_world.Gate)
        {
            if (_local.Growth.Progression.GetTotalSpentAttributePoints() == 0)
            {
                _feedback.Notices.Add(HudNotice.Warning(GameText.Get("character.respec_nothing_to_reset")));
                return false;
            }

            bool isCreative = _local.Growth.IsCreative;
            if (!isCreative && !this.HasElixirLocked())
            {
                _feedback.Notices.Add(HudNotice.Warning(GameText.Get("character.respec_need_elixir")));
                return false;
            }

            refundedPotential = _progression.Current?.AttributeSteps.ComputeTotalSpentPotential(_local.Growth.Progression.AttributePoints) ?? 0UL;
            _feedback.Notices.Add(HudNotice.Info(GameText.Format(
                "character.respec_sent",
                new TextArg("tn", refundedPotential))));
        }

        _ = _commands.SendCharacterRespecAsync();
        return true;
    }

    // An elixir that resets attributes, anywhere in the bag or hotbar (ADR-081).
    private bool HasElixirLocked()
    {
        foreach (ItemSlot slot in _bag.Container.Slots[..Math.Min(PlayerInventoryLayout.BagLimit, _bag.Container.Capacity)])
        {
            if (!slot.IsEmpty && _items.Rules.Items.TryGet(slot.ItemId, out ItemArchetype? def) && def.ResetsAttributes)
            {
                return true;
            }
        }

        return false;
    }
}
