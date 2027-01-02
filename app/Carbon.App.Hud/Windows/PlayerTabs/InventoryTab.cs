// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Identity;
using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.World.Economy;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Inventory;
using Carbon.App.Hud.Inventory.Catalog;
using Carbon.App.Hud.Windows.Storage;
using Carbon.App.Ui.Controls.Text;
using Carbon.App.VectorArt.Items;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Definitions;

namespace Carbon.App.Hud.Windows.PlayerTabs;

/// <summary>The player window's Inventory tab, with the creative catalog (ADR-078).</summary>
public sealed class InventoryTab : PlayerTab, IInventoryHand
{
    private readonly HudSurface _surface;
    private readonly InventoryModalWidget _widget;

    private readonly BagInput _input;

    private readonly ICharacterProfile _profile;
    private readonly IWorldCombatView _combat;
    private readonly IWorldEconomyView _economy;
    private readonly IWorldInventoryView _inventory;
    private readonly IBagRequests _bag;
    private readonly IChestSession _storage;

    internal InventoryTab(HudSurface surface, ToastFeedWidget toasts,
        in InventoryViews views, IBagRequests bag, IChestSession storage)
    {
        _profile = views.Profile;
        _combat = views.Combat;
        _economy = views.Economy;
        _inventory = views.Inventory;
        _bag = bag;
        _storage = storage;
        _surface = surface;
        _widget = new InventoryModalWidget(surface.State, this, surface.Veil ?? views.Inventory, surface.Cards);
        _input = new BagInput(this, toasts);
    }

    /// <summary>Gets the state of the open split or confirm question (ADR-020).</summary>
    public InventoryDialogState Question => _widget.Question.State;

    /// <summary>Gets the active character's favourite items.</summary>
    internal CharacterMarks Marks => _surface.State.Marks;

    /// <summary>Puts a carried stack back without a request.</summary>
    internal void PutDown() => _input.Drag.PutDown();

    // What the slots show; a reveal holds back what it has not shown yet.
    private IWorldInventoryView Drawn => _surface.Veil ?? _inventory;

    internal void HandleInput(in WindowInput input) => _input.Handle(_combat, _inventory, _bag, _storage, in input);

    internal void CloseWindow() => this.Window!.Registry.Close(this.Window);

    /// <summary>
    /// Returns whether a canvas point counts as on the bag. The close button does not while nothing is carried, so a press
    /// on it closes the window as one beside it does; a carried stack pressed there is not dropped.
    /// </summary>
    internal bool IsOverBag(Vector2 mouse, int width, int height) =>
        !(this.CarriedSlot < 0 && this.HitCloseButton(mouse, width, height)) && this.Contains(mouse, width, height);

    /// <summary>Hit-tests a canvas point against the slots.</summary>
    internal bool TryHitSlot(Vector2 mouse, int width, int height, out ushort slot) => _widget.TryHitTestSlot(mouse, width, height, out slot);

    /// <summary>Takes a number key over the bag or the catalog, the point in window pixels; returns whether it was used.</summary>
    public bool TryTakeNumberKey(byte hotbarIndex, bool shift, Vector2 mouseScreen, int windowWidth, int windowHeight)
    {
        (Vector2 mouse, int width, int height) = _surface.ToCanvas(mouseScreen, windowWidth, windowHeight);
        return _surface.State.IsVisible && _input.TryTakeNumberKey(_combat, _inventory, _bag, hotbarIndex, shift, mouse, width, height);
    }

    /// <summary>Gets or sets the bag slot carried by the cursor, or <c>-1</c>.</summary>
    public int CarriedSlot { get; set; } = -1;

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

    CreativeCatalogState IInventoryHand.Creative => this.Creative;

    internal override PlayerModalTab Tab => PlayerModalTab.Inventory;

    internal override bool IsCapturingText =>
        this.IsShowing && _surface.State.IsCreativeMode && !this.Creative.IsSurvivalTab && this.Creative.SearchInput.IsFocused;

    /// <summary>Gets the window's widget, for what the HUD asks of it outside a frame.</summary>
    internal InventoryModalWidget Widget => _widget;

    internal override int FocusPage => _widget.Question.State.IsOpen ? 4 : 0;

