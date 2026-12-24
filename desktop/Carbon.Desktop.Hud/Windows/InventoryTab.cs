// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Desktop.VectorArt.Items;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The player window's Inventory tab, with the creative catalog (ADR-078).</summary>
public sealed class InventoryTab : HudPlayerTab
{
    private readonly HudSurface _surface;
    private readonly InventoryModalWidget _widget;

    internal InventoryTab(HudSurface surface, InventoryModalWidget widget)
    {
        _surface = surface;
        _widget = widget;
    }

    internal override int FocusPage => _widget.Dialog.IsOpen ? 4 : 0;

    internal override void Render(in HudWindowFrame f)
    {
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawSkin(f.SpriteBatch, f.Skin, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        int hoveredSlot = _widget.DrawGeometry(f.Geometry, f.World, f.Art, f.ViewportWidth, f.ViewportHeight, f.Mouse, f.AnimTime, ForgeSheen.QualityFor(_surface.Settings), f.Font);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(f.SpriteBatch, f.Fonts, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawTopOverlayGeometry(f.Geometry, f.Fonts, f.World, f.Art, f.ViewportWidth, f.ViewportHeight, f.Mouse, hoveredSlot, f.Skin.SoftShadows);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawTopOverlayText(f.SpriteBatch, f.Fonts, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, hoveredSlot);
        f.SpriteBatch.End();
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => _widget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height);

    /// <summary>Hit-tests the inventory dialog's buttons.</summary>
    public InventoryDialogButton HitTestInventoryDialog(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _widget.HitTestDialog(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the inventory's Potentials popup button.</summary>
    public bool TryHitTestInventoryCharacterDetailsButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Inventory &&
            _widget.TryHitTestCharacterDetailsButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the inventory's quick stack button.</summary>
    public bool TryHitTestInventoryQuickStackButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Inventory &&
            _widget.TryHitTestQuickStackButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the inventory's sort button.</summary>
    public bool TryHitTestInventorySortButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Inventory &&
            _widget.TryHitTestSortButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests the inventory's Skills popup button.</summary>
    public bool TryHitTestInventorySkillsButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Inventory &&
            _widget.TryHitTestSkillsButton(mousePos, viewportWidth, viewportHeight);
    }

    /// <summary>Hit-tests screen-space coordinates against any of the 42 slots in the Inventory tab.</summary>
    public bool TryHitTestInventorySlot(Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort slotIndex)
    {
        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        slotIndex = 0;
        return _surface.State.IsVisible && _surface.State.ShowPlayerModal && _surface.State.ActivePlayerTab == PlayerModalTab.Inventory && viewportWidth > 0 && viewportHeight > 0 &&
            _widget.TryHitTestSlot(mousePos, viewportWidth, viewportHeight, out slotIndex);
    }

    /// <summary>Appends a typed character to the Creative Catalog search box (ADR-078).</summary>
    public bool AppendCreativeSearchChar(char ch)
    {
        if (!_surface.State.IsCreativeSearchCapturingText)
        {
            return false;
        }

        if (_surface.State.CreativeCatalog.SearchInput.AppendChar(ch))
        {
            _surface.State.CreativeCatalog.ScrollRow = 0;
            return true;
        }

        return false;
    }

    /// <summary>Deletes the trailing character from the Creative Catalog search box (ADR-078).</summary>
    public bool BackspaceCreativeSearch()
    {
        if (!_surface.State.IsCreativeSearchCapturingText)
        {
            return false;
        }

        if (_surface.State.CreativeCatalog.SearchInput.Backspace())
        {
            _surface.State.CreativeCatalog.ScrollRow = 0;
            return true;
        }

        return false;
    }

    /// <summary>Scrolls the Creative Catalog grid when the wheel turns over it (ADR-078).</summary>
    public bool ScrollCreativeCatalog(int deltaRows, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (!_surface.State.IsVisible || !_surface.State.ShowPlayerModal || _surface.State.ActivePlayerTab != PlayerModalTab.Inventory ||
            !_surface.State.IsCreativeMode || _surface.State.CreativeCatalog.IsSurvivalTab || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        Character.PlayerModalLayout layout = Character.PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativeCatalog: true);
        if (!Inventory.CreativeCatalogLayout.GetCatalogAreaRect(in layout).Contains(mousePos))
        {
            return false;
        }

        _surface.State.CreativeCatalog.ScrollBy(deltaRows);
        return true;
    }

    /// <summary>Clicks or drags the vertical Creative Catalog scrollbar (ADR-078).</summary>
    public bool TryScrubCreativeScrollbar(Vector2 mousePos, int viewportWidth, int viewportHeight, bool mousePressed, bool mouseDown)
    {
        if (!_surface.State.IsVisible || !_surface.State.ShowPlayerModal || _surface.State.ActivePlayerTab != PlayerModalTab.Inventory ||
            !_surface.State.IsCreativeMode || _surface.State.CreativeCatalog.IsSurvivalTab || viewportWidth <= 0 || viewportHeight <= 0 ||
            _surface.State.CreativeCatalog.MaxScrollRow <= 0)
        {
            _surface.State.CreativeCatalog.IsDraggingScrollbar = false;
            return false;
        }

        if (!mouseDown)
        {
            _surface.State.CreativeCatalog.IsDraggingScrollbar = false;
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        Character.PlayerModalLayout layout = Character.PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativeCatalog: true);
        RectangleF track = Inventory.CreativeCatalogLayout.GetScrollbarTrackRect(in layout);

        if (mousePressed && track.Contains(mousePos))
        {
            _surface.State.CreativeCatalog.IsDraggingScrollbar = true;
        }

        if (!_surface.State.CreativeCatalog.IsDraggingScrollbar)
        {
            return false;
        }

        float t = Math.Clamp((mousePos.Y - track.Y) / MathF.Max(1f, track.Height), 0f, 1f);
        _surface.State.CreativeCatalog.ScrollRow = (int)MathF.Round(t * _surface.State.CreativeCatalog.MaxScrollRow);
        return true;
    }

    /// <summary>Hit-tests the Creative Catalog search box and optional clear button (ADR-078).</summary>
    public bool TryHitTestCreativeSearchBox(Vector2 mousePos, int viewportWidth, int viewportHeight, out bool clearClicked)
    {
        clearClicked = false;
        if (!_surface.State.IsCreativeMode || _surface.State.CreativeCatalog.IsSurvivalTab || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        Character.PlayerModalLayout layout = Character.PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativeCatalog: true);
        return _widget.CreativePanel.TryHitTestSearchBox(mousePos, in layout, out clearClicked);
    }

    /// <summary>Hit-tests the Creative Destroy-Item Trash slot across all Creative tabs (ADR-078).</summary>
    public bool TryHitTestCreativeTrashButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (!_surface.State.IsCreativeMode || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        Character.PlayerModalLayout layout = Character.PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativeCatalog: true);
        return _widget.CreativePanel.TryHitTestTrashButton(mousePos, in layout);
    }

    /// <summary>Hit-tests the 8 protruding Creative Inventory tabs (ADR-078).</summary>
    public bool TryHitTestCreativeCategoryTab(Vector2 mousePos, int viewportWidth, int viewportHeight, out int tabIndex)
    {
        tabIndex = 0;
        if (!_surface.State.IsCreativeMode || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        Character.PlayerModalLayout layout = Character.PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativeCatalog: true);
        if (_widget.CreativePanel.TryHitTestCategoryTab(mousePos, in layout, out Inventory.CreativeCatalogCategory cat))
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
        if (!_surface.State.IsVisible || !_surface.State.ShowPlayerModal || _surface.State.ActivePlayerTab != PlayerModalTab.Inventory ||
            !_surface.State.IsCreativeMode || _surface.State.CreativeCatalog.IsSurvivalTab || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        Character.PlayerModalLayout layout = Character.PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativeCatalog: true);
        if (_widget.CreativePanel.TryHitTestCatalogItem(mousePos, in layout, world.Items.Rules.ItemCatalog, out Items.Definitions.ItemCatalogEntry? entry) &&
            entry is not null)
        {
            itemId = (ushort)entry.Id;
            maxStack = Math.Max(1, entry.MaxStack);
            return true;
        }

        return false;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeInventoryLayout(width, height, world.IsLocalPlayerCreative);
        if (_widget.Dialog.IsOpen)
        {
            targets.Add(InventoryConfirmDialog.GetButtonRect(in layout, InventoryDialogButton.Cancel));
            targets.Add(InventoryConfirmDialog.GetButtonRect(in layout, InventoryDialogButton.Minus));
            targets.Add(InventoryConfirmDialog.GetButtonRect(in layout, InventoryDialogButton.Plus));
            targets.Add(InventoryConfirmDialog.GetButtonRect(in layout, InventoryDialogButton.Confirm));
            return;
        }

        // No item slot takes focus here or in a chest, furnace or vault: a click there picks up or moves
        // the stack, and Enter must never do that by itself.
        targets.Add(InventoryModalLayout.GetCharacterDetailsButtonRect(in layout));
        targets.Add(InventoryModalLayout.GetSkillsButtonRect(in layout));
        targets.Add(InventoryModalLayout.GetSortButtonRect(in layout));
        targets.Add(UiWindowFrame.CloseRect(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH)));
    }
}
