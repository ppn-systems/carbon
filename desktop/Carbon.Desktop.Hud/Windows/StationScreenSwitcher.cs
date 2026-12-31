// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Economy.Stations;
using Carbon.Desktop.Hud.Windows.PlayerTabs;
using Carbon.Desktop.Hud.Windows.Stations;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>
/// Leads from one window of a station to another when the switch is pressed, and keeps the chosen item where both windows
/// can show it.
/// </summary>
internal sealed class StationScreenSwitcher
{
    private readonly PlayerWindow _player;
    private readonly CraftingTab _crafting;
    private readonly ForgeWindow _forge;
    private readonly RepairWindow _repair;
    private readonly IWorldInventoryView _inventory;
    private readonly ItemSlot[] _bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];

    public StationScreenSwitcher(StationSwitch buttons, PlayerWindow player, CraftingTab crafting, ForgeWindow forge, RepairWindow repair,
        IWorldInventoryView inventory)
    {
        _inventory = inventory;
        ArgumentNullException.ThrowIfNull(buttons);
        _player = player;
        _crafting = crafting;
        _forge = forge;
        _repair = repair;
        buttons.Chosen += this.Switch;
    }

    private void Switch(StationScreen from, StationScreen to)
    {
        uint item = this.ChosenItem(from);
        switch (to)
        {
            case StationScreen.Craft:
                _player.OpenCraftingAt(station: null);
                if (item != 0U)
                {
                    _crafting.ShowRecipeOf(item);
                }

                break;
            case StationScreen.Enhance:
                if (_forge.TryOpen() && item != 0U)
                {
                    _forge.Choose(item);
                }

                break;
            case StationScreen.Repair:
            default:
                _repair.OpenBest();
                if (item != 0U)
                {
                    _repair.State.Choose(_inventory, item);
                }

                break;
        }
    }

    // The item code the shown window holds, or 0.
    private uint ChosenItem(StationScreen shown)
    {
        if (shown == StationScreen.Craft)
        {
            return _crafting.ChosenItem();
        }

        int slot = shown == StationScreen.Enhance ? _forge.ResolveTargetSlot() : _repair.State.SelectedSlot;
        _inventory.CopyInventorySlots(_bag);
        return slot >= 0 && slot < _bag.Length && !_bag[slot].IsEmpty ? _bag[slot].ItemId : 0U;
    }
}
