// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>
/// Compendium tab page of <see cref="CodexModalWidget"/>: category-filtered grid of all game items,
/// vertical scrollbar, localized inspector (stats, rarity, food, hint), and crafting/smelting recipes (ADR-079, SRP).
/// </summary>
internal sealed class CodexCompendiumPage
{
    private readonly List<ItemCatalogEntry> _compendiumItems = new(256);
    private readonly List<ItemTooltipLine> _detailLines = new(16);

    public void Prepare(IWorldReadModel world, CodexModalState state)
    {
        _compendiumItems.Clear();
        ReadOnlySpan<ItemCatalogEntry> all = world.Items.Rules.ItemCatalog.All;
        for (int i = 0; i < all.Length; i++)
        {
            ItemCatalogEntry entry = all[i];
            if (entry.Id is > 0U and <= ushort.MaxValue && MatchesFilter(entry.Category, state.CompendiumFilter))
            {
                _compendiumItems.Add(entry);
            }
        }

        int totalRows = (_compendiumItems.Count + CodexModalLayout.CompendiumColumns - 1) / CodexModalLayout.CompendiumColumns;
        int maxScroll = Math.Max(0, totalRows - CodexModalLayout.CompendiumVisibleRows);
        if (state.CompendiumScrollRow > maxScroll)
        {
            state.CompendiumScrollRow = maxScroll;
        }
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in CodexModalLayout layout,
        CodexModalState state,
        Vector2? mouse)
    {
        for (int f = 0; f < 4; f++)
        {
            RectangleF chip = layout.GetFilterChipRect(f);
            bool active = (int)state.CompendiumFilter == f;
            bool hover = mouse.HasValue && chip.Contains(mouse.Value);
            skin.DrawButton(spriteBatch, in chip, active ? UiPalette.ConfirmFill : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill), active ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
        }

        int cStart = state.CompendiumScrollRow * CodexModalLayout.CompendiumColumns;
        int cMax = CodexModalLayout.CompendiumColumns * CodexModalLayout.CompendiumVisibleRows;
        ItemCatalogEntry? selectedItem = this.ResolveSelectedItem(state);
        for (int i = 0; i < cMax && cStart + i < _compendiumItems.Count; i++)
        {
            ItemCatalogEntry item = _compendiumItems[cStart + i];
            RectangleF cell = layout.GetCompendiumCellRect(i);
            bool selected = item.Id == selectedItem?.Id;
            bool hover = mouse.HasValue && cell.Contains(mouse.Value);
            skin.DrawInset(spriteBatch, in cell, selected ? UiPalette.ConfirmFill : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill), selected ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
        }
    }

