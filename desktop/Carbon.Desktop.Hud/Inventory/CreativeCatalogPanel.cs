// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// Renders the right-hand Minecraft-style Creative Item Catalog pane alongside the 42-slot Bag/Armor window
/// and hit-tests search, category tabs, scrollable 7x6 item grid, Trash/Clear, and collapse toggle (ADR-078).
/// </summary>
internal sealed class CreativeCatalogPanel(HudUiState state)
{
    private static readonly ColorRgba s_trashHoverFill = new(90, 26, 28, 235);
    private static readonly ColorRgba s_trashBorder = new(196, 72, 72, 220);

    private readonly ItemTooltipBuilder _tooltip = new();
    private readonly CachedLabel<int> _carriedQty = new();

    public bool TryHitTestCollapseButton(Vector2 mousePos, int viewportWidth, int viewportHeight, bool showCreativePane)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, showCreativePane);
        return CreativeCatalogLayout.GetCollapseButtonRect(in layout).Contains(mousePos);
    }

    public bool TryHitTestSearchBox(Vector2 mousePos, in PlayerModalLayout layout, out bool clearClicked)
    {
        RectangleF searchRect = CreativeCatalogLayout.GetSearchBoxRect(in layout);
        if (!searchRect.Contains(mousePos))
        {
            clearClicked = false;
            return false;
        }

        clearClicked = state.CreativeCatalog.SearchInput.Text.Length > 0 &&
                       CreativeCatalogLayout.GetClearSearchRect(in layout).Contains(mousePos);
        return true;
    }

    public bool TryHitTestTrashButton(Vector2 mousePos, in PlayerModalLayout layout) =>
        CreativeCatalogLayout.GetTrashButtonRect(in layout).Contains(mousePos);

    public bool TryHitTestCategoryTab(Vector2 mousePos, in PlayerModalLayout layout, out CreativeCatalogCategory category)
    {
        for (int i = 0; i < CreativeCatalogLayout.TabCount; i++)
        {
            if (CreativeCatalogLayout.GetTabRect(in layout, i).Contains(mousePos))
            {
                category = (CreativeCatalogCategory)i;
                return true;
            }
        }

        category = CreativeCatalogCategory.All;
        return false;
    }

    public bool TryHitTestCatalogItem(
        Vector2 mousePos,
        in PlayerModalLayout layout,
        ItemCatalog catalog,
        out ItemCatalogEntry? entry)
    {
        IReadOnlyList<ItemCatalogEntry> items = state.CreativeCatalog.GetFilteredItems(catalog);
        int startIndex = state.CreativeCatalog.ScrollRow * CreativeCatalogState.GridColumns;
        for (int slot = 0; slot < CreativeCatalogState.VisibleSlots; slot++)
        {
            int itemIdx = startIndex + slot;
            if (itemIdx >= items.Count)
            {
                break;
            }

            if (CreativeCatalogLayout.GetGridSlotRect(in layout, slot).Contains(mousePos))
            {
                entry = items[itemIdx];
                return true;
            }
        }

        entry = null;
        return false;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldReadModel world,
        in PlayerModalLayout layout,
        Vector2? mouseScreenPos)
    {
        RectangleF collapseBtn = CreativeCatalogLayout.GetCollapseButtonRect(in layout);
        bool hoverCollapse = mouseScreenPos.HasValue && collapseBtn.Contains(mouseScreenPos.Value);
        skin.DrawButton(
            spriteBatch,
            in collapseBtn,
            hoverCollapse ? UiPalette.SlotHoverFill : UiPalette.CardFill,
            hoverCollapse ? UiPalette.BorderActive : UiPalette.BorderOuter);

        if (state.CreativeCatalog.IsCollapsed)
        {
            return;
        }

        RectangleF pane = CreativeCatalogLayout.GetPaneRect(in layout);
        skin.DrawCard(spriteBatch, in pane, UiPalette.BorderSubtle, bodyAlpha: 236);

        RectangleF search = CreativeCatalogLayout.GetSearchBoxRect(in layout);
        bool hoverSearch = mouseScreenPos.HasValue && search.Contains(mouseScreenPos.Value);
        state.CreativeCatalog.SearchInput.DrawSkin(spriteBatch, skin, in search, hoverSearch);

        RectangleF trash = CreativeCatalogLayout.GetTrashButtonRect(in layout);
        bool hoverTrash = mouseScreenPos.HasValue && trash.Contains(mouseScreenPos.Value);
        skin.DrawButton(
            spriteBatch,
            in trash,
            hoverTrash ? s_trashHoverFill : UiPalette.DangerFill,
            hoverTrash ? UiPalette.BorderActive : s_trashBorder);

        for (int t = 0; t < CreativeCatalogLayout.TabCount; t++)
        {
            RectangleF tabRect = CreativeCatalogLayout.GetTabRect(in layout, t);
            bool active = (int)state.CreativeCatalog.ActiveCategory == t;
            bool hover = mouseScreenPos.HasValue && tabRect.Contains(mouseScreenPos.Value);
            skin.DrawButton(
                spriteBatch,
                in tabRect,
                active ? UiPalette.SlotSelectedFill : (hover ? UiPalette.SlotHoverFill : UiPalette.CardFill),
                active ? UiPalette.BorderActive : (hover ? UiPalette.BorderOuter : UiPalette.BorderSubtle));
        }

        IReadOnlyList<ItemCatalogEntry> items = state.CreativeCatalog.GetFilteredItems(world.Items.Rules.ItemCatalog);
        int startIdx = state.CreativeCatalog.ScrollRow * CreativeCatalogState.GridColumns;
        for (int s = 0; s < CreativeCatalogState.VisibleSlots; s++)
        {
            RectangleF slotRect = CreativeCatalogLayout.GetGridSlotRect(in layout, s);
            int idx = startIdx + s;
            bool hasItem = idx < items.Count;
            bool hovered = hasItem && mouseScreenPos.HasValue && slotRect.Contains(mouseScreenPos.Value);
            ItemRarity rarity = hasItem ? ItemRarityColors.GetRarity(world.Items.Rules, items[idx].Id) : ItemRarity.Common;
            ColorRgba fill = hovered ? UiPalette.SlotHoverFill : UiPalette.SlotFill;
            ColorRgba border = rarity != ItemRarity.Common
                ? ItemRarityColors.GetBorder(rarity)
                : (hovered ? UiPalette.BorderOuter : (hasItem ? UiPalette.BorderSubtle : UiPalette.SocketEmptyBorder));
            skin.DrawSlot(spriteBatch, in slotRect, fill, border);
        }
    }

    public int DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        BitmapFont? font,
        in PlayerModalLayout layout,
        float animTime,
        GraphicsQuality quality)
    {
        if (state.CreativeCatalog.IsCollapsed)
        {
            return 0;
        }

        float s = layout.Scale;
        IReadOnlyList<ItemCatalogEntry> items = state.CreativeCatalog.GetFilteredItems(world.Items.Rules.ItemCatalog);
        int startIdx = state.CreativeCatalog.ScrollRow * CreativeCatalogState.GridColumns;
        float iconSize = MathF.Round(CreativeCatalogLayout.BaseIconSize * s);
        int drawn = 0;

        if (art is not null)
        {
            for (int slot = 0; slot < CreativeCatalogState.VisibleSlots; slot++)
            {
                int idx = startIdx + slot;
                if (idx >= items.Count)
                {
                    break;
                }

                if (art.TryGetItem(items[idx].Id, out CompiledItemVectorArt? itemArt) && itemArt is not null)
                {
                    RectangleF rect = CreativeCatalogLayout.GetGridSlotRect(in layout, slot);
                    GearIcon.Draw(
                        batch,
                        itemArt,
                        new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f)),
                        iconSize,
                        upgradeLevel: 0,
                        EnchantGlow.None,
                        animTime,
                        quality);
                    drawn++;
                }
            }
        }

        if (font is not null)
        {
            RectangleF search = CreativeCatalogLayout.GetSearchBoxRect(in layout);
            RectangleF caretBounds = new(search.X, search.Y, MathF.Max(16f, search.Width - MathF.Round(24f * s)), search.Height);
            state.CreativeCatalog.SearchInput.DrawCaret(batch, font, in caretBounds);
        }

        int maxScroll = state.CreativeCatalog.MaxScrollRow;
        if (maxScroll > 0)
        {
            RectangleF track = CreativeCatalogLayout.GetScrollbarTrackRect(in layout);
            batch.FillRectangle(in track, UiPalette.BarTrack);
            float thumbFrac = Math.Clamp((float)CreativeCatalogState.GridRows / state.CreativeCatalog.TotalRows, 0.15f, 1f);
            float thumbH = MathF.Max(MathF.Round(18f * s), track.Height * thumbFrac);
            float scrollFrac = (float)state.CreativeCatalog.ScrollRow / maxScroll;
            float thumbY = track.Y + ((track.Height - thumbH) * scrollFrac);
            batch.FillRectangle(new RectangleF(track.X, thumbY, track.Width, thumbH), UiPalette.BorderActive);
        }

        return drawn;
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        BitmapFont captionFont,
        in PlayerModalLayout layout,
        ColorRgba outline)
    {
        RectangleF collapseBtn = CreativeCatalogLayout.GetCollapseButtonRect(in layout);
        NineSliceUiSkin.DrawCenteredText(
            spriteBatch,
            captionFont,
            state.CreativeCatalog.IsCollapsed ? "«" : "»",
            in collapseBtn,
            UiPalette.TextWarm,
            outline,
            layout.TextScale);

        if (state.CreativeCatalog.IsCollapsed)
        {
            return;
        }

        float s = layout.Scale;
        RectangleF search = CreativeCatalogLayout.GetSearchBoxRect(in layout);
        RectangleF searchTextArea = new(search.X, search.Y, MathF.Max(16f, search.Width - MathF.Round(24f * s)), search.Height);
        state.CreativeCatalog.SearchInput.DrawText(spriteBatch, font, in searchTextArea, GameText.Get("creative.search_placeholder"));

        if (state.CreativeCatalog.SearchInput.Text.Length > 0)
        {
            RectangleF clearRect = CreativeCatalogLayout.GetClearSearchRect(in layout);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, captionFont, "✕", in clearRect, UiPalette.TextMuted, outline, 0.9f * layout.TextScale);
        }

        RectangleF trash = CreativeCatalogLayout.GetTrashButtonRect(in layout);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, captionFont, "✕", in trash, UiPalette.TextPrimary, outline, layout.TextScale);

        for (int t = 0; t < CreativeCatalogLayout.TabCount; t++)
        {
            RectangleF tabRect = CreativeCatalogLayout.GetTabRect(in layout, t);
            string label = GameText.Get(CategoryKey((CreativeCatalogCategory)t));
            string fitted = NineSliceUiSkin.TruncateToWidth(captionFont, label, tabRect.Width - MathF.Round(6f * s), 0.78f * layout.TextScale);
            bool active = (int)state.CreativeCatalog.ActiveCategory == t;
            NineSliceUiSkin.DrawCenteredText(
                spriteBatch,
                captionFont,
                fitted,
                in tabRect,
                active ? UiPalette.TextWarm : UiPalette.TextPrimary,
                outline,
                0.78f * layout.TextScale);
        }

        RectangleF footer = CreativeCatalogLayout.GetFooterHintRect(in layout);
        string hint = NineSliceUiSkin.TruncateToWidth(captionFont, GameText.Get("creative.footer_hint"), footer.Width, 0.78f * layout.TextScale);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, captionFont, hint, in footer, UiPalette.TextMuted, outline, 0.78f * layout.TextScale);
    }

    public void DrawTopOverlayGeometry(
        GeometryBatch batch,
        GameFontSet fonts,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        in PlayerModalLayout layout,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        if (state.CreativeCatalog.CarriedItemId != 0 && mouseScreenPos.HasValue && art is not null)
        {
            if (art.TryGetItem(state.CreativeCatalog.CarriedItemId, out CompiledItemVectorArt? carriedArt) && carriedArt is not null)
            {
                VectorRigRenderer.DrawItemIcon(batch, carriedArt, mouseScreenPos.Value, MathF.Round(InventoryModalLayout.BaseBagIconSize * layout.Scale));
            }

            return;
        }

        if (state.CreativeCatalog.IsCollapsed || mouseScreenPos is not { } mp)
        {
            return;
        }

        if (this.TryHitTestCatalogItem(mp, in layout, world.Items.Rules.ItemCatalog, out ItemCatalogEntry? entry) && entry is not null)
        {
            ItemSlot previewSlot = new(entry.Id, 1);
            _ = _tooltip.Update(world.Items, (int)entry.Id, in previewSlot, ushort.MaxValue, world.Foods);
            RectangleF tip = InventoryModalWidget.ComputeTooltipRect(_tooltip.Lines, fonts, in layout, mp, viewportWidth, viewportHeight);
            ItemRarity rarity = ItemRarityColors.GetRarity(world.Items.Rules, entry.Id);
            ColorRgba frame = rarity == ItemRarity.Common ? UiPalette.BorderOuter : ItemRarityColors.GetBorder(rarity);
            TooltipRenderer.DrawPanel(batch, in tip, frame, layout.Scale);
        }
    }

    public void DrawTopOverlayText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldReadModel world,
        in PlayerModalLayout layout,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        float s = layout.Scale;
        ColorRgba black = UiPalette.TextOutline;
        if (state.CreativeCatalog.CarriedItemId != 0 && mouseScreenPos is { } carryPos)
        {
            if (state.CreativeCatalog.CarriedQuantity > 1)
            {
                string qtyStr = _carriedQty.Get(state.CreativeCatalog.CarriedQuantity, static q => q.ToString(CultureInfo.InvariantCulture));
                spriteBatch.DrawOutlinedString(
                    fonts.Numeric,
                    qtyStr,
                    carryPos + new Vector2(MathF.Round(8f * s), MathF.Round(5f * s)),
                    UiPalette.TextWarm,
                    black,
                    1,
                    layout.TextScale);
            }

            return;
        }

        if (state.CreativeCatalog.IsCollapsed || mouseScreenPos is not { } mp)
        {
            return;
        }

        if (this.TryHitTestCatalogItem(mp, in layout, world.Items.Rules.ItemCatalog, out ItemCatalogEntry? entry) && entry is not null)
        {
            ItemSlot previewSlot = new(entry.Id, 1);
            _ = _tooltip.Update(world.Items, (int)entry.Id, in previewSlot, ushort.MaxValue, world.Foods);
            RectangleF tip = InventoryModalWidget.ComputeTooltipRect(_tooltip.Lines, fonts, in layout, mp, viewportWidth, viewportHeight);
            TooltipRenderer.DrawLines(spriteBatch, fonts, _tooltip.Lines, in tip, layout.Scale, layout.TextScale);
        }
    }

    private static string CategoryKey(CreativeCatalogCategory category) => category switch
    {
        CreativeCatalogCategory.All => "creative.tab.all",
        CreativeCatalogCategory.WeaponsAndTools => "creative.tab.weapons",
        CreativeCatalogCategory.ArmorAndAccessories => "creative.tab.armor",
        CreativeCatalogCategory.BuildingAndStations => "creative.tab.building",
        CreativeCatalogCategory.MaterialsAndOres => "creative.tab.materials",
        CreativeCatalogCategory.FoodAndAlchemy => "creative.tab.consumables",
        CreativeCatalogCategory.TomesAndSpecial => "creative.tab.special",
        _ => "creative.tab.all",
    };
}
