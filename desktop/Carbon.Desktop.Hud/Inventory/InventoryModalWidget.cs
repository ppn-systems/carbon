// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells.Cards;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Inventory.Bags;
using Carbon.Desktop.Hud.Inventory.Catalog;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// The inventory window (<c>[I]</c>, ADR-020, ADR-078): the bag page with the character beside its worn slots, or a page of
/// the creative catalog over the hotbar. It keeps the order of the passes; each part draws its own rectangles.
/// </summary>
internal sealed class InventoryModalWidget
{
    private readonly IInventoryHud _state;
    private readonly IInventoryHand _tab;
    private readonly InventoryCells _cells;
    private readonly BagSigns _signs = new();
    private readonly BagSignTips _signTips = new();
    private readonly InventoryHeroCard _hero = new();
    private readonly HeroFigure _figure = new();
    private readonly CarriedStack _carried;

    internal InventoryModalWidget(IInventoryHud state, IInventoryHand tab, IWorldInventoryView inventory, ItemCardFactory cards)
    {
        ArgumentNullException.ThrowIfNull(state);
        _state = state;
        _tab = tab;
        _cells = new InventoryCells(state.Marks);
        _carried = new CarriedStack(tab.Creative);
        this.Question = new InventoryQuestion(state.Marks, inventory);
        this.CreativePanel = new CreativeCatalogPanel(tab.Creative);
        this.PointerCards = new InventoryPointerCards(state.Marks, this.CreativePanel, inventory, cards);
    }

    /// <summary>Gets the question drawn over the bag.</summary>
    internal InventoryQuestion Question { get; }

    /// <summary>Gets the creative catalog (ADR-078).</summary>
    internal CreativeCatalogPanel CreativePanel { get; }

    /// <summary>Gets the card and tip at the pointer.</summary>
    internal InventoryPointerCards PointerCards { get; }

