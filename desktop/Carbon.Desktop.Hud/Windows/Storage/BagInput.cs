// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Desktop.Hud.Windows.PlayerTabs;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows.Storage;

/// <summary>
/// The order in which the bag's page takes a frame: its open question, the creative catalog, the buttons, the slots, and
/// last the drop key over a carried stack.
/// </summary>
internal sealed class BagInput
{
    private readonly InventoryTab _tab;
    private readonly BagRequests _requests;
    private readonly BagQuestionInput _question;
    private readonly CatalogGestures _catalog;
    private readonly BagButtonClicks _buttons;

    public BagInput(InventoryTab tab, ToastFeedWidget toasts)
    {
        _tab = tab;
        _requests = new BagRequests(tab.Question, tab.Marks, toasts);
        this.Drag = new BagDrag(tab, _requests, toasts);
        _question = new BagQuestionInput(tab.Widget.Question, _requests);
        _catalog = new CatalogGestures(tab, this.Drag, _requests);
        _buttons = new BagButtonClicks(tab, this.Drag, _requests, toasts);
    }

    /// <summary>Gets the presses on the slots and the carried stack.</summary>
    public BagDrag Drag { get; }

    public void Handle(IWorldCombatView combat, IWorldInventoryView inventory, IBagRequests bag, IChestSession storage, in HudWindowInput input)
    {
        if (!_question.Handle(inventory, bag, in input) &&
            !(combat.IsLocalPlayerCreative && _catalog.TryHandle(inventory, bag, in input)) &&
            !_buttons.TryHandle(combat, inventory, bag, storage, in input))
        {
            this.Drag.Handle(inventory, bag, in input);
        }

        if (input.Drop)
        {
            this.DropOne(inventory, bag);
        }
    }

    /// <summary>Takes a number key over the catalog or a slot, the point in canvas units; returns whether it was used.</summary>
    public bool TryTakeNumberKey(IWorldCombatView combat, IWorldInventoryView inventory, IBagRequests bag, byte hotbarIndex, bool shift,
        Vector2 mouse, int width, int height)
    {
        if (!_tab.IsShowing || width <= 0 || height <= 0)
        {
            return false;
        }

        if (combat.IsLocalPlayerCreative && !_tab.Creative.IsSurvivalTab &&
            _catalog.TryBindToHotbar(inventory, bag, hotbarIndex, shift, mouse, width, height))
        {
            return true;
        }

        return !_tab.Question.IsOpen && _tab.TryHitSlot(mouse, width, height, out ushort hovered) &&
            this.Drag.TryBindToHotbar(inventory, bag, hovered, hotbarIndex);
    }

    private void DropOne(IWorldInventoryView inventory, IBagRequests bag)
    {
        if (!_tab.IsShowing || _tab.CarriedSlot < 0 || _tab.Question.IsOpen)
        {
            return;
        }

        _ = _requests.Drop(inventory, bag, _tab.CarriedSlot, 1);
        Span<ItemSlot> after = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(after);
        if (_tab.CarriedSlot >= after.Length || after[_tab.CarriedSlot].Quantity <= 1)
        {
            this.Drag.PutDown();
        }
    }
}
