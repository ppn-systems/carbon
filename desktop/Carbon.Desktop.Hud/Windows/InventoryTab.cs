// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The player window's Inventory tab, with the creative catalog (ADR-078).</summary>
public sealed class InventoryTab : HudPlayerTab
{
    private readonly HudSurface _surface;
    private readonly InventoryModalWidget _widget;

    internal InventoryTab(HudSurface surface)
    {
        _surface = surface;
        _widget = new InventoryModalWidget(surface.State, this);
    }

    /// <summary>Gets or sets the bag slot carried by the cursor, or <c>-1</c>.</summary>
    public int CarriedSlot { get; set; } = -1;

    /// <summary>Gets the split/confirm dialog's state (ADR-020).</summary>
    public InventoryDialogState Dialog => _widget.Question.State;

    /// <summary>Gets the window-pixel centre of slot <paramref name="slotIndex"/> (screenshot previews).</summary>
    public Vector2 SlotCenter(int slotIndex, int windowWidth, int windowHeight)
    {
        (_, int width, int height) = _surface.ToCanvas(Vector2.Zero, windowWidth, windowHeight);
        PlayerModalLayout layout = InventoryModalLayout.Compute(width, height, showCreativeCatalog: false);
        RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, slotIndex);
        return _surface.Resources.UiScale.ToWindow(new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f)));
    }

    /// <summary>Gets the Creative Mode item catalog state (ADR-078).</summary>
    internal CreativeCatalogState Creative { get; } = new();

    internal override PlayerModalTab Tab => PlayerModalTab.Inventory;

    internal override bool IsCapturingText =>
        this.IsShowing && _surface.State.IsCreativeMode && !this.Creative.IsSurvivalTab && this.Creative.SearchInput.IsFocused;

    /// <summary>Gets the window's widget, for what the HUD asks of it outside a frame.</summary>
    internal InventoryModalWidget Widget => _widget;

    internal override int FocusPage => _widget.Question.State.IsOpen ? 4 : 0;

    internal override void Render(in HudWindowFrame f)
    {
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawSkin(f.SpriteBatch, f.Skin, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        int hoveredSlot = _widget.DrawGeometry(f.Geometry, f.World, f.Art, f.ViewportWidth, f.ViewportHeight, f.Mouse, f.AnimTime, ForgeSheen.QualityFor(_surface.Settings.Display, _surface.QualityInUse));
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(f.SpriteBatch, f.Skin, f.Fonts, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawTopOverlayGeometry(f.Geometry, f.World, f.Art, f.ViewportWidth, f.ViewportHeight, f.Mouse, f.AnimTime, f.Quality);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawTopOverlayText(f.SpriteBatch, f.Fonts, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.SpriteBatch.End();

        _widget.DrawCard(in f, hoveredSlot);
        _widget.Question.Render(in f, _surface.State.PointerDown);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) =>
        _widget.TryHitTestButton(InventoryButton.Close, mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height);

    /// <summary>Hit-tests the inventory dialog's buttons.</summary>
    public InventoryDialogButton HitTestInventoryDialog(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _widget.Question.HitTest(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the inventory's Potentials popup button.</summary>
    public bool TryHitTestInventoryCharacterDetailsButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && this.IsShowing &&
            _widget.TryHitTestButton(InventoryButton.Potentials, mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the inventory's quick stack button.</summary>
    public bool TryHitTestInventoryQuickStackButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && this.IsShowing &&
            _widget.TryHitTestButton(InventoryButton.QuickStack, mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the inventory's sort button.</summary>
    public bool TryHitTestInventorySortButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && this.IsShowing &&
            _widget.TryHitTestButton(InventoryButton.Sort, mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the inventory's Skills popup button.</summary>
    public bool TryHitTestInventorySkillsButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && this.IsShowing &&
            _widget.TryHitTestButton(InventoryButton.Skills, mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests screen-space coordinates against any of the 42 slots in the Inventory tab.</summary>
    public bool TryHitTestInventorySlot(Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort slotIndex)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        slotIndex = 0;
        return _surface.State.IsVisible && this.IsShowing && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TryHitTestSlot(mousePos, viewportWidth, viewportHeight, out slotIndex);
    }

    /// <summary>Clicks or drags the vertical Creative Catalog scrollbar (ADR-078).</summary>
    public bool TryScrubCreativeScrollbar(Vector2 mousePos, int viewportWidth, int viewportHeight, bool mousePressed, bool mouseDown)
    {
        CreativeCatalogState catalog = this.Creative;
        bool shown = _surface.State.IsVisible && this.IsShowing &&
            viewportWidth > 0 && viewportHeight > 0;
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        InventoryPage page = _widget.PageAt(viewportWidth, viewportHeight);
        PlayerModalLayout layout = page.Layout;
        RectangleF track = Inventory.CreativeCatalogLayout.GetScrollbarTrackRect(in layout);
        return catalog.ScrollBar.HandlePointer(in track, catalog.Rows, mousePos, mousePressed, shown && !page.ShowsBag && mouseDown);
    }

    /// <summary>Hit-tests the Creative Catalog search box and optional clear button (ADR-078).</summary>
    public bool TryHitTestCreativeSearchBox(Vector2 mousePos, int viewportWidth, int viewportHeight, out bool clearClicked)
    {
        clearClicked = false;
        if (!this.TryCreativePage(ref mousePos, viewportWidth, viewportHeight, out InventoryPage page) || page.ShowsBag)
        {
            return false;
        }

        PlayerModalLayout layout = page.Layout;
        return _widget.CreativePanel.SearchLine.TryHit(mousePos, in layout, out clearClicked);
    }

    /// <summary>Hit-tests the Creative Destroy-Item Trash slot across all Creative tabs (ADR-078).</summary>
    public bool TryHitTestCreativeTrashButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (!this.TryCreativePage(ref mousePos, viewportWidth, viewportHeight, out InventoryPage page))
        {
            return false;
        }

        PlayerModalLayout layout = page.Layout;
        return CatalogDestroySlot.TryHit(mousePos, in layout, out _);
    }

    /// <summary>Hit-tests the 8 protruding Creative Inventory tabs (ADR-078).</summary>
    public bool TryHitTestCreativeCategoryTab(Vector2 mousePos, int viewportWidth, int viewportHeight, out int tabIndex)
    {
        tabIndex = 0;
        if (!this.TryCreativePage(ref mousePos, viewportWidth, viewportHeight, out InventoryPage page))
        {
            return false;
        }

        PlayerModalLayout layout = page.Layout;
        if (_widget.CreativePanel.Tabs.TryHit(mousePos, in layout, out CreativeCatalogCategory cat, out _))
        {
            tabIndex = (int)cat;
            return true;
        }

        return false;
    }

    /// <summary>Hit-tests a catalog item in the Creative Catalog grid (ADR-078).</summary>
    public bool TryHitTestCreativeCatalogItem(
        IWorldReadModel world,
        Vector2 mousePos,
        int viewportWidth,
        int viewportHeight,
        out ushort itemId,
        out int maxStack)
    {
        ArgumentNullException.ThrowIfNull(world);
        itemId = 0;
        maxStack = 1;
        if (!_surface.State.IsVisible || !this.IsShowing ||
            !this.TryCreativePage(ref mousePos, viewportWidth, viewportHeight, out InventoryPage page) || page.ShowsBag)
        {
            return false;
        }

        PlayerModalLayout layout = page.Layout;
        ItemCatalog items = world.Items.Rules.ItemCatalog;
        if (_widget.CreativePanel.Grid.TryHit(mousePos, in layout, items, out ItemCatalogEntry? entry, out _) &&
            entry is not null)
        {
            itemId = (ushort)entry.Id;
            maxStack = Math.Max(1, entry.MaxStack);
            return true;
        }

        return false;
    }

    // The catalogue's window for a pointer in screen space, which it moves to the canvas; false outside creative mode.
    private bool TryCreativePage(ref Vector2 mouse, int width, int height, out InventoryPage page)
    {
        page = default;
        if (!_surface.State.IsCreativeMode || width <= 0 || height <= 0)
        {
            return false;
        }

        (mouse, width, height) = _surface.ToCanvas(mouse, width, height);
        page = _widget.PageAt(width, height);
        return true;
    }

    internal override TextFieldBuffer? TextField =>
        this.IsCapturingText ? this.Creative.SearchInput : null;

    internal override bool HandleWheel(IWorldSession session, in HudWindowInput p, int notches)
    {
        InventoryPage page = _widget.PageAt(p.ViewportWidth, p.ViewportHeight);
        if (!page.Creative || page.ShowsBag)
        {
            return false;
        }

        PlayerModalLayout layout = page.Layout;
        if (!Inventory.CreativeCatalogLayout.GetCatalogAreaRect(in layout).Contains(p.Mouse))
        {
            return false;
        }

        this.Creative.ScrollBy(notches);
        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        InventoryPage page = _widget.PageAt(width, height);
        if (_widget.Question.State.IsOpen)
        {
            targets.Add(_widget.Question.ButtonRect(InventoryDialogButton.Cancel, width, height));
            targets.Add(_widget.Question.ButtonRect(InventoryDialogButton.Minus, width, height));
            targets.Add(_widget.Question.ButtonRect(InventoryDialogButton.Plus, width, height));
            targets.Add(_widget.Question.ButtonRect(InventoryDialogButton.Confirm, width, height));
            return;
        }

        // No item slot takes focus here or in a chest, furnace or vault: a click there picks up or moves
        // the stack, and Enter must never do that by itself.
        InventoryButtons.CollectFocus(targets, in page);
    }
}