    public void DrawGeometry(
        GeometryBatch batch,
        in CodexModalLayout layout,
        CodexModalState state,
        IWorldReadModel world,
        CodexView codex,
        IVectorArtLibrary? art,
        bool isCreative)
    {
        if (art is null)
        {
            return;
        }

        float s = layout.Scale;
        int totalRows = (_compendiumItems.Count + CodexModalLayout.CompendiumColumns - 1) / CodexModalLayout.CompendiumColumns;
        if (totalRows > CodexModalLayout.CompendiumVisibleRows)
        {
            RectangleF track = layout.GetCompendiumScrollbarTrack();
            RectangleF thumb = CodexModalLayout.ComputeScrollbarThumb(in track, state.CompendiumScrollRow, CodexModalLayout.CompendiumVisibleRows, totalRows);
            batch.FillRectangle(in track, new ColorRgba(12, 16, 24, 210));
            batch.FillRectangle(in thumb, new ColorRgba(148, 163, 184, 220));
        }

        int cStart = state.CompendiumScrollRow * CodexModalLayout.CompendiumColumns;
        int cMax = CodexModalLayout.CompendiumColumns * CodexModalLayout.CompendiumVisibleRows;
        for (int i = 0; i < cMax && cStart + i < _compendiumItems.Count; i++)
        {
            ItemCatalogEntry item = _compendiumItems[cStart + i];
            bool discovered = isCreative || codex.IsItemDiscovered((ushort)item.Id);
            if (discovered && art.TryGetItem(item.Id, out CompiledItemVectorArt? icon) && icon is not null)
            {
                RectangleF cell = layout.GetCompendiumCellRect(i);
                VectorRigRenderer.DrawItemIcon(batch, icon, new Vector2(cell.X + (cell.Width * 0.5f), cell.Y + (cell.Height * 0.5f)), MathF.Round(26f * s));
            }
        }

        ItemCatalogEntry? selItem = this.ResolveSelectedItem(state);
        if (selItem is null)
        {
            return;
        }

        bool selDisc = isCreative || codex.IsItemDiscovered((ushort)selItem.Id);
        if (selDisc && art.TryGetItem(selItem.Id, out CompiledItemVectorArt? selIcon) && selIcon is not null)
        {
            RectangleF iconBox = new(layout.RightPane.X + MathF.Round(16f * s), layout.RightPane.Y + MathF.Round(16f * s), MathF.Round(72f * s), MathF.Round(72f * s));
            batch.FillRectangle(in iconBox, new ColorRgba(10, 14, 22, 220));
            batch.DrawRectangle(in iconBox, UiPalette.BorderSubtle, 1f);
            VectorRigRenderer.DrawItemIcon(batch, selIcon, new Vector2(iconBox.X + (iconBox.Width * 0.5f), iconBox.Y + (iconBox.Height * 0.5f)), MathF.Round(52f * s));
        }

        if (selDisc && TryFindPrimaryRecipe(world.Items.Rules, selItem.Id, out CraftingRecipe? recipe) && recipe is not null)
        {
            float recY = layout.RightPane.Bottom - MathF.Round(84f * s);
            float ingX = layout.RightPane.X + MathF.Round(16f * s);
            for (int r = 0; r < recipe.Ingredients.Count && r < 5; r++)
            {
                RectangleF rBox = new(ingX + (r * MathF.Round(96f * s)), recY + MathF.Round(26f * s), MathF.Round(36f * s), MathF.Round(36f * s));
                batch.FillRectangle(in rBox, UiPalette.SlotFill);
                batch.DrawRectangle(in rBox, UiPalette.BorderSubtle, 1f);
                if (art.TryGetItem(recipe.Ingredients[r].ItemId, out CompiledItemVectorArt? ingArt) && ingArt is not null)
                {
                    VectorRigRenderer.DrawItemIcon(batch, ingArt, new Vector2(rBox.X + (rBox.Width * 0.5f), rBox.Y + (rBox.Height * 0.5f)), MathF.Round(24f * s));
                }
            }
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in CodexModalLayout layout,
        CodexModalState state,
        IWorldReadModel world,
        CodexView codex,
        bool isCreative)
    {
        float s = layout.Scale;
        ColorRgba outline = new(8, 10, 16, 255);

        for (int f = 0; f < 4; f++)
        {
            string fKey = f switch
            {
                0 => "codex.item_filter.all",
                1 => "codex.item_filter.gear",
                2 => "codex.item_filter.consumables",
                _ => "codex.item_filter.materials",
            };
            RectangleF chip = layout.GetFilterChipRect(f);
            NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get(fKey), in chip, chip.Width - 6f, (int)state.CompendiumFilter == f ? UiPalette.TextWarm : UiPalette.TextMuted, outline, 0.80f);
        }

        int discoveredInFilter = 0;
        if (isCreative)
        {
            discoveredInFilter = _compendiumItems.Count;
        }
        else
        {
            for (int i = 0; i < _compendiumItems.Count; i++)
            {
                if (codex.IsItemDiscovered((ushort)_compendiumItems[i].Id))
                {
                    discoveredInFilter++;
                }
            }
        }

        spriteBatch.DrawOutlinedString(
            font,
            GameText.Format("codex.compendium_progress", new TextArg("count", discoveredInFilter), new TextArg("total", _compendiumItems.Count)),
            new Vector2(layout.LeftPane.X + MathF.Round(10f * s), layout.LeftPane.Y + MathF.Round(39f * s)),
            UiPalette.TextWarm,
            outline,
            1,
            0.88f);

        int cStart = state.CompendiumScrollRow * CodexModalLayout.CompendiumColumns;
        int cMax = CodexModalLayout.CompendiumColumns * CodexModalLayout.CompendiumVisibleRows;
        for (int i = 0; i < cMax && cStart + i < _compendiumItems.Count; i++)
        {
            ItemCatalogEntry item = _compendiumItems[cStart + i];
            if (!isCreative && !codex.IsItemDiscovered((ushort)item.Id))
            {
                RectangleF cell = layout.GetCompendiumCellRect(i);
                NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, "?", in cell, cell.Width, UiPalette.TextMuted, outline, 0.95f);
            }
        }

        ItemCatalogEntry? selItem = this.ResolveSelectedItem(state);
        if (selItem is null)
        {
            return;
        }

