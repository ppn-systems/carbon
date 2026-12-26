// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Input;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Scenes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// Mouse and keyboard handling for the inventory tab of the player modal (ADR-020): click/hold drag-and-drop, quick
/// move, split/confirm dialogs, drop and destroy, sort, and hover-to-bind hotbar keys. Owns the carried-slot drag
/// state. Extracted from <see cref="WorldGameplayScene"/> (audit round 2, SRP-2); behaviour is unchanged.
/// </summary>
internal sealed class InventoryInputController
{
    private readonly IWorldSession _session;
    private readonly KeyRepeat _stepRepeat = new();
    private IInventoryInputHud? _hud;
    private int _carriedSlot = -1;
    private Vector2 _pressStartMousePos;
    private bool _isHoldDragging;

    public InventoryInputController(IWorldSession session) =>
        _session = session ?? throw new ArgumentNullException(nameof(session));

    /// <summary>Gets the bag slot picked up by the cursor, or <c>-1</c>.</summary>
    public int CarriedSlot => _carriedSlot;

    /// <summary>Binds the HUD the controller hit-tests and drives (<see langword="null"/> while the scene is unloaded).</summary>
    public void AttachHud(IInventoryInputHud? hud) => _hud = hud;

    public void HandleTabInput(in DesktopInputFrame input, int viewportWidth, int viewportHeight)
    {
        if (_hud is null)
        {
            return;
        }

        Vector2 mouseScreen = input.MouseScreenPosition;
        Span<ItemSlot> invSlots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(invSlots);

        if (this.HandleInventoryDialogInput(in input, invSlots, viewportWidth, viewportHeight))
        {
            return;
        }

        if (_carriedSlot < 0)
        {
            if (input.LeftClickPressed)
            {
                if (!_hud.IsPointInActiveModal(mouseScreen, viewportWidth, viewportHeight))
                {
                    _hud.ClosePlayerWindow();
                    return;
                }

                if (_hud.TryHitTestInventorySlot(mouseScreen, viewportWidth, viewportHeight, out ushort clickedSlot))
                {
                    if (input.AltHeld)
                    {
                        if (clickedSlot < invSlots.Length && !invSlots[clickedSlot].IsEmpty)
                        {
                            _ = _hud.Marks.ToggleFavorite(invSlots[clickedSlot].ItemId);
                        }
                    }
                    else if (input.CtrlHeld && clickedSlot < invSlots.Length)
                    {
                        if (!_hud.InventoryDialog.OpenSplit(clickedSlot, in invSlots[clickedSlot]))
                        {
                            _hud.PushNotification(GameText.Get("inventory.split.needs_stack"), NoticeTone.Warning);
                        }
                    }
                    else if (input.ShiftHeld)
                    {
                        _ = _session.Bag.TryQuickMoveInventorySlot(clickedSlot);
                    }
                    else if (clickedSlot < invSlots.Length && !invSlots[clickedSlot].IsEmpty)
                    {
                        _carriedSlot = clickedSlot;
                        _pressStartMousePos = mouseScreen;
                        _isHoldDragging = true;
                    }
                }
            }
            else if (input.RightClickPressed &&
                     _hud.TryHitTestInventorySlot(mouseScreen, viewportWidth, viewportHeight, out ushort rightSlot))
            {
                _ = _session.Bag.TryQuickMoveInventorySlot(rightSlot);
            }

            return;
        }

        if (_isHoldDragging)
        {
            if (!input.LeftMouseDown)
            {
                _isHoldDragging = false;
                if (!_hud.IsPointInActiveModal(mouseScreen, viewportWidth, viewportHeight))
                {
                    int dropSlot = _carriedSlot;
                    this.ResetDragState();
                    _ = this.RequestDrop(dropSlot, -1);
                }
                else if (_hud.TryHitTestInventorySlot(mouseScreen, viewportWidth, viewportHeight, out ushort releaseSlot) &&
                         releaseSlot != _carriedSlot)
                {
                    _ = _session.Bag.TryMoveInventorySlot((ushort)_carriedSlot, releaseSlot);
                    this.ResetDragState();
                }
                else if (Vector2.DistanceSquared(mouseScreen, _pressStartMousePos) > 36f)
                {
                    this.ResetDragState();
                }
            }

            return;
        }

        // Click-pickup carried item mode: place into target slot or drop outside modal window
        if (input.LeftClickPressed)
        {
            if (!_hud.IsPointInActiveModal(mouseScreen, viewportWidth, viewportHeight))
            {
                int dropSlot = _carriedSlot;
                this.ResetDragState();
                _ = this.RequestDrop(dropSlot, -1);
            }
            else if (_hud.TryHitTestInventorySlot(mouseScreen, viewportWidth, viewportHeight, out ushort targetSlot))
            {
                if (targetSlot != _carriedSlot)
                {
                    _ = _session.Bag.TryMoveInventorySlot((ushort)_carriedSlot, targetSlot);
                }

                this.ResetDragState();
            }
            else
            {
                this.ResetDragState();
            }
        }
        else if (input.RightClickPressed)
        {
            if (!_hud.IsPointInActiveModal(mouseScreen, viewportWidth, viewportHeight))
            {
                int currentQty = _carriedSlot < invSlots.Length ? invSlots[_carriedSlot].Quantity : 0;
                if (this.RequestDrop(_carriedSlot, 1))
                {
                    this.ResetDragState();
                }
                else if (currentQty <= 1)
                {
                    this.ResetDragState();
                }
            }
            else
            {
                this.ResetDragState();
            }
        }
    }

