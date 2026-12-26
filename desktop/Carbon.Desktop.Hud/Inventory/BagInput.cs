// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Windows;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Inventory;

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

    private void DropOne(IWorldSession session)
    {
        if (!_tab.IsShowing || _tab.CarriedSlot < 0 || _tab.Question.IsOpen)
        {
            return;
        }

        _ = _requests.Drop(session, _tab.CarriedSlot, 1);
        Span<ItemSlot> after = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(after);
        if (_tab.CarriedSlot >= after.Length || after[_tab.CarriedSlot].Quantity <= 1)
        {
            this.Drag.PutDown();
        }
    }
}
