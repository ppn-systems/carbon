// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>inventory-tooltip:N</c>: the pointer on slot N.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class InventoryTooltipPreview(PreviewSeed seed) : InventoryPreview(seed)
{
    public override string? Failure => NamedSlot.Failure(this.Seed);

    protected override Vector2? OnSlot(int slot, in PreviewFrame frame) => this.Seed.Hud.InventoryTab.SlotCenter(slot, frame.Width, frame.Height);
}