    /// <summary>Gets what of the window is on the screen.</summary>
    internal InventoryPage PageAt(int viewportWidth, int viewportHeight) =>
        InventoryPage.For(_state.IsCreativeMode, _tab.Creative, viewportWidth, viewportHeight);

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        InventoryPage page = this.PageAt(viewportWidth, viewportHeight);
        PlayerModalLayout layout = page.Layout;
        return page.Creative
            ? CreativeCatalogLayout.ContainsCreativeModal(in layout, mousePos, (int)_tab.Creative.ActiveCategory)
            : PlayerModalTabs.ContainsWindow(in layout, mousePos);
    }

    public bool TryHitTestSlot(Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort slotIndex)
    {
        bool hit = InventoryCells.TryHit(this.PageAt(viewportWidth, viewportHeight), mousePos, out int slot);
        slotIndex = hit ? (ushort)slot : (ushort)0;
        return hit;
    }

    /// <summary>Gets whether <paramref name="button"/> was hit, on a page that offers it.</summary>
    internal bool TryHitTestButton(InventoryButton button, Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        InventoryButtons.Hit(this.PageAt(viewportWidth, viewportHeight), button, mousePos);

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        ICharacterProfile profile, IWorldCombatView combat, IWorldInventoryView inventory,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        InventoryPage page = this.PageAt(viewportWidth, viewportHeight);
        PlayerModalLayout layout = page.Layout;
        if (page.Creative)
        {
            this.CreativePanel.Tabs.DrawInactiveSkin(spriteBatch, skin, in layout, mouseScreenPos);
        }

        RectangleF window = page.Window;
        RectangleF close = InventoryButtons.Rect(in page, InventoryButton.Close);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouseScreenPos, _state.PointerDown), layout.Scale);

        if (page.Creative)
        {
            this.CreativePanel.DrawSkin(spriteBatch, skin, inventory, in layout, mouseScreenPos);
        }

        if (page.ShowsBag)
        {
            RectangleF dollCard = InventoryModalLayout.GetPaperDollRect(in layout);
            UiSurface.DrawCard(spriteBatch, skin, in dollCard);
            RectangleF heroCard = InventoryModalLayout.GetSummaryCardRect(in layout);
            _hero.Refresh(profile, combat, inventory);
            InventoryHeroCard.Draw(spriteBatch, skin, in heroCard);
        }

        _cells.DrawSkin(spriteBatch, skin, inventory, in page, _tab.CarriedSlot, mouseScreenPos);
        InventoryButtons.DrawSkin(spriteBatch, skin, _signs, combat, in page, mouseScreenPos, _state.PointerDown);
    }

    /// <summary>Draws the window's shapes and icons; returns the slot under the pointer, or -1.</summary>
    public int DrawGeometry(
        GeometryBatch batch,
        ICharacterProfile profile, IWorldInventoryView inventory,
        IVectorArtLibrary? art,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime,
        GraphicsQuality quality = GraphicsQuality.Medium)
    {
        InventoryPage page = this.PageAt(viewportWidth, viewportHeight);
        PlayerModalLayout layout = page.Layout;
        if (page.ShowsBag)
        {
            RectangleF doll = InventoryModalLayout.GetPaperDollRect(in layout);
            _figure.Draw(batch, profile, inventory, art, in doll, animTime);
        }

        RectangleF window = page.Window;
        UiWindowFrame.DrawCloseGlyph(batch, in window, layout.Scale);
        int hovered = _cells.DrawIcons(batch, art, inventory, in page, _tab.CarriedSlot, mouseScreenPos, animTime, quality);
        if (page.Creative)
        {
            this.CreativePanel.DrawGeometry(batch, inventory, art, in layout, animTime, quality);
        }

        return hovered;
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        ICharacterProfile profile, IWorldCombatView combat, IWorldEconomyView economy, IWorldInventoryView inventory,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos = null)
    {
        InventoryPage page = this.PageAt(viewportWidth, viewportHeight);
        PlayerModalLayout layout = page.Layout;
        string title = page.Creative
            ? GameText.Get(CatalogTabs.CategoryKey(_tab.Creative.ActiveCategory))
            : GameText.Get("hud.window.inventory");
        UiWindowFrame.DrawTitle(spriteBatch, fonts.Ui, title, layout.ContentX, layout.Oy, layout.ContentW * 0.5f, layout.Scale);
        if (page.Creative)
        {
            this.CreativePanel.DrawText(spriteBatch, skin, fonts, in layout);
        }

        if (page.ShowsBag)
        {
            RectangleF heroCard = InventoryModalLayout.GetSummaryCardRect(in layout);
            _hero.DrawWords(spriteBatch, fonts, profile, in heroCard);
            InventoryCells.DrawCaption(spriteBatch, fonts.Ui, inventory, in page);
            _hero.DrawNumbers(spriteBatch, skin, fonts, combat, economy, in heroCard);
        }

        _cells.DrawText(spriteBatch, skin, fonts, inventory, in page, _tab.CarriedSlot, mouseScreenPos);
        if (page.ShowsBag && !this.Question.State.IsOpen)
        {
            this.DrawTip(spriteBatch, skin, fonts, combat, in page, mouseScreenPos, viewportWidth, viewportHeight);
        }
    }

    // What the sign or the row under the pointer says, over everything of the window.
    private void DrawTip(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, IWorldCombatView combat, in InventoryPage page, Vector2? mouse, int width,
            int height)
    {
        if (BagSignTips.At(in page, mouse) is { } sign)
        {
            RectangleF anchor = InventoryButtons.Rect(in page, sign);
            TextTip.Draw(spriteBatch, skin, fonts.Ui, _signTips.Text(sign, _signs.Of(combat, sign)), in anchor, width, height);
            return;
        }

        PlayerModalLayout layout = page.Layout;
        RectangleF card = InventoryModalLayout.GetSummaryCardRect(in layout);
        int row = InventoryHeroCard.RowAt(in card, mouse);
        string tip = row < 0 ? string.Empty : _hero.Tip(row);
        if (tip.Length > 0)
        {
            RectangleF anchor = InventoryModalLayout.GetCardRowRect(in card, row);
            TextTip.Draw(spriteBatch, skin, fonts.Ui, tip, in anchor, width, height);
        }
    }

    public void DrawTopOverlayGeometry(
        GeometryBatch batch,
        IWorldInventoryView inventory,
        IVectorArtLibrary? art,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float time = 0f,
        GraphicsQuality quality = GraphicsQuality.High)
    {
        if (!this.Question.State.IsOpen && mouseScreenPos is { } pointer)
        {
            InventoryPage page = this.PageAt(viewportWidth, viewportHeight);
            _carried.DrawIcon(batch, art, inventory, in page, _tab.CarriedSlot, pointer, time, quality);
        }
    }

    public void DrawTopOverlayText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldInventoryView inventory,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        if (!this.Question.State.IsOpen && mouseScreenPos is { } pointer)
        {
            InventoryPage page = this.PageAt(viewportWidth, viewportHeight);
            _carried.DrawText(spriteBatch, fonts, inventory, in page, _tab.CarriedSlot, pointer);
        }
    }

    /// <summary>Draws the card of what is hovered on top of the window, unless a stack is carried or a dialog is open.</summary>
    internal void DrawCard(in HudWindowFrame frame, int hoveredSlot)
    {
        InventoryPage page = this.PageAt(frame.ViewportWidth, frame.ViewportHeight);
        bool carrying = _tab.CarriedSlot >= 0 || (page.Creative && _tab.Creative.CarriedItemId != 0);
        if (this.Question.State.IsOpen || carrying)
        {
            this.PointerCards.Hide();
            return;
        }

        this.PointerCards.Draw(in frame, in page, hoveredSlot);
    }
}
