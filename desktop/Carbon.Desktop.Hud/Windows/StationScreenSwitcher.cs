// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;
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
    private readonly IWorldSession _session;
    private readonly ItemSlot[] _bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];

    public StationScreenSwitcher(StationSwitch buttons, PlayerWindow player, CraftingTab crafting, ForgeWindow forge, RepairWindow repair,
        IWorldSession session)
    {
        _session = session;
        ArgumentNullException.ThrowIfNull(buttons);
        _player = player;
        _crafting = crafting;
        _forge = forge;
        _repair = repair;
        buttons.Chosen += this.Switch;
    }

    private void Switch(StationScreen from, StationScreen to)
    {
        IWorldSession session = _session;
        uint item = this.ChosenItem(from, session);
        switch (to)
        {
            case StationScreen.Craft:
                _player.OpenCraftingAt(station: null);
                if (item != 0U)
                {
                    _crafting.ShowRecipeOf(session, item);
                }

                break;
            case StationScreen.Enhance:
                if (_forge.TryOpen(session) && item != 0U)
                {
                    _forge.Choose(session, item);
                }

                break;
            case StationScreen.Repair:
            default:
                _repair.OpenBest();
                if (item != 0U)
                {
                    _repair.State.Choose(session, item);
                }

                break;
        }
    }

    // The item code the shown window holds, or 0.
    private uint ChosenItem(StationScreen shown, IWorldInventoryView session)
    {
        if (shown == StationScreen.Craft)
        {
            return _crafting.ChosenItem(session);
        }

        int slot = shown == StationScreen.Enhance ? _forge.ResolveTargetSlot(session) : _repair.State.SelectedSlot;
        session.CopyInventorySlots(_bag);
        return slot >= 0 && slot < _bag.Length && !_bag[slot].IsEmpty ? _bag[slot].ItemId : 0U;
    }
}
