// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Inventory.Catalog;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>What of the inventory window is on the screen, for a viewport: where it is and which of its two bodies shows.</summary>
/// <param name="Layout">The window's rectangles.</param>
/// <param name="Creative">Whether the window is the creative catalogue (ADR-078).</param>
/// <param name="ShowsBag">Whether the bag page shows; a catalogue page shows the grid and only the hotbar of the bag.</param>
internal readonly record struct InventoryPage(PlayerModalLayout Layout, bool Creative, bool ShowsBag)
{
    /// <summary>Gets how many inventory slots the page shows.</summary>
    public int SlotCount => this.ShowsBag ? PlayerInventoryLayout.TotalCapacity : PlayerInventoryLayout.HotbarCount;

    /// <summary>Gets the whole window, for the shared frame.</summary>
    public RectangleF Window => PlayerModalTabs.WindowRect(this.Layout);

    public static InventoryPage For(bool creative, CreativeCatalogState catalog, int viewportWidth, int viewportHeight) =>
        new(InventoryModalLayout.Compute(viewportWidth, viewportHeight, creative), creative, !creative || catalog.IsSurvivalTab);
}
