// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>
/// 4-tab <c>[J]</c> Bestiary / World Atlas / Compendium / Cosmetic Wardrobe modal (ADR-079).
/// </summary>
internal sealed class CodexModalWidget
{
    private const int TierTwoKillsThreshold = 5;
    private const int TierThreeKillsThreshold = 10;
    private const int TotalBiomes = 16;

    private readonly List<MonsterDefinition> _filteredMonsters = new(64);
    private readonly List<ItemCatalogEntry> _compendiumItems = new(256);
    private readonly List<ushort> _wardrobeOptions = new(64);
    private readonly List<MonsterDefinition> _biomeNativeMonsters = new(16);

    /// <summary>Renders the full Codex &amp; Cosmetic Wardrobe modal.</summary>
    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        Matrix4x4 screenProj,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        CodexModalState state,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouse,
        float animTime)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(geometryBatch);
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(state);

        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        CodexView codex = world.Codex;
        bool isCreative = world.IsLocalPlayerCreative;

        this.RebuildFilteredMonsters(world, state.BestiaryFilter);
        this.RebuildCompendiumItems(world);
        this.RebuildWardrobeOptions(world, state.SelectedWardrobeSlotIndex);

        // 1. Nine-slice frame, tabs & panels
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        skin.DrawWindow(spriteBatch, layout.Window, UiPalette.BorderOuter, bodyAlpha: 246);

        bool hoverClose = mouse.HasValue && layout.CloseButton.Contains(mouse.Value);
        skin.DrawButton(spriteBatch, layout.CloseButton, hoverClose ? UiPalette.DangerHoverFill : UiPalette.DangerFill, UiPalette.DangerBorder);

        for (int t = 0; t < 4; t++)
        {
            CodexModalTab tab = (CodexModalTab)t;
            RectangleF tabRect = layout.GetTabRect(tab);
            bool active = state.ActiveTab == tab;
            bool hover = mouse.HasValue && tabRect.Contains(mouse.Value);
            ColorRgba fill = active ? UiPalette.ConfirmFill : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill);
            ColorRgba border = active ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle;
            skin.DrawButton(spriteBatch, in tabRect, fill, border);
        }

        skin.DrawCard(spriteBatch, layout.LeftPane, UiPalette.BorderSubtle, bodyAlpha: 224);
        skin.DrawCard(spriteBatch, layout.RightPane, UiPalette.BorderSubtle, bodyAlpha: 224);
        this.DrawTabSpecificSkins(spriteBatch, skin, in layout, state, codex, isCreative, mouse);
        spriteBatch.End();

        // 2. Vector geometry (close X, biome swatches, portraits, paper-doll, item icons)
        geometryBatch.Begin(screenProj);
        DrawCloseCross(geometryBatch, layout.CloseButton, layout.Scale);
        this.DrawTabSpecificGeometry(geometryBatch, in layout, state, world, codex, art, isCreative, mouse, animTime);
        geometryBatch.End();

        // 3. Text layer
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        this.DrawChromeText(spriteBatch, font, in layout, state, world, codex, isCreative);
        this.DrawTabSpecificText(spriteBatch, font, in layout, state, world, codex, isCreative, mouse);
        spriteBatch.End();
    }

    /// <summary>Handles left-clicks inside the Codex modal; returns whether the modal should remain open.</summary>
    public bool HandleClick(
        Vector2 mousePos,
        CodexModalState state,
        IWorldReadModel world,
        ICodexSession actions,
        int viewportWidth,
        int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(actions);

        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        if (layout.CloseButton.Contains(mousePos) || !layout.Window.Contains(mousePos))
        {
            return false;
        }

        for (int t = 0; t < 4; t++)
        {
            CodexModalTab tab = (CodexModalTab)t;
            if (layout.GetTabRect(tab).Contains(mousePos))
            {
                state.ActiveTab = tab;
                return true;
            }
        }

        switch (state.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                this.HandleBestiaryClick(mousePos, in layout, state, world);
                break;

            case CodexModalTab.Biomes:
                for (int i = 0; i < TotalBiomes; i++)
                {
                    if (layout.GetBiomeCellRect(i).Contains(mousePos))
                    {
                        state.SelectedBiomeIndex = i;
                        break;
                    }
                }

                break;

            case CodexModalTab.Compendium:
                this.RebuildCompendiumItems(world);
                int cStart = state.CompendiumScrollRow * CodexModalLayout.CompendiumColumns;
                int cMax = CodexModalLayout.CompendiumColumns * CodexModalLayout.CompendiumVisibleRows;
                for (int i = 0; i < cMax && cStart + i < _compendiumItems.Count; i++)
                {
                    if (layout.GetCompendiumCellRect(i).Contains(mousePos))
                    {
                        state.SelectedCompendiumItemId = (ushort)_compendiumItems[cStart + i].Id;
                        break;
                    }
                }

                break;

            case CodexModalTab.Wardrobe:
                this.HandleWardrobeClick(mousePos, in layout, state, world, actions);
                break;

            default:
                break;
        }

        return true;
    }

    /// <summary>Handles mouse-wheel scrolling inside the active Codex tab.</summary>
    public bool HandleScroll(int delta, Vector2 mousePos, CodexModalState state, IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        if (delta == 0)
        {
            return false;
        }

        CodexModalLayout layout = CodexModalLayout.Compute(viewportWidth, viewportHeight);
        if (!layout.Window.Contains(mousePos))
        {
            return false;
        }

        int step = delta > 0 ? -1 : 1;
        switch (state.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                this.RebuildFilteredMonsters(world, state.BestiaryFilter);
                int maxBestiary = Math.Max(0, _filteredMonsters.Count - CodexModalLayout.BestiaryVisibleRows);
                state.BestiaryScrollRow = Math.Clamp(state.BestiaryScrollRow + step, 0, maxBestiary);
                return true;

            case CodexModalTab.Compendium:
                this.RebuildCompendiumItems(world);
                int totalRows = (_compendiumItems.Count + CodexModalLayout.CompendiumColumns - 1) / CodexModalLayout.CompendiumColumns;
                int maxComp = Math.Max(0, totalRows - CodexModalLayout.CompendiumVisibleRows);
                state.CompendiumScrollRow = Math.Clamp(state.CompendiumScrollRow + step, 0, maxComp);
                return true;

            case CodexModalTab.Wardrobe:
                if (layout.LeftPane.Contains(mousePos))
                {
                    this.RebuildWardrobeOptions(world, state.SelectedWardrobeSlotIndex);
                    int optRows = (_wardrobeOptions.Count + CodexModalLayout.WardrobePickerColumns - 1) / CodexModalLayout.WardrobePickerColumns;
                    int maxPick = Math.Max(0, optRows - CodexModalLayout.WardrobePickerVisibleRows);
                    state.WardrobePickerScrollRow = Math.Clamp(state.WardrobePickerScrollRow + step, 0, maxPick);
                    return true;
                }

                if (layout.RightPane.Contains(mousePos))
                {
                    int maxTitles = Math.Max(0, CodexTitleKeys.MaxTitleId + 1 - CodexModalLayout.WardrobeTitleVisibleRows);
                    state.WardrobeTitleScrollRow = Math.Clamp(state.WardrobeTitleScrollRow + step, 0, maxTitles);
                    return true;
                }

                return false;

            case CodexModalTab.Biomes:
            default:
                return false;
        }
    }

    private void HandleBestiaryClick(Vector2 mousePos, in CodexModalLayout layout, CodexModalState state, IWorldReadModel world)
    {
        for (int f = 0; f < 4; f++)
        {
            if (layout.GetFilterChipRect(f).Contains(mousePos))
            {
                state.BestiaryFilter = (CodexBestiaryFilter)f;
                state.BestiaryScrollRow = 0;
                this.RebuildFilteredMonsters(world, state.BestiaryFilter);
                state.SelectedMonsterArchetypeId = _filteredMonsters.Count > 0 ? _filteredMonsters[0].ArchetypeId : (ushort)0;
                return;
            }
        }

        this.RebuildFilteredMonsters(world, state.BestiaryFilter);
        int start = state.BestiaryScrollRow;
        for (int i = 0; i < CodexModalLayout.BestiaryVisibleRows && start + i < _filteredMonsters.Count; i++)
        {
            if (layout.GetBestiaryRowRect(i).Contains(mousePos))
            {
                state.SelectedMonsterArchetypeId = _filteredMonsters[start + i].ArchetypeId;
                return;
            }
        }
    }

    private void HandleWardrobeClick(Vector2 mousePos, in CodexModalLayout layout, CodexModalState state, IWorldReadModel world, ICodexSession actions)
    {
        for (byte slot = 0; slot < CosmeticSlotIds.SlotCount; slot++)
        {
            if (layout.GetWardrobeSlotRect(slot).Contains(mousePos))
            {
                state.SelectedWardrobeSlotIndex = slot;
                state.WardrobePickerScrollRow = 0;
                return;
            }
        }

        this.RebuildWardrobeOptions(world, state.SelectedWardrobeSlotIndex);
        int pStart = state.WardrobePickerScrollRow * CodexModalLayout.WardrobePickerColumns;
        int pMax = CodexModalLayout.WardrobePickerColumns * CodexModalLayout.WardrobePickerVisibleRows;
        CodexView codex = world.Codex;
        bool isCreative = world.IsLocalPlayerCreative;

        for (int i = 0; i < pMax && pStart + i < _wardrobeOptions.Count; i++)
        {
            if (layout.GetWardrobePickerCellRect(i).Contains(mousePos))
            {
                ushort targetId = _wardrobeOptions[pStart + i];
                if (targetId == CosmeticSlotIds.None || targetId == CosmeticSlotIds.Hidden || isCreative || codex.IsItemDiscovered(targetId))
                {
                    _ = actions.TryEquipCosmetic(state.SelectedWardrobeSlotIndex, targetId);
                }

                return;
            }
        }

        int totalTitles = CodexTitleKeys.MaxTitleId + 1;
        for (int i = 0; i < CodexModalLayout.WardrobeTitleVisibleRows && state.WardrobeTitleScrollRow + i < totalTitles; i++)
        {
            if (layout.GetWardrobeTitleRowRect(i).Contains(mousePos))
            {
                ushort titleId = (ushort)(state.WardrobeTitleScrollRow + i);
                if (titleId == 0 || isCreative || codex.IsTitleUnlocked(titleId))
                {
                    _ = actions.TryEquipTitle(titleId);
                }

                return;
            }
        }
    }

    private void DrawTabSpecificSkins(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in CodexModalLayout layout,
        CodexModalState state,
        CodexView codex,
        bool isCreative,
        Vector2? mouse)
    {
        switch (state.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                for (int f = 0; f < 4; f++)
                {
                    RectangleF chip = layout.GetFilterChipRect(f);
                    bool active = (int)state.BestiaryFilter == f;
                    bool hover = mouse.HasValue && chip.Contains(mouse.Value);
                    skin.DrawButton(spriteBatch, in chip, active ? UiPalette.ConfirmFill : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill), active ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
                }

                for (int i = 0; i < CodexModalLayout.BestiaryVisibleRows && state.BestiaryScrollRow + i < _filteredMonsters.Count; i++)
                {
                    MonsterDefinition def = _filteredMonsters[state.BestiaryScrollRow + i];
                    RectangleF row = layout.GetBestiaryRowRect(i);
                    bool selected = def.ArchetypeId == this.ResolveSelectedMonster(state)?.ArchetypeId;
                    bool hover = mouse.HasValue && row.Contains(mouse.Value);
                    skin.DrawInset(spriteBatch, in row, selected ? UiPalette.ConfirmFill : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill), selected ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
                }

                break;

            case CodexModalTab.Biomes:
                for (int i = 0; i < TotalBiomes; i++)
                {
                    RectangleF cell = layout.GetBiomeCellRect(i);
                    bool selected = state.SelectedBiomeIndex == i;
                    bool hover = mouse.HasValue && cell.Contains(mouse.Value);
                    skin.DrawInset(spriteBatch, in cell, selected ? UiPalette.ConfirmFill : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill), selected ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
                }

                break;

            case CodexModalTab.Compendium:
                int cStart = state.CompendiumScrollRow * CodexModalLayout.CompendiumColumns;
                int cMax = CodexModalLayout.CompendiumColumns * CodexModalLayout.CompendiumVisibleRows;
                for (int i = 0; i < cMax && cStart + i < _compendiumItems.Count; i++)
                {
                    ItemCatalogEntry item = _compendiumItems[cStart + i];
                    RectangleF cell = layout.GetCompendiumCellRect(i);
                    bool selected = item.Id == this.ResolveSelectedCompendiumItem(state)?.Id;
                    bool hover = mouse.HasValue && cell.Contains(mouse.Value);
                    skin.DrawInset(spriteBatch, in cell, selected ? UiPalette.ConfirmFill : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill), selected ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
                }

                break;

            case CodexModalTab.Wardrobe:
                for (byte s = 0; s < CosmeticSlotIds.SlotCount; s++)
                {
                    RectangleF slotRect = layout.GetWardrobeSlotRect(s);
                    bool selected = state.SelectedWardrobeSlotIndex == s;
                    bool hover = mouse.HasValue && slotRect.Contains(mouse.Value);
                    skin.DrawButton(spriteBatch, in slotRect, selected ? UiPalette.ConfirmFill : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill), selected ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
                }

                int pStart = state.WardrobePickerScrollRow * CodexModalLayout.WardrobePickerColumns;
                int pMax = CodexModalLayout.WardrobePickerColumns * CodexModalLayout.WardrobePickerVisibleRows;
                ushort currentOverride = state.SelectedWardrobeSlotIndex switch
                {
                    CosmeticSlotIds.HeadSlotIndex => codex.CosmeticHeadId,
                    CosmeticSlotIds.ChestSlotIndex => codex.CosmeticChestId,
                    CosmeticSlotIds.LegsSlotIndex => codex.CosmeticLegsId,
                    CosmeticSlotIds.FeetSlotIndex => codex.CosmeticFeetId,
                    _ => CosmeticSlotIds.None,
                };

                for (int i = 0; i < pMax && pStart + i < _wardrobeOptions.Count; i++)
                {
                    ushort id = _wardrobeOptions[pStart + i];
                    RectangleF cell = layout.GetWardrobePickerCellRect(i);
                    bool equipped = id == currentOverride;
                    bool hover = mouse.HasValue && cell.Contains(mouse.Value);
                    skin.DrawInset(spriteBatch, in cell, equipped ? UiPalette.ConfirmFill : (hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill), equipped ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle);
                }

                int totalTitles = CodexTitleKeys.MaxTitleId + 1;
                for (int i = 0; i < CodexModalLayout.WardrobeTitleVisibleRows && state.WardrobeTitleScrollRow + i < totalTitles; i++)
                {
                    ushort titleId = (ushort)(state.WardrobeTitleScrollRow + i);
                    RectangleF row = layout.GetWardrobeTitleRowRect(i);
                    bool equipped = codex.EquippedTitleId == titleId;
                    bool unlocked = titleId == 0 || isCreative || codex.IsTitleUnlocked(titleId);
                    bool hover = mouse.HasValue && row.Contains(mouse.Value);
                    ColorRgba fill = equipped ? UiPalette.ConfirmFill : (unlocked && hover ? UiPalette.SlotHoverFill : UiPalette.SlotFill);
                    ColorRgba border = equipped ? UiPalette.ConfirmBorder : UiPalette.BorderSubtle;
                    skin.DrawInset(spriteBatch, in row, fill, border);
                }

                break;

            default:
                break;
        }
    }

    private void DrawTabSpecificGeometry(
        GeometryBatch batch,
        in CodexModalLayout layout,
        CodexModalState state,
        IWorldReadModel world,
        CodexView codex,
        IVectorArtLibrary? art,
        bool isCreative,
        Vector2? mouse,
        float animTime)
    {
        float s = layout.Scale;
        switch (state.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                MonsterDefinition? mon = this.ResolveSelectedMonster(state);
                if (mon is not null && art is not null && art.TryGetMonster(mon.ArchetypeId, out CompiledVectorRig? monRig) && monRig is not null)
                {
                    uint kills = codex.GetKillCount(mon.ArchetypeId);
                    bool discovered = isCreative || kills > 0U;
                    RectangleF box = new(layout.RightPane.X + MathF.Round(16f * s), layout.RightPane.Y + MathF.Round(16f * s), MathF.Round(110f * s), MathF.Round(110f * s));
                    batch.FillRectangle(in box, new ColorRgba(10, 14, 22, 220));
                    batch.DrawRectangle(in box, UiPalette.BorderSubtle, 1f);
                    ColorRgba sil = new(20, 24, 30, 255);
                    CharacterPalette palette = discovered ? CharacterPalette.Default : new CharacterPalette(sil, sil, sil, sil, sil, 0, 0);
                    VectorRigRenderer.DrawPortraitRig(
                        batch,
                        monRig,
                        new Vector2(box.X + (box.Width * 0.5f), box.Y + (box.Height * 0.54f)),
                        MathF.Round(84f * s),
                        Direction8.South,
                        discovered ? "idle" : "idle",
                        discovered ? animTime : 0f,
                        palette: palette,
                        art: art);

                    bool tier3 = isCreative || kills >= TierThreeKillsThreshold || (mon.IsBoss && kills >= 1U);
                    if (tier3)
                    {
                        ReadOnlySpan<ushort> drops = codex.GetUnlockedDrops(mon.ArchetypeId);
                        float dropY = layout.RightPane.Y + MathF.Round(346f * s);
                        float dropX = layout.RightPane.X + MathF.Round(16f * s);
                        for (int d = 0; d < drops.Length && d < 8; d++)
                        {
                            RectangleF dCell = new(dropX + (d * MathF.Round(42f * s)), dropY, MathF.Round(36f * s), MathF.Round(36f * s));
                            batch.FillRectangle(in dCell, UiPalette.SlotFill);
                            batch.DrawRectangle(in dCell, UiPalette.BorderSubtle, 1f);
                            if (art.TryGetItem(drops[d], out CompiledItemVectorArt? dropArt) && dropArt is not null)
                            {
                                VectorRigRenderer.DrawItemIcon(batch, dropArt, new Vector2(dCell.X + (dCell.Width * 0.5f), dCell.Y + (dCell.Height * 0.5f)), MathF.Round(24f * s));
                            }
                        }
                    }
                }

                break;

            case CodexModalTab.Biomes:
                for (int i = 0; i < TotalBiomes; i++)
                {
                    BiomeKind biome = (BiomeKind)i;
                    RectangleF cell = layout.GetBiomeCellRect(i);
                    bool discovered = isCreative || codex.IsBiomeDiscovered(biome);
                    RectangleF swatch = new(cell.X + MathF.Round(8f * s), cell.Y + MathF.Round(8f * s), cell.Width - MathF.Round(16f * s), MathF.Round(28f * s));
                    ColorRgba col = MinimapPalette.GetBiomeColor(biome, art);
                    if (!discovered)
                    {
                        col = new ColorRgba((byte)(col.R / 4), (byte)(col.G / 4), (byte)(col.B / 4), 255);
                    }

                    batch.FillRectangle(in swatch, col);
                    batch.DrawRectangle(in swatch, UiPalette.BorderSubtle, 1f);
                }

                break;

            case CodexModalTab.Compendium:
                if (art is not null)
                {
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

                    ItemCatalogEntry? selItem = this.ResolveSelectedCompendiumItem(state);
                    if (selItem is not null && (isCreative || codex.IsItemDiscovered((ushort)selItem.Id)) &&
                        art.TryGetItem(selItem.Id, out CompiledItemVectorArt? selIcon) && selIcon is not null)
                    {
                        RectangleF iconBox = new(layout.RightPane.X + MathF.Round(16f * s), layout.RightPane.Y + MathF.Round(16f * s), MathF.Round(72f * s), MathF.Round(72f * s));
                        batch.FillRectangle(in iconBox, new ColorRgba(10, 14, 22, 220));
                        batch.DrawRectangle(in iconBox, UiPalette.BorderSubtle, 1f);
                        VectorRigRenderer.DrawItemIcon(batch, selIcon, new Vector2(iconBox.X + (iconBox.Width * 0.5f), iconBox.Y + (iconBox.Height * 0.5f)), MathF.Round(52f * s));
                    }
                }

                break;

            case CodexModalTab.Wardrobe:
                if (art is not null && CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out CompiledVectorRig? heroRig, out CharacterPalette heroPal) && heroRig is not null)
                {
                    Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
                    world.CopyInventorySlots(slots);
                    ItemSlot held = world.SelectedHotbarSlot < slots.Length ? slots[world.SelectedHotbarSlot] : ItemSlot.Empty;
                    CompiledItemVectorArt? weaponArt = null;
                    if (!held.IsEmpty)
                    {
                        _ = art.TryGetItem(held.ItemId, out weaponArt);
                    }

                    ushort rawHead = PlayerInventoryLayout.HeadSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.HeadSlot].ItemId : (ushort)0;
                    ushort rawChest = PlayerInventoryLayout.ChestSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.ChestSlot].ItemId : (ushort)0;
                    ushort rawLegs = PlayerInventoryLayout.LegsSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.LegsSlot].ItemId : (ushort)0;
                    ushort rawFeet = PlayerInventoryLayout.FeetSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.FeetSlot].ItemId : (ushort)0;
                    VisualEquipmentLoadout loadout = new(
                        CosmeticSlotIds.ResolveVisualItemId(rawHead, codex.CosmeticHeadId),
                        CosmeticSlotIds.ResolveVisualItemId(rawChest, codex.CosmeticChestId),
                        CosmeticSlotIds.ResolveVisualItemId(rawLegs, codex.CosmeticLegsId),
                        CosmeticSlotIds.ResolveVisualItemId(rawFeet, codex.CosmeticFeetId),
                        (ushort)held.ItemId,
                        0);

                    Vector2 ped = new(layout.LeftPane.X + (layout.LeftPane.Width * 0.5f), layout.LeftPane.Y + MathF.Round(168f * s));
                    batch.FillCircle(ped + new Vector2(0f, -3f * s), MathF.Round(24f * s), new ColorRgba(6, 9, 14, 150), 16);
                    VectorRigRenderer.DrawEntityRig(batch, heroRig, ped, Direction8.South, "idle", animTime, isNormalized: false, targetHeightOverride: MathF.Round(114f * s), hitFlash: 0f, equippedItem: weaponArt, action: default, swingTimer: 0f, palette: heroPal, equipment: loadout, art: art);
                }

                if (art is not null)
                {
                    int pStart = state.WardrobePickerScrollRow * CodexModalLayout.WardrobePickerColumns;
                    int pMax = CodexModalLayout.WardrobePickerColumns * CodexModalLayout.WardrobePickerVisibleRows;
                    for (int i = 0; i < pMax && pStart + i < _wardrobeOptions.Count; i++)
                    {
                        ushort id = _wardrobeOptions[pStart + i];
                        if (id != CosmeticSlotIds.None && id != CosmeticSlotIds.Hidden && art.TryGetItem(id, out CompiledItemVectorArt? optIcon) && optIcon is not null)
                        {
                            RectangleF cell = layout.GetWardrobePickerCellRect(i);
                            byte alpha = (isCreative || codex.IsItemDiscovered(id)) ? (byte)255 : (byte)85;
                            VectorRigRenderer.DrawItemIcon(batch, optIcon, new Vector2(cell.X + (cell.Width * 0.5f), cell.Y + (cell.Height * 0.5f)), MathF.Round(26f * s), alpha: alpha);
                        }
                    }
                }

                break;

            default:
                break;
        }

        _ = mouse;
    }

    private void DrawChromeText(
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
        spriteBatch.DrawOutlinedString(font, GameText.Get("codex.title"), new Vector2(layout.Window.X + MathF.Round(16f * s), layout.Window.Y + MathF.Round(13f * s)), UiPalette.TextWarm, outline, 1, 1f);

        int totalMonsters = Math.Max(1, world.Monsters.Current.Count);
        int foundMonsters = isCreative ? totalMonsters : Math.Min(totalMonsters, codex.DiscoveredMonsterCount);
        int foundBiomes = isCreative ? TotalBiomes : System.Numerics.BitOperations.PopCount(codex.DiscoveredBiomeMask);
        string summary = GameText.Format("codex.summary", new TextArg("monsters", foundMonsters), new TextArg("monsters_total", totalMonsters), new TextArg("biomes", foundBiomes), new TextArg("biomes_total", TotalBiomes));
        float sumW = font.MeasureString(summary, TextLayoutOptions.Default, 0.90f).Width;
        spriteBatch.DrawOutlinedString(font, summary, new Vector2(layout.CloseButton.X - sumW - MathF.Round(14f * s), layout.Window.Y + MathF.Round(15f * s)), UiPalette.TextMuted, outline, 1, 0.90f);

        for (int t = 0; t < 4; t++)
        {
            CodexModalTab tab = (CodexModalTab)t;
            string tabKey = tab switch
            {
                CodexModalTab.Bestiary => "codex.tab.bestiary",
                CodexModalTab.Biomes => "codex.tab.biomes",
                CodexModalTab.Compendium => "codex.tab.compendium",
                CodexModalTab.Wardrobe => "codex.tab.wardrobe",
                _ => "codex.tab.bestiary",
            };
            RectangleF rect = layout.GetTabRect(tab);
            NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get(tabKey), in rect, rect.Width - 10f, state.ActiveTab == tab ? UiPalette.TextWarm : UiPalette.TextPrimary, outline, 0.92f);
        }
    }

    private void DrawTabSpecificText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        in CodexModalLayout layout,
        CodexModalState state,
        IWorldReadModel world,
        CodexView codex,
        bool isCreative,
        Vector2? mouse)
    {
        float s = layout.Scale;
        ColorRgba outline = new(8, 10, 16, 255);

        switch (state.ActiveTab)
        {
            case CodexModalTab.Bestiary:
                for (int f = 0; f < 4; f++)
                {
                    string fKey = f switch
                    {
                        0 => "codex.filter.all",
                        1 => "codex.filter.overworld",
                        2 => "codex.filter.cavern",
                        _ => "codex.filter.bosses",
                    };
                    RectangleF chip = layout.GetFilterChipRect(f);
                    NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get(fKey), in chip, chip.Width - 6f, (int)state.BestiaryFilter == f ? UiPalette.TextWarm : UiPalette.TextMuted, outline, 0.80f);
                }

                for (int i = 0; i < CodexModalLayout.BestiaryVisibleRows && state.BestiaryScrollRow + i < _filteredMonsters.Count; i++)
                {
                    MonsterDefinition def = _filteredMonsters[state.BestiaryScrollRow + i];
                    uint kills = codex.GetKillCount(def.ArchetypeId);
                    bool discovered = isCreative || kills > 0U;
                    string label = discovered
                        ? $"{def.DisplayName} ({kills})"
                        : GameText.Get("codex.unknown_entry");
                    RectangleF row = layout.GetBestiaryRowRect(i);
                    ColorRgba col = discovered ? (def.IsBoss ? new ColorRgba(251, 191, 36, 255) : UiPalette.TextPrimary) : UiPalette.TextMuted;
                    spriteBatch.DrawOutlinedString(font, label, new Vector2(row.X + MathF.Round(10f * s), row.Y + MathF.Round(8f * s)), col, outline, 1, 0.88f);
                }

                MonsterDefinition? mon = this.ResolveSelectedMonster(state);
                if (mon is not null)
                {
                    uint kills = codex.GetKillCount(mon.ArchetypeId);
                    bool tier1 = isCreative || kills >= 1U;
                    bool tier2 = isCreative || kills >= TierTwoKillsThreshold || (mon.IsBoss && kills >= 1U);
                    bool tier3 = isCreative || kills >= TierThreeKillsThreshold || (mon.IsBoss && kills >= 1U);

                    float tx = layout.RightPane.X + MathF.Round(140f * s);
                    float ty = layout.RightPane.Y + MathF.Round(20f * s);
                    spriteBatch.DrawOutlinedString(font, tier1 ? mon.DisplayName : GameText.Get("codex.unknown_entry"), new Vector2(tx, ty), UiPalette.TextWarm, outline, 1, 1.05f);
                    spriteBatch.DrawOutlinedString(font, GameText.Format("codex.kills_label", new TextArg("count", kills)), new Vector2(tx, ty + MathF.Round(26f * s)), UiPalette.TextMuted, outline, 1, 0.90f);

                    if (tier1)
                    {
                        string levelText = GameText.Format("codex.level_range", new TextArg("min", mon.MinLevel), new TextArg("max", mon.MaxLevel));
                        spriteBatch.DrawOutlinedString(font, levelText, new Vector2(tx, ty + MathF.Round(48f * s)), UiPalette.TextPrimary, outline, 1, 0.88f);
                    }

                    float bodyX = layout.RightPane.X + MathF.Round(16f * s);
                    float bodyY = layout.RightPane.Y + MathF.Round(144f * s);
                    if (tier2)
                    {
                        string attrText = GameText.Format(
                            "codex.monster_attributes",
                            new TextArg("vit", (int)MathF.Round(mon.Stats.Hp)),
                            new TextArg("atk", (int)MathF.Round(mon.Stats.Damage)),
                            new TextArg("def", (int)MathF.Round(mon.Stats.Armor)));
                        spriteBatch.DrawOutlinedString(font, attrText, new Vector2(bodyX, bodyY), UiPalette.TextPrimary, outline, 1, 0.90f);

                        if (mon.PreferredBiomes.Count > 0)
                        {
                            string biomeName = GameText.Get(GameText.BiomeKey(mon.PreferredBiomes[0]));
                            spriteBatch.DrawOutlinedString(font, GameText.Format("codex.habitat", new TextArg("biome", biomeName)), new Vector2(bodyX, bodyY + MathF.Round(26f * s)), UiPalette.TextMuted, outline, 1, 0.88f);
                        }
                    }
                    else
                    {
                        spriteBatch.DrawOutlinedString(font, GameText.Format("codex.tier2_locked", new TextArg("need", TierTwoKillsThreshold)), new Vector2(bodyX, bodyY), UiPalette.TextMuted, outline, 1, 0.88f);
                    }

                    float dropHdrY = layout.RightPane.Y + MathF.Round(318f * s);
                    spriteBatch.DrawOutlinedString(font, GameText.Get("codex.drops_header"), new Vector2(bodyX, dropHdrY), UiPalette.TextWarm, outline, 1, 0.92f);
                    if (!tier3)
                    {
                        spriteBatch.DrawOutlinedString(font, GameText.Format("codex.tier3_locked", new TextArg("need", TierThreeKillsThreshold)), new Vector2(bodyX, dropHdrY + MathF.Round(28f * s)), UiPalette.TextMuted, outline, 1, 0.86f);
                    }
                    else if (codex.GetUnlockedDrops(mon.ArchetypeId).Length == 0)
                    {
                        spriteBatch.DrawOutlinedString(font, GameText.Get("codex.drops_none"), new Vector2(bodyX, dropHdrY + MathF.Round(28f * s)), UiPalette.TextMuted, outline, 1, 0.86f);
                    }
                }

                break;

            case CodexModalTab.Biomes:
                int foundB = isCreative ? TotalBiomes : System.Numerics.BitOperations.PopCount(codex.DiscoveredBiomeMask);
                spriteBatch.DrawOutlinedString(font, GameText.Format("codex.biomes_progress", new TextArg("count", foundB), new TextArg("total", TotalBiomes)), new Vector2(layout.LeftPane.X + MathF.Round(12f * s), layout.LeftPane.Y + MathF.Round(12f * s)), UiPalette.TextWarm, outline, 1, 0.92f);
                for (int i = 0; i < TotalBiomes; i++)
                {
                    BiomeKind b = (BiomeKind)i;
                    RectangleF cell = layout.GetBiomeCellRect(i);
                    bool discovered = isCreative || codex.IsBiomeDiscovered(b);
                    string bLabel = discovered ? GameText.Get(GameText.BiomeKey(b)) : GameText.Get("codex.unknown_entry");
                    RectangleF labelBox = new(cell.X + 4f, cell.Y + MathF.Round(42f * s), cell.Width - 8f, MathF.Round(36f * s));
                    NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, bLabel, in labelBox, labelBox.Width, discovered ? UiPalette.TextPrimary : UiPalette.TextMuted, outline, 0.80f);
                }

                BiomeKind selBiome = (BiomeKind)Math.Clamp(state.SelectedBiomeIndex, 0, TotalBiomes - 1);
                bool selDisc = isCreative || codex.IsBiomeDiscovered(selBiome);
                float rx = layout.RightPane.X + MathF.Round(16f * s);
                float ry = layout.RightPane.Y + MathF.Round(18f * s);
                spriteBatch.DrawOutlinedString(font, GameText.Get(GameText.BiomeKey(selBiome)), new Vector2(rx, ry), UiPalette.TextWarm, outline, 1, 1.05f);
                spriteBatch.DrawOutlinedString(font, GameText.Get(selDisc ? "codex.biome_explored" : "codex.biome_unexplored"), new Vector2(rx, ry + MathF.Round(28f * s)), selDisc ? new ColorRgba(110, 231, 183, 255) : UiPalette.TextMuted, outline, 1, 0.90f);

                this.RebuildBiomeNativeMonsters(world, selBiome);
                spriteBatch.DrawOutlinedString(font, GameText.Get("codex.biome_inhabitants"), new Vector2(rx, ry + MathF.Round(68f * s)), UiPalette.TextWarm, outline, 1, 0.92f);
                for (int m = 0; m < _biomeNativeMonsters.Count && m < 8; m++)
                {
                    MonsterDefinition nat = _biomeNativeMonsters[m];
                    bool mDisc = isCreative || codex.GetKillCount(nat.ArchetypeId) > 0U;
                    spriteBatch.DrawOutlinedString(font, mDisc ? nat.DisplayName : GameText.Get("codex.unknown_entry"), new Vector2(rx, ry + MathF.Round((96f + (m * 24f)) * s)), mDisc ? UiPalette.TextPrimary : UiPalette.TextMuted, outline, 1, 0.88f);
                }

                break;

            case CodexModalTab.Compendium:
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

                ItemCatalogEntry? selItem = this.ResolveSelectedCompendiumItem(state);
                if (selItem is not null)
                {
                    bool disc = isCreative || codex.IsItemDiscovered((ushort)selItem.Id);
                    float ix = layout.RightPane.X + MathF.Round(102f * s);
                    float iy = layout.RightPane.Y + MathF.Round(22f * s);
                    spriteBatch.DrawOutlinedString(font, disc ? selItem.Name : GameText.Get("codex.unknown_entry"), new Vector2(ix, iy), UiPalette.TextWarm, outline, 1, 1.0f);
                    if (disc && selItem.EquipSlot is EquipmentSlotKind.Head or EquipmentSlotKind.Chest or EquipmentSlotKind.Legs or EquipmentSlotKind.Feet)
                    {
                        spriteBatch.DrawOutlinedString(font, GameText.Get("codex.wardrobe_appearance_unlocked"), new Vector2(layout.RightPane.X + MathF.Round(16f * s), layout.RightPane.Y + MathF.Round(108f * s)), new ColorRgba(110, 231, 183, 255), outline, 1, 0.90f);
                    }
                }

                break;

            case CodexModalTab.Wardrobe:
                if (codex.EquippedTitleId != 0)
                {
                    string tName = GameText.Get(CodexTitleKeys.GetNameKey(codex.EquippedTitleId));
                    float tw = font.MeasureString($"<{tName}>", TextLayoutOptions.Default, 0.92f).Width;
                    spriteBatch.DrawOutlinedString(font, $"<{tName}>", new Vector2(layout.LeftPane.X + ((layout.LeftPane.Width - tw) * 0.5f), layout.LeftPane.Y + MathF.Round(14f * s)), new ColorRgba(251, 191, 36, 255), outline, 1, 0.92f);
                }

                for (byte slot = 0; slot < CosmeticSlotIds.SlotCount; slot++)
                {
                    string slotKey = slot switch
                    {
                        CosmeticSlotIds.HeadSlotIndex => "codex.slot.head",
                        CosmeticSlotIds.ChestSlotIndex => "codex.slot.chest",
                        CosmeticSlotIds.LegsSlotIndex => "codex.slot.legs",
                        _ => "codex.slot.feet",
                    };
                    RectangleF slotRect = layout.GetWardrobeSlotRect(slot);
                    NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get(slotKey), in slotRect, slotRect.Width - 6f, state.SelectedWardrobeSlotIndex == slot ? UiPalette.TextWarm : UiPalette.TextPrimary, outline, 0.85f);
                }

                int pStart = state.WardrobePickerScrollRow * CodexModalLayout.WardrobePickerColumns;
                int pMax = CodexModalLayout.WardrobePickerColumns * CodexModalLayout.WardrobePickerVisibleRows;
                for (int i = 0; i < pMax && pStart + i < _wardrobeOptions.Count; i++)
                {
                    ushort optId = _wardrobeOptions[pStart + i];
                    RectangleF cell = layout.GetWardrobePickerCellRect(i);
                    if (optId == CosmeticSlotIds.None)
                    {
                        NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get("codex.wardrobe.default_short"), in cell, cell.Width - 4f, UiPalette.TextWarm, outline, 0.78f);
                    }
                    else if (optId == CosmeticSlotIds.Hidden)
                    {
                        NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, GameText.Get("codex.wardrobe.hide_short"), in cell, cell.Width - 4f, UiPalette.DangerBorder, outline, 0.78f);
                    }
                }

                spriteBatch.DrawOutlinedString(font, GameText.Get("codex.titles_header"), new Vector2(layout.RightPane.X + MathF.Round(12f * s), layout.RightPane.Y + MathF.Round(12f * s)), UiPalette.TextWarm, outline, 1, 0.95f);
                int totalTitles = CodexTitleKeys.MaxTitleId + 1;
                for (int i = 0; i < CodexModalLayout.WardrobeTitleVisibleRows && state.WardrobeTitleScrollRow + i < totalTitles; i++)
                {
                    ushort titleId = (ushort)(state.WardrobeTitleScrollRow + i);
                    RectangleF row = layout.GetWardrobeTitleRowRect(i);
                    bool unlocked = titleId == 0 || isCreative || codex.IsTitleUnlocked(titleId);
                    string titleLabel = titleId == 0 ? GameText.Get("codex.title.none") : GameText.Get(CodexTitleKeys.GetNameKey(titleId));
                    string reqLabel = titleId == 0 ? GameText.Get("codex.title.none_desc") : GameText.Get(CodexTitleKeys.GetRequirementKey(titleId));
                    ColorRgba titleColor = codex.EquippedTitleId == titleId
                        ? new ColorRgba(251, 191, 36, 255)
                        : (unlocked ? UiPalette.TextPrimary : UiPalette.TextMuted);
                    spriteBatch.DrawOutlinedString(font, titleLabel, new Vector2(row.X + MathF.Round(10f * s), row.Y + MathF.Round(6f * s)), titleColor, outline, 1, 0.90f);
                    spriteBatch.DrawOutlinedString(font, reqLabel, new Vector2(row.X + MathF.Round(10f * s), row.Y + MathF.Round(26f * s)), UiPalette.TextMuted, outline, 1, 0.78f);
                }

                break;

            default:
                break;
        }

        _ = mouse;
    }

    private void RebuildFilteredMonsters(IWorldReadModel world, CodexBestiaryFilter filter)
    {
        _filteredMonsters.Clear();
        ReadOnlySpan<MonsterDefinition> defs = world.Monsters.Current.Definitions;
        for (int i = 0; i < defs.Length; i++)
        {
            MonsterDefinition def = defs[i];
            bool isCavern = false;
            for (int b = 0; b < def.PreferredBiomes.Count; b++)
            {
                if (def.PreferredBiomes[b] == BiomeKind.Cavern)
                {
                    isCavern = true;
                    break;
                }
            }

            bool match = filter switch
            {
                CodexBestiaryFilter.All => true,
                CodexBestiaryFilter.Overworld => !isCavern && !def.IsBoss,
                CodexBestiaryFilter.Cavern => isCavern,
                CodexBestiaryFilter.Bosses => def.IsBoss,
                _ => true,
            };

            if (match)
            {
                _filteredMonsters.Add(def);
            }
        }
    }

    private void RebuildCompendiumItems(IWorldReadModel world)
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

    private void RebuildWardrobeOptions(IWorldReadModel world, byte slotIndex)
    {
        _wardrobeOptions.Clear();
        _wardrobeOptions.Add(CosmeticSlotIds.None);
        _wardrobeOptions.Add(CosmeticSlotIds.Hidden);

        EquipmentSlotKind targetSlot = slotIndex switch
        {
            CosmeticSlotIds.HeadSlotIndex => EquipmentSlotKind.Head,
            CosmeticSlotIds.ChestSlotIndex => EquipmentSlotKind.Chest,
            CosmeticSlotIds.LegsSlotIndex => EquipmentSlotKind.Legs,
            CosmeticSlotIds.FeetSlotIndex => EquipmentSlotKind.Feet,
            _ => EquipmentSlotKind.None,
        };

        ReadOnlySpan<ItemCatalogEntry> all = world.Items.Rules.ItemCatalog.All;
        for (int i = 0; i < all.Length; i++)
        {
            ItemCatalogEntry entry = all[i];
            if (entry.Id is > 0U and <= ushort.MaxValue && entry.EquipSlot == targetSlot)
            {
                _wardrobeOptions.Add((ushort)entry.Id);
            }
        }
    }

    private void RebuildBiomeNativeMonsters(IWorldReadModel world, BiomeKind biome)
    {
        _biomeNativeMonsters.Clear();
        ReadOnlySpan<MonsterDefinition> defs = world.Monsters.Current.Definitions;
        for (int i = 0; i < defs.Length; i++)
        {
            MonsterDefinition def = defs[i];
            for (int b = 0; b < def.PreferredBiomes.Count; b++)
            {
                if (def.PreferredBiomes[b] == biome)
                {
                    _biomeNativeMonsters.Add(def);
                    break;
                }
            }
        }
    }

    private MonsterDefinition? ResolveSelectedMonster(CodexModalState state)
    {
        for (int i = 0; i < _filteredMonsters.Count; i++)
        {
            if (_filteredMonsters[i].ArchetypeId == state.SelectedMonsterArchetypeId)
            {
                return _filteredMonsters[i];
            }
        }

        return _filteredMonsters.Count > 0 ? _filteredMonsters[0] : null;
    }

    private ItemCatalogEntry? ResolveSelectedCompendiumItem(CodexModalState state)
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

    private static void DrawCloseCross(GeometryBatch batch, RectangleF rect, float scale)
    {
        float inset = MathF.Round(7f * scale);
        Vector2 tl = new(rect.X + inset, rect.Y + inset);
        Vector2 br = new(rect.Right - inset, rect.Bottom - inset);
        Vector2 tr = new(rect.Right - inset, rect.Y + inset);
        Vector2 bl = new(rect.X + inset, rect.Bottom - inset);
        ColorRgba col = UiPalette.TextPrimary;
        batch.DrawLine(tl, br, col, 2f);
        batch.DrawLine(tr, bl, col, 2f);
    }
}
