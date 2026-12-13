// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>
/// Cosmetic Wardrobe &amp; Titles tab page of <see cref="CodexModalWidget"/>: live paper-doll,
/// 4 vanity armor slots (Default/Hide/Unlocked), and 12 unlockable Codex titles (ADR-079, SRP).
/// </summary>
internal sealed class CodexWardrobePage
{
    private readonly List<ushort> _wardrobeOptions = new(64);

    public void Prepare(IWorldReadModel world, CodexModalState state)
    {
        _wardrobeOptions.Clear();
        _wardrobeOptions.Add(CosmeticSlotIds.None);
        _wardrobeOptions.Add(CosmeticSlotIds.Hidden);

        EquipmentSlotKind targetSlot = state.SelectedWardrobeSlotIndex switch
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

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in CodexModalLayout layout,
        CodexModalState state,
        CodexView codex,
        bool isCreative,
        Vector2? mouse)
    {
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
    }

    public void DrawGeometry(
        GeometryBatch batch,
        in CodexModalLayout layout,
        CodexModalState state,
        IWorldReadModel world,
        CodexView codex,
        IVectorArtLibrary? art,
        bool isCreative,
        float animTime)
    {
        if (art is null)
        {
            return;
        }

        float s = layout.Scale;
        if (CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out CompiledVectorRig? heroRig, out CharacterPalette heroPal) && heroRig is not null)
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
                codex.ResolveHeadItemId(rawHead),
                codex.ResolveChestItemId(rawChest),
                codex.ResolveLegsItemId(rawLegs),
                codex.ResolveFeetItemId(rawFeet),
                (ushort)held.ItemId,
                0);

            Vector2 ped = new(layout.LeftPane.X + (layout.LeftPane.Width * 0.5f), layout.LeftPane.Y + MathF.Round(168f * s));
            batch.FillCircle(ped + new Vector2(0f, -3f * s), MathF.Round(24f * s), new ColorRgba(6, 9, 14, 150), 16);
            VectorRigRenderer.DrawEntityRig(batch, heroRig, ped, Direction8.South, "idle", animTime, isNormalized: false, targetHeightOverride: MathF.Round(114f * s), hitFlash: 0f, equippedItem: weaponArt, action: default, swingTimer: 0f, palette: heroPal, equipment: loadout, art: art);
        }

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
    }

    public void HandleClick(Vector2 mousePos, in CodexModalLayout layout, CodexModalState state, IWorldReadModel world, ICodexSession actions)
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

        this.Prepare(world, state);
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

    public bool HandleScroll(int step, Vector2 mousePos, in CodexModalLayout layout, CodexModalState state, IWorldReadModel world)
    {
        if (layout.LeftPane.Contains(mousePos))
        {
            this.Prepare(world, state);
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
    }
}
