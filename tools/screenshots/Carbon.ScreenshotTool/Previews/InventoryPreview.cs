// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Hud.Character;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>inventory</c>: the bag tab of the player window. The entries of a slot act on it besides.</summary>
/// <param name="seed">What the preview is made from.</param>
internal class InventoryPreview(PreviewSeed seed) : UiPreview
{
    protected PreviewSeed Seed => seed;

    public sealed override Vector2? Apply(in PreviewFrame frame)
    {
        seed.Hud.State.Windows.Open(seed.Hud.PlayerWindow);
        seed.Hud.PlayerWindow.ActiveTab = PlayerModalTab.Inventory;
        return this.TrySlot(out int slot) ? this.OnSlot(slot, frame) : null;
    }

    /// <summary>Acts on the slot the scenario names.</summary>
    protected virtual Vector2? OnSlot(int slot, in PreviewFrame frame) => null;

    protected bool TrySlot(out int slot) =>
        int.TryParse(seed.Argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out slot) &&
        slot >= 0 && slot < PlayerInventoryLayout.TotalCapacity;
}
