// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;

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
        return NamedSlot.TryParse(seed, out int slot) ? this.OnSlot(slot, frame) : null;
    }

    /// <summary>Acts on the slot the scenario names.</summary>
    protected virtual Vector2? OnSlot(int slot, in PreviewFrame frame) => null;
}
