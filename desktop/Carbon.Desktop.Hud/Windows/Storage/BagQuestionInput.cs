// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows.Storage;

/// <summary>The input of the bag's open question (split, drop, destroy, clear): its buttons, held steps and Enter.</summary>
internal sealed class BagQuestionInput(InventoryQuestion question, BagRequests requests)
{
    private readonly KeyRepeat _stepRepeat = new();

    /// <summary>Takes this frame's input; returns <see langword="true"/> when a question was open and used the frame.</summary>
    public bool Handle(IWorldSession session, in HudWindowInput input)
    {
        InventoryDialogState dialog = question.State;
        this.RepeatStep(in input);
        if (!dialog.IsOpen)
        {
            return false;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        if (dialog.SlotIndex < 0 || dialog.SlotIndex >= slots.Length || dialog.IsStale(in slots[dialog.SlotIndex]))
        {
            dialog.Close();
            return true;
        }

        InventoryDialogButton button = input.LeftPressed
            ? question.HitTest(input.Mouse, input.ViewportWidth, input.ViewportHeight)
            : InventoryDialogButton.Body;

        // Enter confirms a split; dropping destroys, so it takes the button focused (which arrives as a click).
        if (input.Confirm && dialog.Kind == InventoryDialogKind.Split)
        {
            button = InventoryDialogButton.Confirm;
        }

        this.Answer(session, button, in input);
        return true;
    }

    private void Answer(IWorldSession session, InventoryDialogButton button, in HudWindowInput input)
    {
        InventoryDialogState dialog = question.State;
        switch (button)
        {
            case InventoryDialogButton.Minus:
                dialog.Adjust(input.Shift ? -10 : -1);
                break;
            case InventoryDialogButton.Plus:
                dialog.Adjust(input.Shift ? 10 : 1);
                break;
            case InventoryDialogButton.Confirm:
                ushort slot = (ushort)dialog.SlotIndex;
                _ = dialog.Kind switch
                {
                    InventoryDialogKind.Split => session.Bag.TrySplitInventorySlot(slot, dialog.Quantity),
                    InventoryDialogKind.ConfirmDrop => session.Bag.TryDropInventoryItem(slot, dialog.Quantity),
                    InventoryDialogKind.ConfirmDestroy => session.Bag.TryDestroyInventoryItem(slot, 0),
                    InventoryDialogKind.ConfirmClearBag => requests.SendClear(session.Bag),
                    InventoryDialogKind.None or _ => false,
                };
                dialog.Close();
                break;
            case InventoryDialogButton.Cancel:
            case InventoryDialogButton.None when input.LeftPressed:
                dialog.Close();
                break;
            case InventoryDialogButton.None:
            case InventoryDialogButton.Body:
            default:
                break;
        }
    }

    // The split's minus or plus repeats while it is held, with the times of a held key.
    private void RepeatStep(in HudWindowInput input)
    {
        InventoryDialogButton held = input.LeftHeld && question.State.Kind == InventoryDialogKind.Split
            ? question.HitTest(input.Mouse, input.ViewportWidth, input.ViewportHeight)
            : InventoryDialogButton.None;
        bool onStep = held is InventoryDialogButton.Minus or InventoryDialogButton.Plus;
        if (_stepRepeat.Step(input.LeftPressed, onStep, input.Dt) && onStep)
        {
            int step = input.Shift ? UiStepper.ShiftStep : 1;
            question.State.Adjust(held == InventoryDialogButton.Plus ? step : -step);
        }
    }
}