    /// <summary>
    /// Destroys the whole stack in <paramref name="slotIndex"/> (creative), asking first when it is a favourite.
    /// </summary>
    public void RequestDestroy(int slotIndex)
    {
        if (_hud is null || slotIndex < 0 || slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(slots);
        if (!slots[slotIndex].IsEmpty && _hud.Marks.IsFavorite(slots[slotIndex].ItemId))
        {
            _hud.InventoryDialog.OpenConfirmDestroy(slotIndex, in slots[slotIndex]);
            return;
        }

        _ = _session.Bag.TryDestroyInventoryItem((ushort)slotIndex, 0);
    }

    /// <summary>Asks to quick stack the bag into nearby chests, leaving favourites where they are (ADR-123).</summary>
    public void RequestQuickStack()
    {
        if (_hud is null)
        {
            return;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(slots);
        ulong favorites = 0UL;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (!slots[i].IsEmpty && _hud.Marks.IsFavorite(slots[i].ItemId))
            {
                favorites |= 1UL << i;
            }
        }

        _ = _session.Storage.TryQuickStack(favorites);
    }

    /// <summary>Destroys everything in the hotbar and backpack (creative), asking first when a favourite is among it.</summary>
    public void RequestClearBag()
    {
        if (_hud is null)
        {
            return;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(slots);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (!slots[i].IsEmpty && _hud.Marks.IsFavorite(slots[i].ItemId))
            {
                _hud.InventoryDialog.OpenConfirmClearBag(i, in slots[i]);
                return;
            }
        }

        _ = this.ClearBag();
    }

    /// <summary>
    /// Drops <paramref name="quantity"/> of <paramref name="slotIndex"/>, or opens the confirmation first for rare,
    /// enhanced equipped or favourite items (ADR-020). Returns <see langword="true"/> when the confirmation opened.
    /// </summary>
    public bool RequestDrop(int slotIndex, int quantity)
    {
        if (_hud is null || slotIndex < 0 || slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(slots);
        ItemSlot item = slots[slotIndex];
        if (InventoryActionPolicy.RequiresDropConfirmation(_session.Items.Rules, in item, slotIndex, _hud.Marks.IsFavorite(item.ItemId)))
        {
            _hud.InventoryDialog.OpenConfirmDrop(slotIndex, in item, quantity);
            return true;
        }

        _ = _session.Bag.TryDropInventoryItem((ushort)slotIndex, quantity);
        return false;
    }

    /// <summary>Routes input to the open split/confirm dialog. Returns <see langword="true"/> when the dialog took the frame.</summary>
    private bool HandleInventoryDialogInput(in DesktopInputFrame input, ReadOnlySpan<ItemSlot> slots, int viewportWidth, int viewportHeight)
    {
        InventoryDialogState dialog = _hud!.InventoryDialog;
        if (!dialog.IsOpen)
        {
            return false;
        }

        if (dialog.SlotIndex < 0 || dialog.SlotIndex >= slots.Length || dialog.IsStale(in slots[dialog.SlotIndex]))
        {
            dialog.Close();
            return true;
        }

        InventoryDialogButton button = input.LeftClickPressed
            ? _hud.HitTestInventoryDialog(input.MouseScreenPosition, viewportWidth, viewportHeight)
            : InventoryDialogButton.Body;
        // Enter confirms a split; dropping destroys, so it takes the button focused (which arrives as a click).
        if (input.ConfirmPressed && dialog.Kind == InventoryDialogKind.Split)
        {
            button = InventoryDialogButton.Confirm;
        }

        switch (button)
        {
            case InventoryDialogButton.Minus:
                dialog.Adjust(input.ShiftHeld ? -10 : -1);
                break;
            case InventoryDialogButton.Plus:
                dialog.Adjust(input.ShiftHeld ? 10 : 1);
                break;
            case InventoryDialogButton.Confirm:
                ushort slot = (ushort)dialog.SlotIndex;
                _ = dialog.Kind switch
                {
                    InventoryDialogKind.Split => _session.Bag.TrySplitInventorySlot(slot, dialog.Quantity),
                    InventoryDialogKind.ConfirmDrop => _session.Bag.TryDropInventoryItem(slot, dialog.Quantity),
                    InventoryDialogKind.ConfirmDestroy => _session.Bag.TryDestroyInventoryItem(slot, 0),
                    InventoryDialogKind.ConfirmClearBag => this.ClearBag(),
                    InventoryDialogKind.None or _ => false,
                };
                dialog.Close();
                break;
            case InventoryDialogButton.Cancel:
            case InventoryDialogButton.None when input.LeftClickPressed:
                dialog.Close();
                break;
            case InventoryDialogButton.None:
            case InventoryDialogButton.Body:
            default:
                break;
        }

        return true;
    }

    /// <summary>Repeats the split dialog's minus or plus while it is held, with the times of a held key.</summary>
    public void RepeatDialogStep(in DesktopInputFrame input, int viewportWidth, int viewportHeight, float dt)
    {
        InventoryDialogButton held = input.LeftMouseDown && _hud?.InventoryDialog.Kind == InventoryDialogKind.Split
            ? _hud.HitTestInventoryDialog(input.MouseScreenPosition, viewportWidth, viewportHeight)
            : InventoryDialogButton.None;
        bool onStep = held is InventoryDialogButton.Minus or InventoryDialogButton.Plus;
        if (_stepRepeat.Step(input.LeftClickPressed, onStep, dt) && onStep)
        {
            int step = input.ShiftHeld ? UiStepper.ShiftStep : 1;
            _hud!.InventoryDialog.Adjust(held == InventoryDialogButton.Plus ? step : -step);
        }
    }

    private bool ClearBag()
    {
        bool sent = _session.Bag.TryCreativeSpawnItem(0, 0, 0, CreativeInventoryOp.ClearBackpack);
        _hud?.PushNotification(GameText.Get("creative.bag_cleared"), NoticeTone.Info);
        return sent;
    }

    /// <summary>With the inventory open, "hover a slot and press 1..9" puts that item on the hotbar slot (ADR-020).</summary>
    public bool TryBindHoveredSlotToHotbar(byte hotbarIndex, Vector2 mouseScreen, int viewportWidth, int viewportHeight)
    {
        if (_hud is null ||
            _hud.InventoryDialog.IsOpen ||
            !_hud.TryHitTestInventorySlot(mouseScreen, viewportWidth, viewportHeight, out ushort hovered))
        {
            return false;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(slots);
        if (!InventoryActionPolicy.TryResolveHotbarBind(slots, hovered, hotbarIndex, out ushort from, out ushort to))
        {
            return hovered < slots.Length && !slots[hovered].IsEmpty;
        }

        this.ResetDragState();
        _ = _session.Bag.TryMoveInventorySlot(from, to);
        return true;
    }

    public void ResetDragState()
    {
        _carriedSlot = -1;
        _isHoldDragging = false;
        _hud?.CarriedInventorySlot = -1;
    }
}