    internal override void Render(in WindowFrame f)
    {
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawSkin(f.SpriteBatch, f.Skin, _profile, _combat, this.Drawn, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        int hoveredSlot = _widget.DrawGeometry(f.Geometry, _profile, this.Drawn, f.Art, f.ViewportWidth, f.ViewportHeight, f.Mouse, f.AnimTime,
            ForgeSheen.QualityFor(_surface.Settings.Display, _surface.QualityInUse));
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(f.SpriteBatch, f.Skin, f.Fonts, _profile, _combat, _economy, this.Drawn, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawTopOverlayGeometry(f.Geometry, this.Drawn, f.Art, f.ViewportWidth, f.ViewportHeight, f.Mouse, f.AnimTime, f.Quality);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawTopOverlayText(f.SpriteBatch, f.Fonts, this.Drawn, f.ViewportWidth, f.ViewportHeight, f.Mouse);
        f.SpriteBatch.End();

        _widget.DrawCard(in f, hoveredSlot);
        _widget.Question.Render(in f, _surface.State.PointerDown);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) =>
        _widget.TryHitTestButton(InventoryButton.Close, mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => _widget.ContainsPoint(mouse, width, height);

    /// <summary>Clicks or drags the vertical Creative Catalog scrollbar (ADR-078); the point is in canvas units, as for the catalog's other tests.</summary>
    internal bool TryScrubCreativeScrollbar(Vector2 mouse, int width, int height, bool mousePressed, bool mouseDown)
    {
        CreativeCatalogState catalog = this.Creative;
        bool shown = _surface.State.IsVisible && this.IsShowing && width > 0 && height > 0;
        InventoryPage page = _widget.PageAt(width, height);
        PlayerModalLayout layout = page.Layout;
        RectangleF track = Carbon.App.Hud.Inventory.Catalog.CreativeCatalogLayout.GetScrollbarTrackRect(in layout);
        return catalog.ScrollBar.HandlePointer(in track, catalog.Rows, mouse, mousePressed, shown && !page.ShowsBag && mouseDown);
    }

    /// <summary>Hit-tests the Creative Catalog search box and optional clear button (ADR-078).</summary>
    internal bool TryHitTestCreativeSearchBox(Vector2 mouse, int width, int height, out bool clearClicked)
    {
        clearClicked = false;
        if (!this.TryCreativePage(width, height, out InventoryPage page) || page.ShowsBag)
        {
            return false;
        }

        PlayerModalLayout layout = page.Layout;
        return _widget.CreativePanel.SearchLine.TryHit(mouse, in layout, out clearClicked);
    }

    /// <summary>Hit-tests the Creative Destroy-Item Trash slot across all Creative tabs (ADR-078).</summary>
    internal bool TryHitTestCreativeTrashButton(Vector2 mouse, int width, int height)
    {
        if (!this.TryCreativePage(width, height, out InventoryPage page))
        {
            return false;
        }

        PlayerModalLayout layout = page.Layout;
        return CatalogDestroySlot.TryHit(mouse, in layout, out _);
    }

    /// <summary>Hit-tests the 8 protruding Creative Inventory tabs (ADR-078).</summary>
    internal bool TryHitTestCreativeCategoryTab(Vector2 mouse, int width, int height, out int tabIndex)
    {
        tabIndex = 0;
        if (!this.TryCreativePage(width, height, out InventoryPage page))
        {
            return false;
        }

        PlayerModalLayout layout = page.Layout;
        if (_widget.CreativePanel.Tabs.TryHit(mouse, in layout, out CreativeCatalogCategory cat, out _))
        {
            tabIndex = (int)cat;
            return true;
        }

        return false;
    }

    /// <summary>Hit-tests a catalog item in the Creative Catalog grid (ADR-078).</summary>
    internal bool TryHitTestCreativeCatalogItem(
        Vector2 mouse,
        int width,
        int height,
        out ushort itemId,
        out int maxStack)
    {
        itemId = 0;
        maxStack = 1;
        if (!_surface.State.IsVisible || !this.IsShowing ||
            !this.TryCreativePage(width, height, out InventoryPage page) || page.ShowsBag)
        {
            return false;
        }

        PlayerModalLayout layout = page.Layout;
        ItemCatalog items = _inventory.Items.Rules.ItemCatalog;
        if (_widget.CreativePanel.Grid.TryHit(mouse, in layout, items, out ItemCatalogEntry? entry, out _) &&
            entry is not null)
        {
            itemId = (ushort)entry.Id;
            maxStack = Math.Max(1, entry.MaxStack);
            return true;
        }

        return false;
    }

    // The catalogue's window on the canvas; false outside creative mode.
    private bool TryCreativePage(int width, int height, out InventoryPage page)
    {
        page = default;
        if (!_surface.State.IsCreativeMode || width <= 0 || height <= 0)
        {
            return false;
        }

        page = _widget.PageAt(width, height);
        return true;
    }

    internal override TextFieldBuffer? TextField =>
        this.IsCapturingText ? this.Creative.SearchInput : null;

    internal override bool HandleWheel(in WindowInput p, int notches)
    {
        if (this.Question.IsOpen)
        {
            this.Question.Adjust(-notches);
            return true;
        }

        InventoryPage page = _widget.PageAt(p.ViewportWidth, p.ViewportHeight);
        if (!page.Creative || page.ShowsBag)
        {
            return false;
        }

        PlayerModalLayout layout = page.Layout;
        if (!Carbon.App.Hud.Inventory.Catalog.CreativeCatalogLayout.GetCatalogAreaRect(in layout).Contains(p.Mouse))
        {
            return false;
        }

        this.Creative.ScrollBy(notches);
        return true;
    }

    internal override void CollectFocus(FocusTargets targets, int width, int height)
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
