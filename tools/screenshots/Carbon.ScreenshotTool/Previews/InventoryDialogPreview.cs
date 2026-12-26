// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using System;
using System.Numerics;
using Carbon.Items.Containers;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>inventory-split:N</c> and <c>inventory-destroy:N</c>: the dialog of slot N.</summary>
/// <param name="seed">What the preview is made from.</param>
/// <param name="split">Whether it is the split dialog; else the question before destroying.</param>
internal sealed class InventoryDialogPreview(PreviewSeed seed, bool split) : InventoryPreview(seed)
{
    public override string? Failure => NamedSlot.Failure(this.Seed);

    protected override Vector2? OnSlot(int slot, in PreviewFrame frame)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        this.Seed.Session.CopyInventorySlots(slots);
        if (this.Seed.Hud.InventoryTab.Question.IsOpen || slots[slot].IsEmpty)
        {
            return null;
        }

        if (split)
        {
            _ = this.Seed.Hud.InventoryTab.Question.OpenSplit(slot, in slots[slot]);
        }
        else
        {
            this.Seed.Hud.InventoryTab.Question.OpenConfirmDestroy(slot, in slots[slot]);
        }

        return null;
    }
}