        bool disc = isCreative || codex.IsItemDiscovered((ushort)selItem.Id);
        float ix = layout.RightPane.X + MathF.Round(102f * s);
        float iy = layout.RightPane.Y + MathF.Round(20f * s);
        if (!disc)
        {
            spriteBatch.DrawOutlinedString(font, GameText.Get("codex.unknown_entry"), new Vector2(ix, iy), UiPalette.TextWarm, outline, 1, 1.0f);
            return;
        }

        float maxDur = world.Items.Rules.Items.TryGet(selItem.Id, out ItemArchetype? arch) && arch is not null ? arch.MaxDurability : 0f;
        ItemSlot syntheticSlot = new(selItem.Id, 1, Durability: maxDur);
        Span<ItemSlot> carried = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(carried);
        ItemTooltipBuilder.Build(world.Items, in syntheticSlot, slotIndex: 0, ushort.MaxValue, _detailLines, world.Foods, carried);

        if (_detailLines.Count > 0)
        {
            spriteBatch.DrawOutlinedString(font, _detailLines[0].Text, new Vector2(ix, iy), _detailLines[0].Color, outline, 1, 1.05f);
        }

        if (_detailLines.Count > 1)
        {
            spriteBatch.DrawOutlinedString(font, _detailLines[1].Text, new Vector2(ix, iy + MathF.Round(26f * s)), _detailLines[1].Color, outline, 1, 0.86f);
        }

        float bodyX = layout.RightPane.X + MathF.Round(16f * s);
        float bodyY = layout.RightPane.Y + MathF.Round(102f * s);
        float maxBodyY = layout.RightPane.Bottom - MathF.Round(96f * s);
        TextLayoutOptions wrapOpts = new(maxWidth: layout.RightPane.Width - MathF.Round(32f * s), wordWrap: true, lineSpacing: MathF.Round(3f * s));
        for (int l = 2; l < _detailLines.Count && bodyY < maxBodyY; l++)
        {
            ItemTooltipLine line = _detailLines[l];
            spriteBatch.DrawOutlinedString(font, line.Text, new Vector2(bodyX, bodyY), in wrapOpts, line.Color, outline, 1, 0.88f);
            float h = font.MeasureString(line.Text, in wrapOpts, 0.88f).Height;
            bodyY += h + MathF.Round(6f * s);
        }

