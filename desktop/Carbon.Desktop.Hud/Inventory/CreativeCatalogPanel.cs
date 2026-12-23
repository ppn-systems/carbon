// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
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
/// Renders the Minecraft-style Creative Inventory: 8 protruding top icon tabs (6 categories + Search + Survival
/// Inventory), a <c>9x5</c> scrollable catalog grid aligned over the <c>1x9</c> hotbar, a draggable scrollbar,
/// a red Destroy-Item slot, and hover tooltips without any missing Unicode glyphs (ADR-078).
/// </summary>
internal sealed class CreativeCatalogPanel(HudUiState state)
{
    private static readonly ColorRgba s_trashHoverFill = new(115, 28, 32, 240);
    private static readonly ColorRgba s_trashBorder = new(210, 76, 76, 230);
    private static readonly ColorRgba s_trashCrossFill = new(244, 96, 96, 255);
    private static readonly ColorRgba s_searchIconColor = new(186, 198, 218, 235);
    private static readonly ColorRgba s_chestWood = new(156, 102, 52, 255);
    private static readonly ColorRgba s_chestLid = new(126, 80, 38, 255);
    private static readonly ColorRgba s_chestTrim = new(56, 36, 18, 255);
    private static readonly ColorRgba s_chestLock = new(244, 200, 76, 255);

    private readonly ItemTooltipBuilder _tooltip = new();
    private readonly CachedLabel<int> _carriedQty = new();
    private readonly List<ItemTooltipLine> _simpleTipLines = new(2);

