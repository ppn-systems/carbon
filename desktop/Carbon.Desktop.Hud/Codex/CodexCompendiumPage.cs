// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>
/// Compendium tab page of <see cref="CodexModalWidget"/>: scrollable grid of discovered consumables,
/// weapons, and armor plus inspector panel (ADR-079, SRP).
/// </summary>
internal sealed class CodexCompendiumPage
{
    private readonly List<ItemCatalogEntry> _compendiumItems = new(256);

    public void Prepare(IWorldReadModel world)
    {
        _compendiumItems.Clear();
        ReadOnlySpan<ItemCatalogEntry> all = world.Items.Rules.ItemCatalog.All;
        for (int i = 0; i < all.Length; i++)
        {
            ItemCatalogEntry entry = all[i];
            if (entry.Category is ItemCategory.Consumable or ItemCategory.Weapon or ItemCategory.Armor)
            {
                _compendiumItems.Add(entry);
            }
        }
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in CodexModalLayout layout,
        CodexModalState state,
        Vector2? mouse)
    {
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
        CodexView codex,
        IVectorArtLibrary? art,
        bool isCreative)
    {
        if (art is null)
        {
            return;
        }

        float s = layout.Scale;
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
        if (selItem is not null && (isCreative || codex.IsItemDiscovered((ushort)selItem.Id)) &&
            art.TryGetItem(selItem.Id, out CompiledItemVectorArt? selIcon) && selIcon is not null)
        {
            RectangleF iconBox = new(layout.RightPane.X + MathF.Round(16f * s), layout.RightPane.Y + MathF.Round(16f * s), MathF.Round(72f * s), MathF.Round(72f * s));
            batch.FillRectangle(in iconBox, new ColorRgba(10, 14, 22, 220));
            batch.DrawRectangle(in iconBox, UiPalette.BorderSubtle, 1f);
            VectorRigRenderer.DrawItemIcon(batch, selIcon, new Vector2(iconBox.X + (iconBox.Width * 0.5f), iconBox.Y + (iconBox.Height * 0.5f)), MathF.Round(52f * s));
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in CodexModalLayout layout,
        CodexModalState state,
        CodexView codex,
        bool isCreative)
    {
        float s = layout.Scale;
        ColorRgba outline = new(8, 10, 16, 255);
        spriteBatch.DrawOutlinedString(font, GameText.Format("codex.compendium_progress", new TextArg("count", isCreative ? _compendiumItems.Count : codex.DiscoveredItemCount), new TextArg("total", _compendiumItems.Count)), new Vector2(layout.LeftPane.X + MathF.Round(12f * s), layout.LeftPane.Y + MathF.Round(10f * s)), UiPalette.TextWarm, outline, 1, 0.90f);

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
        float iy = layout.RightPane.Y + MathF.Round(22f * s);
        spriteBatch.DrawOutlinedString(font, disc ? selItem.Name : GameText.Get("codex.unknown_entry"), new Vector2(ix, iy), UiPalette.TextWarm, outline, 1, 1.0f);
        if (disc && selItem.EquipSlot is EquipmentSlotKind.Head or EquipmentSlotKind.Chest or EquipmentSlotKind.Legs or EquipmentSlotKind.Feet)
        {
            spriteBatch.DrawOutlinedString(font, GameText.Get("codex.wardrobe_appearance_unlocked"), new Vector2(layout.RightPane.X + MathF.Round(16f * s), layout.RightPane.Y + MathF.Round(108f * s)), new ColorRgba(110, 231, 183, 255), outline, 1, 0.90f);
        }
    }

    public void HandleClick(Vector2 mousePos, in CodexModalLayout layout, CodexModalState state, IWorldReadModel world)
    {
        this.Prepare(world);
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
    }

    public bool HandleScroll(int step, CodexModalState state, IWorldReadModel world)
    {
        this.Prepare(world);
        int totalRows = (_compendiumItems.Count + CodexModalLayout.CompendiumColumns - 1) / CodexModalLayout.CompendiumColumns;
        int maxComp = Math.Max(0, totalRows - CodexModalLayout.CompendiumVisibleRows);
        state.CompendiumScrollRow = Math.Clamp(state.CompendiumScrollRow + step, 0, maxComp);
        return true;
    }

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
