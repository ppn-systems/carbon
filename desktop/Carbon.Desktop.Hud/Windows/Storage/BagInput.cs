// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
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

    public void Handle(IWorldSession session, in HudWindowInput input)
    {
        if (!_question.Handle(session, in input) &&
            !(session.IsLocalPlayerCreative && _catalog.TryHandle(session, in input)) &&
            !_buttons.TryHandle(session, in input))
        {
            this.Drag.Handle(session, in input);
        }

        if (input.Drop)
        {
            this.DropOne(session);
        }
    }

    /// <summary>Takes a number key over the catalog or a slot, the point in canvas units; returns whether it was used.</summary>
    public bool TryTakeNumberKey(IWorldSession session, byte hotbarIndex, bool shift, Vector2 mouse, int width, int height)
    {
        if (!_tab.IsShowing || width <= 0 || height <= 0)
        {
            return false;
        }

        if (session.IsLocalPlayerCreative && !_tab.Creative.IsSurvivalTab &&
            _catalog.TryBindToHotbar(session, hotbarIndex, shift, mouse, width, height))
        {
            return true;
        }

        return !_tab.Question.IsOpen && _tab.TryHitSlot(mouse, width, height, out ushort hovered) &&
            this.Drag.TryBindToHotbar(session, hovered, hotbarIndex);
    }

    private void DropOne(IWorldSession session)
    {
        if (!_tab.IsShowing || _tab.CarriedSlot < 0 || _tab.Question.IsOpen)
        {
            return;
        }

        _ = _requests.Drop(session, session.Bag, _tab.CarriedSlot, 1);
        Span<ItemSlot> after = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(after);
        if (_tab.CarriedSlot >= after.Length || after[_tab.CarriedSlot].Quantity <= 1)
        {
            this.Drag.PutDown();
        }
    }
}