    public bool TryHitTestSearchBox(Vector2 mousePos, in PlayerModalLayout layout, out bool clearClicked)
    {
        if (state.CreativeCatalog.IsSurvivalTab)
        {
            clearClicked = false;
            return false;
        }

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
        CreativeCatalogLayout.GetDestroySlotRect(in layout).Contains(mousePos);

    public bool TryHitTestCategoryTab(Vector2 mousePos, in PlayerModalLayout layout, out CreativeCatalogCategory category)
    {
        int active = (int)state.CreativeCatalog.ActiveCategory;
        for (int i = 0; i < CreativeCatalogLayout.TabCount; i++)
        {
            if (CreativeCatalogLayout.GetTabRect(in layout, i, active == i).Contains(mousePos))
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
        if (state.CreativeCatalog.IsSurvivalTab)
        {
            entry = null;
            return false;
        }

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

    public void DrawInactiveTabsSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in PlayerModalLayout layout,
        Vector2? mouseScreenPos)
    {
        int active = (int)state.CreativeCatalog.ActiveCategory;
        for (int t = 0; t < CreativeCatalogLayout.TabCount; t++)
        {
            if (t == active)
            {
                continue;
            }

            RectangleF tabRect = CreativeCatalogLayout.GetTabRect(in layout, t, active: false);
            UiButton.Draw(spriteBatch, skin, in tabRect, UiButtonKind.Secondary, UiButton.Resolve(in tabRect, mouseScreenPos, state.PointerDown));
        }
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldReadModel world,
        in PlayerModalLayout layout,
        Vector2? mouseScreenPos)
    {
        int active = (int)state.CreativeCatalog.ActiveCategory;
        RectangleF activeTab = CreativeCatalogLayout.GetTabRect(in layout, active, active: true);
        UiButton.Draw(spriteBatch, skin, in activeTab, UiButtonKind.Primary, UiButtonState.Normal);

        // Always draw the red Destroy-Item slot in the bottom-right gutter across all 8 tabs.
        RectangleF trash = CreativeCatalogLayout.GetDestroySlotRect(in layout);
        bool hoverTrash = mouseScreenPos.HasValue && trash.Contains(mouseScreenPos.Value);
        skin.DrawSlot(
            spriteBatch,
            in trash,
            hoverTrash ? s_trashHoverFill : UiPalette.DangerFill,
            hoverTrash ? UiPalette.BorderActive : s_trashBorder);

        if (state.CreativeCatalog.IsSurvivalTab)
        {
            return;
        }

        RectangleF search = CreativeCatalogLayout.GetSearchBoxRect(in layout);
        bool hoverSearch = mouseScreenPos.HasValue && search.Contains(mouseScreenPos.Value);
        state.CreativeCatalog.SearchInput.DrawSkin(spriteBatch, skin, in search, hoverSearch);

        IReadOnlyList<ItemCatalogEntry> items = state.CreativeCatalog.GetFilteredItems(world.Items.Rules.ItemCatalog);
        int startIdx = state.CreativeCatalog.ScrollRow * CreativeCatalogState.GridColumns;
        for (int s = 0; s < CreativeCatalogState.VisibleSlots; s++)
        {
            RectangleF slotRect = CreativeCatalogLayout.GetGridSlotRect(in layout, s);
            int idx = startIdx + s;
            bool hasItem = idx < items.Count;
            bool hovered = hasItem && mouseScreenPos.HasValue && slotRect.Contains(mouseScreenPos.Value);
            ItemRarity rarity = hasItem ? ItemRarityColors.GetRarity(world.Items.Rules, items[idx].Id) : ItemRarity.Common;
            ColorRgba accent = rarity != ItemRarity.Common ? ItemRarityColors.GetBorder(rarity) : default;
            UiSurface.DrawSlot(spriteBatch, skin, in slotRect, !hasItem, hovered, accent);
        }

        RectangleF track = CreativeCatalogLayout.GetScrollbarTrackRect(in layout);
        UiSurface.DrawCard(spriteBatch, skin, in track);

        int maxScroll = state.CreativeCatalog.MaxScrollRow;
        if (maxScroll > 0)
        {
            RectangleF thumb = CreativeCatalogLayout.GetScrollbarThumbRect(
                in layout,
                state.CreativeCatalog.ScrollRow,
                state.CreativeCatalog.TotalRows,
                maxScroll);
            UiButtonState thumbState = state.CreativeCatalog.IsDraggingScrollbar
                ? UiButtonState.Pressed
                : UiButton.Resolve(in thumb, mouseScreenPos, state.PointerDown);
            UiButton.Draw(spriteBatch, skin, in thumb, UiButtonKind.Secondary, thumbState);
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
        float s = layout.Scale;
        int drawn = 0;
        int active = (int)state.CreativeCatalog.ActiveCategory;

        // Draw protruding tab icons for all 8 tabs.
        float tabIconSize = MathF.Round(24f * s);
        for (int t = 0; t < CreativeCatalogLayout.TabCount; t++)
        {
            RectangleF tabRect = CreativeCatalogLayout.GetTabRect(in layout, t, active == t);
            Vector2 center = new(tabRect.X + (tabRect.Width * 0.5f), tabRect.Y + (tabRect.Height * 0.5f) - MathF.Round(1f * s));
            CreativeCatalogCategory cat = (CreativeCatalogCategory)t;
            if (cat == CreativeCatalogCategory.All)
            {
                DrawMagnifierIcon(batch, center, MathF.Round(7f * s), s_searchIconColor, MathF.Max(1.5f, 2f * s));
                continue;
            }

            if (cat == CreativeCatalogCategory.SurvivalInventory)
            {
                if (art is not null &&
                    world.Items.Rules.ItemCatalog.TryGetByCode("wooden_chest", out ItemCatalogEntry? chestEntry) &&
                    chestEntry is not null &&
                    art.TryGetItem(chestEntry.Id, out CompiledItemVectorArt? chestArt) &&
                    chestArt is not null)
                {
                    GearIcon.Draw(batch, chestArt, center, tabIconSize, 0, EnchantGlow.None, animTime, quality);
                }
                else
                {
                    DrawChestIcon(batch, center, tabIconSize);
                }

                continue;
            }

            if (art is not null)
            {
                uint iconItemId = ResolveRepresentativeItemId(world.Items.Rules.ItemCatalog, cat);
                if (iconItemId != 0U &&
                    art.TryGetItem(iconItemId, out CompiledItemVectorArt? tabArt) &&
                    tabArt is not null)
                {
                    GearIcon.Draw(batch, tabArt, center, tabIconSize, 0, EnchantGlow.None, animTime, quality);
                }
            }
        }

        // Draw thick vector Red X inside Destroy-Item slot.
        RectangleF trash = CreativeCatalogLayout.GetDestroySlotRect(in layout);
        DrawCrossIcon(
            batch,
            new Vector2(trash.X + (trash.Width * 0.5f), trash.Y + (trash.Height * 0.5f)),
            MathF.Round(10f * s),
            s_trashCrossFill,
            MathF.Max(2.5f, 3.2f * s));

        if (state.CreativeCatalog.IsSurvivalTab)
        {
            return drawn;
        }

        // Hotbar divider line above the 9 hotbar slots + destroy slot.
        RectangleF divider = CreativeCatalogLayout.GetHotbarDividerRect(in layout);
        batch.FillRectangle(in divider, UiPalette.BorderSubtle);

        IReadOnlyList<ItemCatalogEntry> items = state.CreativeCatalog.GetFilteredItems(world.Items.Rules.ItemCatalog);
        int startIdx = state.CreativeCatalog.ScrollRow * CreativeCatalogState.GridColumns;
        float iconSize = MathF.Round(CreativeCatalogLayout.BaseIconSize * s);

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

        RectangleF search = CreativeCatalogLayout.GetSearchBoxRect(in layout);
        DrawMagnifierIcon(
            batch,
            new Vector2(search.X + MathF.Round(13f * s), search.Y + (search.Height * 0.5f)),
            MathF.Round(4.8f * s),
            s_searchIconColor,
            MathF.Max(1.4f, 1.7f * s));

        if (state.CreativeCatalog.SearchInput.Text.Length > 0)
        {
            RectangleF clearRect = CreativeCatalogLayout.GetClearSearchRect(in layout);
            DrawCrossIcon(
                batch,
                new Vector2(clearRect.X + (clearRect.Width * 0.5f), clearRect.Y + (clearRect.Height * 0.5f)),
                MathF.Round(4.5f * s),
                UiPalette.TextMuted,
                MathF.Max(1.5f, 1.8f * s));
        }

        if (font is not null)
        {
            RectangleF caretBounds = GetSearchTextArea(in layout, in search);
            state.CreativeCatalog.SearchInput.DrawCaret(batch, font, in caretBounds);
        }

        int maxScroll = state.CreativeCatalog.MaxScrollRow;
        if (maxScroll > 0)
        {
            RectangleF thumb = CreativeCatalogLayout.GetScrollbarThumbRect(
                in layout,
                state.CreativeCatalog.ScrollRow,
                state.CreativeCatalog.TotalRows,
                maxScroll);
            float midY = thumb.Y + (thumb.Height * 0.5f);
            float gripW = thumb.Width * 0.45f;
            float cx = thumb.X + (thumb.Width * 0.5f);
            for (int g = -1; g <= 1; g++)
            {
                float gy = midY + (g * MathF.Round(4f * s));
                batch.DrawLine(new Vector2(cx - gripW, gy), new Vector2(cx + gripW, gy), UiPalette.BorderOuter, 1f);
            }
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
        if (state.CreativeCatalog.IsSurvivalTab)
        {
            return;
        }

        RectangleF search = CreativeCatalogLayout.GetSearchBoxRect(in layout);
        RectangleF searchTextArea = GetSearchTextArea(in layout, in search);
        state.CreativeCatalog.SearchInput.DrawText(spriteBatch, font, in searchTextArea, GameText.Get("creative.search_placeholder"));

        RectangleF footer = CreativeCatalogLayout.GetFooterHintRect(in layout);
        string hint = NineSliceUiSkin.TruncateToWidth(captionFont, GameText.Get("creative.footer_hint"), footer.Width, UiMetrics.CaptionScale);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, captionFont, hint, in footer, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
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

        if (mouseScreenPos is not { } mp)
        {
            return;
        }

        if (this.TryHitTestCategoryTab(mp, in layout, out CreativeCatalogCategory hoveredTab))
        {
            this.BuildSimpleTooltip(GameText.Get(CategoryKey(hoveredTab)), hint: null);
            RectangleF tip = InventoryModalWidget.ComputeTooltipRect(_simpleTipLines, fonts, in layout, this.HoveredRect(mp, in layout), viewportWidth, viewportHeight, UiMetrics.BodyScale);
            TooltipRenderer.DrawPanel(batch, in tip, UiPalette.BorderActive, layout.Scale);
            return;
        }

        if (this.TryHitTestTrashButton(mp, in layout))
        {
            this.BuildSimpleTooltip(GameText.Get("creative.destroy_item"), GameText.Get("creative.destroy_item_hint"));
            RectangleF tip = InventoryModalWidget.ComputeTooltipRect(_simpleTipLines, fonts, in layout, this.HoveredRect(mp, in layout), viewportWidth, viewportHeight, UiMetrics.BodyScale);
            TooltipRenderer.DrawPanel(batch, in tip, s_trashBorder, layout.Scale);
            return;
        }

        if (!state.CreativeCatalog.IsSurvivalTab &&
            this.TryHitTestCatalogItem(mp, in layout, world.Items.Rules.ItemCatalog, out ItemCatalogEntry? entry) &&
            entry is not null)
        {
            ItemSlot previewSlot = new(entry.Id, 1);
            Span<ItemSlot> carried = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            world.CopyInventorySlots(carried);
            _ = _tooltip.Update(world.Items, (int)entry.Id, in previewSlot, ushort.MaxValue, world.Foods, carried);
            RectangleF tip = InventoryModalWidget.ComputeTooltipRect(_tooltip.Lines, fonts, in layout, this.HoveredRect(mp, in layout), viewportWidth, viewportHeight, UiMetrics.BodyScale);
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
                string qty = _carriedQty.Get(state.CreativeCatalog.CarriedQuantity, static q => $"{q}");
                spriteBatch.DrawOutlinedString(
                    fonts.Numeric,
                    qty,
                    carryPos + new Vector2(MathF.Round(8f * s), MathF.Round(5f * s)),
                    UiPalette.TextPrimary,
                    black,
                    1,
                    UiMetrics.BodyScale);
            }

            return;
        }

        if (mouseScreenPos is not { } mp)
        {
            return;
        }

        if (this.TryHitTestCategoryTab(mp, in layout, out CreativeCatalogCategory hoveredTab))
        {
            this.BuildSimpleTooltip(GameText.Get(CategoryKey(hoveredTab)), hint: null);
            RectangleF tip = InventoryModalWidget.ComputeTooltipRect(_simpleTipLines, fonts, in layout, this.HoveredRect(mp, in layout), viewportWidth, viewportHeight, UiMetrics.BodyScale);
            TooltipRenderer.DrawLines(spriteBatch, fonts, _simpleTipLines, in tip, layout.Scale, UiMetrics.BodyScale);
            return;
        }

        if (this.TryHitTestTrashButton(mp, in layout))
        {
            this.BuildSimpleTooltip(GameText.Get("creative.destroy_item"), GameText.Get("creative.destroy_item_hint"));
            RectangleF tip = InventoryModalWidget.ComputeTooltipRect(_simpleTipLines, fonts, in layout, this.HoveredRect(mp, in layout), viewportWidth, viewportHeight, UiMetrics.BodyScale);
            TooltipRenderer.DrawLines(spriteBatch, fonts, _simpleTipLines, in tip, layout.Scale, UiMetrics.BodyScale);
            return;
        }

        if (!state.CreativeCatalog.IsSurvivalTab &&
            this.TryHitTestCatalogItem(mp, in layout, world.Items.Rules.ItemCatalog, out ItemCatalogEntry? entry) &&
            entry is not null)
        {
            ItemSlot previewSlot = new(entry.Id, 1);
            Span<ItemSlot> carried = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            world.CopyInventorySlots(carried);
            _ = _tooltip.Update(world.Items, (int)entry.Id, in previewSlot, ushort.MaxValue, world.Foods, carried);
            RectangleF tip = InventoryModalWidget.ComputeTooltipRect(_tooltip.Lines, fonts, in layout, this.HoveredRect(mp, in layout), viewportWidth, viewportHeight, UiMetrics.BodyScale);
            TooltipRenderer.DrawLines(spriteBatch, fonts, _tooltip.Lines, in tip, layout.Scale, UiMetrics.BodyScale);
        }
    }

    // The tab, trash slot or catalog cell under the mouse, for the tooltip's anchor.
    private RectangleF HoveredRect(Vector2 mouse, in PlayerModalLayout layout)
    {
        if (this.TryHitTestCategoryTab(mouse, in layout, out CreativeCatalogCategory tab))
        {
            return CreativeCatalogLayout.GetTabRect(in layout, (int)tab, (int)state.CreativeCatalog.ActiveCategory == (int)tab);
        }

        if (this.TryHitTestTrashButton(mouse, in layout))
        {
            return CreativeCatalogLayout.GetDestroySlotRect(in layout);
        }

        for (int slot = 0; slot < CreativeCatalogState.VisibleSlots; slot++)
        {
            RectangleF cell = CreativeCatalogLayout.GetGridSlotRect(in layout, slot);
            if (cell.Contains(mouse))
            {
                return cell;
            }
        }

        return default;
    }

    internal static string CategoryKey(CreativeCatalogCategory category) => category switch
    {
        CreativeCatalogCategory.BuildingAndStations => "creative.tab.building",
        CreativeCatalogCategory.WeaponsAndTools => "creative.tab.weapons",
        CreativeCatalogCategory.ArmorAndAccessories => "creative.tab.armor",
        CreativeCatalogCategory.MaterialsAndOres => "creative.tab.materials",
        CreativeCatalogCategory.FoodAndAlchemy => "creative.tab.consumables",
        CreativeCatalogCategory.TomesAndSpecial => "creative.tab.special",
        CreativeCatalogCategory.All => "creative.tab.all",
        CreativeCatalogCategory.SurvivalInventory => "creative.tab.survival",
        _ => "creative.tab.all",
    };

    private static RectangleF GetSearchTextArea(in PlayerModalLayout layout, in RectangleF search)
    {
        float s = layout.Scale;
        float leftPad = MathF.Round(22f * s);
        float rightPad = MathF.Round(24f * s);
        return new RectangleF(search.X + leftPad, search.Y, MathF.Max(16f, search.Width - leftPad - rightPad), search.Height);
    }

    private void BuildSimpleTooltip(string title, string? hint)
    {
        _simpleTipLines.Clear();
        _simpleTipLines.Add(new ItemTooltipLine(title, UiPalette.TextWarm));
        if (!string.IsNullOrWhiteSpace(hint))
        {
            _simpleTipLines.Add(new ItemTooltipLine(hint, UiPalette.TextMuted));
        }
    }

    private static uint ResolveRepresentativeItemId(ItemCatalog catalog, CreativeCatalogCategory cat)
    {
        string preferred = cat switch
        {
            CreativeCatalogCategory.BuildingAndStations => "wooden_chest",
            CreativeCatalogCategory.WeaponsAndTools => "iron_sword",
            CreativeCatalogCategory.ArmorAndAccessories => "iron_chestplate",
            CreativeCatalogCategory.MaterialsAndOres => "gold_ingot",
            CreativeCatalogCategory.FoodAndAlchemy => "minor_health_potion",
            CreativeCatalogCategory.TomesAndSpecial => "enchant_scroll_greater",
            CreativeCatalogCategory.All or CreativeCatalogCategory.SurvivalInventory => string.Empty,
            _ => string.Empty,
        };

        if (preferred.Length > 0 && catalog.TryGetByCode(preferred, out ItemCatalogEntry? hit) && hit is not null)
        {
            return hit.Id;
        }

        ReadOnlySpan<ItemCatalogEntry> all = catalog.All;
        for (int i = 0; i < all.Length; i++)
        {
            if (CreativeCatalogState.MatchesCategory(all[i], cat))
            {
                return all[i].Id;
            }
        }

        return 0U;
    }

    private static void DrawMagnifierIcon(GeometryBatch batch, Vector2 center, float radius, ColorRgba color, float thickness)
    {
        Vector2 lensCenter = center + new Vector2(-radius * 0.25f, -radius * 0.25f);
        batch.DrawCircle(lensCenter, radius, color, 14, thickness);
        Vector2 dir = Vector2.Normalize(new Vector2(1f, 1f));
        batch.DrawLine(
            lensCenter + (dir * (radius * 0.85f)),
            lensCenter + (dir * (radius * 2.0f)),
            color,
            thickness * 1.15f);
    }

    private static void DrawCrossIcon(GeometryBatch batch, Vector2 center, float halfSpan, ColorRgba color, float thickness)
    {
        batch.DrawLine(
            new Vector2(center.X - halfSpan, center.Y - halfSpan),
            new Vector2(center.X + halfSpan, center.Y + halfSpan),
            color,
            thickness);
        batch.DrawLine(
            new Vector2(center.X + halfSpan, center.Y - halfSpan),
            new Vector2(center.X - halfSpan, center.Y + halfSpan),
            color,
            thickness);
    }

    private static void DrawChestIcon(GeometryBatch batch, Vector2 center, float size)
    {
        float w = size * 0.82f;
        float h = size * 0.72f;
        RectangleF body = new(center.X - (w * 0.5f), center.Y - (h * 0.5f), w, h);
        batch.FillRectangle(in body, s_chestWood);
        batch.FillRectangle(new RectangleF(body.X, body.Y, body.Width, h * 0.36f), s_chestLid);
        batch.DrawRectangle(in body, s_chestTrim, 1.5f);
        float lockW = MathF.Max(3f, w * 0.2f);
        float lockH = MathF.Max(4f, h * 0.28f);
        batch.FillRectangle(new RectangleF(center.X - (lockW * 0.5f), body.Y + (h * 0.24f), lockW, lockH), s_chestLock);
    }
}