        if (TryFindPrimaryRecipe(world.Items.Rules, selItem.Id, out CraftingRecipe? recipe) && recipe is not null)
        {
            float recY = layout.RightPane.Bottom - MathF.Round(84f * s);
            string stationName = GameText.Get(StationKey(recipe.Station));
            spriteBatch.DrawOutlinedString(font, $"{GameText.Get("codex.recipe_header")}  ({stationName})", new Vector2(bodyX, recY), UiPalette.TextWarm, outline, 1, 0.90f);

            for (int r = 0; r < recipe.Ingredients.Count && r < 5; r++)
            {
                RecipeIngredient ing = recipe.Ingredients[r];
                float cellX = bodyX + (r * MathF.Round(96f * s));
                float textX = cellX + MathF.Round(42f * s);
                float textY = recY + MathF.Round(28f * s);
                spriteBatch.DrawOutlinedString(font, $"x{ing.Quantity}", new Vector2(textX, textY), UiPalette.TextWarm, outline, 1, 0.84f);
                string ingName = world.Items.Rules.ItemCatalog.TryGet(ing.ItemId, out ItemCatalogEntry? ingEntry) && ingEntry is not null
                    ? GameText.ItemName(ingEntry.Code, ingEntry.Name)
                    : world.Items.Rules.GetDisplayName(ing.ItemId);
                RectangleF nameBox = new(textX, textY + MathF.Round(16f * s), MathF.Round(52f * s), MathF.Round(18f * s));
                NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, ingName, new Vector2(nameBox.X, nameBox.Y), nameBox.Width, UiPalette.TextMuted, outline, 0.76f);
            }
        }
    }

    public void HandleClick(Vector2 mousePos, in CodexModalLayout layout, CodexModalState state, IWorldReadModel world)
    {
        for (int f = 0; f < 4; f++)
        {
            if (layout.GetFilterChipRect(f).Contains(mousePos))
            {
                state.CompendiumFilter = (CodexCompendiumFilter)f;
                state.CompendiumScrollRow = 0;
                this.Prepare(world, state);
                state.SelectedCompendiumItemId = _compendiumItems.Count > 0 ? (ushort)_compendiumItems[0].Id : (ushort)0;
                return;
            }
        }

        this.Prepare(world, state);
        int totalRows = (_compendiumItems.Count + CodexModalLayout.CompendiumColumns - 1) / CodexModalLayout.CompendiumColumns;
        if (totalRows > CodexModalLayout.CompendiumVisibleRows)
        {
            RectangleF track = layout.GetCompendiumScrollbarTrack();
            if (track.Contains(mousePos))
            {
                int maxScroll = totalRows - CodexModalLayout.CompendiumVisibleRows;
                float t = Math.Clamp((mousePos.Y - track.Y) / MathF.Max(1f, track.Height), 0f, 1f);
                state.CompendiumScrollRow = (int)MathF.Round(t * maxScroll);
                return;
            }
        }

        int cStart = state.CompendiumScrollRow * CodexModalLayout.CompendiumColumns;
        int cMax = CodexModalLayout.CompendiumColumns * CodexModalLayout.CompendiumVisibleRows;
        for (int i = 0; i < cMax && cStart + i < _compendiumItems.Count; i++)
        {
            if (layout.GetCompendiumCellRect(i).Contains(mousePos))
            {
                state.SelectedCompendiumItemId = (ushort)_compendiumItems[cStart + i].Id;
                return;
            }
        }

        ItemCatalogEntry? selItem = this.ResolveSelectedItem(state);
        if (selItem is not null &&
            (world.IsLocalPlayerCreative || world.Codex.IsItemDiscovered((ushort)selItem.Id)) &&
            TryFindPrimaryRecipe(world.Items.Rules, selItem.Id, out CraftingRecipe? recipe) &&
            recipe is not null)
        {
            float s = layout.Scale;
            float recY = layout.RightPane.Bottom - MathF.Round(84f * s);
            float ingX = layout.RightPane.X + MathF.Round(16f * s);
            for (int r = 0; r < recipe.Ingredients.Count && r < 5; r++)
            {
                RectangleF rBox = new(ingX + (r * MathF.Round(96f * s)), recY + MathF.Round(26f * s), MathF.Round(36f * s), MathF.Round(36f * s));
                if (rBox.Contains(mousePos))
                {
                    state.CompendiumFilter = CodexCompendiumFilter.All;
                    state.SelectedCompendiumItemId = (ushort)recipe.Ingredients[r].ItemId;
                    return;
                }
            }
        }
    }

    public bool HandleScroll(int step, CodexModalState state, IWorldReadModel world)
    {
        this.Prepare(world, state);
        int totalRows = (_compendiumItems.Count + CodexModalLayout.CompendiumColumns - 1) / CodexModalLayout.CompendiumColumns;
        int maxComp = Math.Max(0, totalRows - CodexModalLayout.CompendiumVisibleRows);
        state.CompendiumScrollRow = Math.Clamp(state.CompendiumScrollRow + step, 0, maxComp);
        return true;
    }

    internal static bool MatchesFilter(ItemCategory category, CodexCompendiumFilter filter) => filter switch
    {
        CodexCompendiumFilter.All => category != ItemCategory.None,
        CodexCompendiumFilter.Gear => category is ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.Tool or ItemCategory.Accessory,
        CodexCompendiumFilter.Consumables => category == ItemCategory.Consumable,
        CodexCompendiumFilter.Materials => category is ItemCategory.Resource or ItemCategory.Placeable or ItemCategory.Quest,
        _ => category != ItemCategory.None,
    };

    private static bool TryFindPrimaryRecipe(ItemRules rules, uint outputItemId, out CraftingRecipe? recipe)
    {
        ReadOnlySpan<CraftingRecipe> recipes = rules.Recipes.All;
        for (int i = 0; i < recipes.Length; i++)
        {
            if (recipes[i].Output.ItemId == outputItemId)
            {
                recipe = recipes[i];
                return true;
            }
        }

        recipe = null;
        return false;
    }

    private static string StationKey(CraftingStation station) => station switch
    {
        CraftingStation.None => "craft.station.hand",
        CraftingStation.Workbench => "craft.station.workbench",
        CraftingStation.Forge => "craft.station.forge",
        CraftingStation.Stove => "craft.station.stove",
        CraftingStation.Alchemy => "craft.station.shrine",
        CraftingStation.Furnace => "craft.station.furnace",
        _ => "craft.station.generic",
    };

    private ItemCatalogEntry? ResolveSelectedItem(CodexModalState state)
    {
        for (int i = 0; i < _compendiumItems.Count; i++)
        {
            if (_compendiumItems[i].Id == state.SelectedCompendiumItemId)
            {
                return _compendiumItems[i];
            }
        }

        return _compendiumItems.Count > 0 ? _compendiumItems[0] : null;
    }
}
