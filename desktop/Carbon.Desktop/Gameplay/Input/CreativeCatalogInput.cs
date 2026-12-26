// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>The presses on the creative catalog (ADR-078): its tabs, search box, destroy slot, items and what is carried from it.</summary>
internal sealed class CreativeCatalogInput(
    IWorldSession session,
    HudOverlayRenderer hud,
    HudUiState state,
    InventoryInputController inventory)
{
    private CreativeCatalogState Catalog => hud.InventoryTab.Creative;

    /// <summary>Gives the catalog this frame's presses.</summary>
    /// <returns><see langword="true"/> when the frame is used up, so the bag under the catalog takes nothing of it.</returns>
    public bool TryHandle(in DesktopInputFrame input, int width, int height)
    {
        Vector2 mouse = input.MouseScreenPosition;
        if (hud.InventoryTab.TryScrubCreativeScrollbar(mouse, width, height, input.LeftClickPressed, input.LeftMouseDown))
        {
            return true;
        }

        if (input.LeftClickPressed && (this.TryChangeTab(mouse, width, height) || this.TryDestroy(in input, width, height)))
        {
            return true;
        }

        // The survival tab is the bag itself: only what was taken from the catalog is the catalog's there.
        if (!this.Catalog.IsSurvivalTab)
        {
            if (input.LeftClickPressed && this.TrySearch(mouse, width, height))
            {
                return true;
            }

            if (this.TryPressItem(in input, width, height))
            {
                return true;
            }
        }

        return this.TryPlaceCarried(in input, width, height);
    }

    private bool TryChangeTab(Vector2 mouse, int width, int height)
    {
        if (!hud.InventoryTab.TryHitTestCreativeCategoryTab(mouse, width, height, out int tabIndex))
        {
            return false;
        }

        CreativeCatalogCategory next = (CreativeCatalogCategory)tabIndex;
        this.Catalog.ActiveCategory = next;
        this.Catalog.ScrollRow = 0;
        this.Catalog.SearchInput.IsFocused = next == CreativeCatalogCategory.All;
        return true;
    }

    // The destroy slot takes the carried bag stack or catalog item; empty handed, Shift clears the bag.
    private bool TryDestroy(in DesktopInputFrame input, int width, int height)
    {
        if (!hud.InventoryTab.TryHitTestCreativeTrashButton(input.MouseScreenPosition, width, height))
        {
            return false;
        }

        if (inventory.CarriedSlot >= 0)
        {
            this.DestroyCarriedStack();
        }
        else if (this.Catalog.CarriedItemId != 0)
        {
            this.Catalog.ClearCarried();
        }
        else if (input.ShiftHeld)
        {
            inventory.RequestClearBag();
        }

        return true;
    }

    private void DestroyCarriedStack()
    {
        ushort slot = (ushort)inventory.CarriedSlot;
        inventory.ResetDragState();
        inventory.RequestDestroy(slot);
    }

    private bool TrySearch(Vector2 mouse, int width, int height)
    {
        if (!hud.InventoryTab.TryHitTestCreativeSearchBox(mouse, width, height, out bool clearClicked))
        {
            this.Catalog.SearchInput.IsFocused = false;
            return false;
        }

        this.Catalog.SearchInput.IsFocused = true;
        if (clearClicked)
        {
            this.Catalog.SearchInput.Clear();
            this.Catalog.ScrollRow = 0;
        }

        return true;
    }

    private bool TryPressItem(in DesktopInputFrame input, int width, int height)
    {
        if (!(input.LeftClickPressed || input.RightClickPressed) ||
            !hud.InventoryTab.TryHitTestCreativeCatalogItem(session, input.MouseScreenPosition, width, height, out ushort itemId, out int maxStack))
        {
            return false;
        }

        if (input.LeftClickPressed)
        {
            this.TakeItem(itemId, maxStack, input.ShiftHeld);
        }
        else if (this.Catalog.CarriedItemId != 0)
        {
            this.Catalog.ClearCarried();
        }
        else
        {
            _ = session.Bag.TryCreativeSpawnItem(itemId, 1, 0, CreativeInventoryOp.AddToBag);
        }

        return true;
    }

    private void TakeItem(ushort itemId, int maxStack, bool shift)
    {
        if (inventory.CarriedSlot >= 0)
        {
            this.DestroyCarriedStack();
        }
        else if (shift)
        {
            _ = session.Bag.TryCreativeSpawnItem(itemId, (ushort)Math.Clamp(maxStack, 1, ushort.MaxValue), 0, CreativeInventoryOp.AddToBag);
            this.Catalog.ClearCarried();
        }
        else if (this.Catalog.CarriedItemId == 0)
        {
            inventory.ResetDragState();
            this.Catalog.CarriedItemId = itemId;
            this.Catalog.CarriedQuantity = 1;
        }
        else if (this.Catalog.CarriedItemId == itemId)
        {
            this.Catalog.CarriedQuantity = (ushort)Math.Min(Math.Max(1, maxStack), this.Catalog.CarriedQuantity + 1);
        }
        else
        {
            this.Catalog.ClearCarried();
        }
    }

    // What is carried from the catalog: left puts the stack in a slot or lets it go beside the window, right puts one.
    private bool TryPlaceCarried(in DesktopInputFrame input, int width, int height)
    {
        if (this.Catalog.CarriedItemId == 0 || !(input.LeftClickPressed || input.RightClickPressed))
        {
            return false;
        }

        Vector2 mouse = input.MouseScreenPosition;
        if (hud.InventoryTab.TryHitTestInventorySlot(mouse, width, height, out ushort slot))
        {
            ushort quantity = input.LeftClickPressed ? this.Catalog.CarriedQuantity : (ushort)1;
            _ = session.Bag.TryCreativeSpawnItem(this.Catalog.CarriedItemId, quantity, slot, CreativeInventoryOp.SetSlot);
            if (input.LeftClickPressed && !input.ShiftHeld)
            {
                this.Catalog.ClearCarried();
            }
        }
        else if (!input.LeftClickPressed)
        {
            this.Catalog.ClearCarried();
        }
        else if (!hud.Input.IsPointInActiveModal(mouse, width, height))
        {
            this.Catalog.ClearCarried();
            state.Windows.Close(hud.PlayerWindow);
        }

        return true;
    }
}
