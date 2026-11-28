// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Hud.Character;
using Carbon.Desktop.Rendering.Hud.Crafting;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Desktop.Rendering.VectorArt.Animation;
using Carbon.Desktop.Rendering.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Progression;

namespace Carbon.Desktop.Rendering.Hud.Inventory;

/// <summary>
/// 42-slot Bag, Armor &amp; Ring modal (<c>[I]</c>) framed in a full-focus standalone window: 4 vertical armor slots
/// beside a compact Minecraft-style character preview, 2 vertical ring slots, a concise stats &amp; wallet summary card
/// with a Details &amp; Points popup button, rarity borders, clean tooltips, and split/drop dialogs (ADR-020).
/// </summary>
internal sealed class InventoryModalWidget(HudUiState state)
{
    private static readonly ColorRgba s_goldText = new(250, 204, 21, 255);
    private static readonly ColorRgba s_diamondText = new(103, 232, 249, 255);

    private readonly ItemTooltipBuilder _tooltip = new();
    private readonly CharacterStatsPreview _statsPreview = new();
    private readonly InventoryDialogRenderer _dialog = new();

    /// <summary>Gets the split/confirm dialog state shown on top of the bag.</summary>
    public InventoryDialogState Dialog => _dialog.State;

    /// <summary>Gets the carried slot (<see cref="HudUiState.CarriedInventorySlot"/>), drawn highlighted.</summary>
    public int CarriedSlot => state.CarriedInventorySlot;

    public bool ContainsPoint(IWorldReadModel world, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        _ = world;
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.ContainsWindow(in layout, mousePos);
    }

    public bool TryHitTestSlot(Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort slotIndex)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);
        for (int s = 0; s < PlayerInventoryLayout.TotalCapacity; s++)
        {
            if (InventoryModalLayout.GetSlotRect(in layout, s).Contains(mousePos))
            {
                slotIndex = (ushort)s;
                return true;
            }
        }

        slotIndex = 0;
        return false;
    }

    public bool TryHitTestCharacterDetailsButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);
        return InventoryModalLayout.GetCharacterDetailsButtonRect(in layout).Contains(mousePos);
    }

    public InventoryDialogButton HitTestDialog(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        _dialog.HitTest(mousePos, viewportWidth, viewportHeight);

    public void DrawSkin(
        SpriteBatch spriteBatch,
        CarbonUiSkin skin,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);
        PlayerModalTabs.DrawWindowChromeSkin(spriteBatch, skin, in layout);

        RectangleF stageCard = InventoryModalLayout.GetStageCardRect(in layout);
        skin.DrawCard(spriteBatch, in stageCard, CarbonUiPalette.BorderSubtle, bodyAlpha: 236);

        RectangleF dollCard = InventoryModalLayout.GetPaperDollRect(in layout);
        skin.DrawInset(spriteBatch, in dollCard, CarbonUiPalette.SlotFill, CarbonUiPalette.BorderSubtle);

        RectangleF summaryCard = InventoryModalLayout.GetSummaryCardRect(in layout);
        skin.DrawInset(spriteBatch, in summaryCard, CarbonUiPalette.SlotFill, CarbonUiPalette.BorderSubtle);

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        for (int s = 0; s < PlayerInventoryLayout.TotalCapacity && s < slots.Length; s++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, s);
            bool hovered = mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value);
            bool carried = s == this.CarriedSlot;
            bool isEquip = s >= PlayerInventoryLayout.BagLimit;
            ItemRarity rarity = slots[s].IsEmpty || carried ? ItemRarity.Common : ItemRarityColors.GetRarity(world.Items.Rules, slots[s].ItemId);

            ColorRgba fill = carried
                ? CarbonUiPalette.SlotSelectedFill
                : (hovered ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.SlotFill);
            ColorRgba border = carried
                ? CarbonUiPalette.BorderActive
                : rarity != ItemRarity.Common
                    ? ItemRarityColors.GetBorder(rarity)
                    : (hovered || isEquip ? CarbonUiPalette.BorderOuter : CarbonUiPalette.BorderSubtle);
            skin.DrawSlot(spriteBatch, in rect, fill, border);
        }

        RectangleF detailsBtn = InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);
        bool detailsHover = mouseScreenPos.HasValue && detailsBtn.Contains(mouseScreenPos.Value);
        bool hasPoints = world.LocalUnspentStatPoints > 0;
        ColorRgba btnFill = hasPoints
            ? (detailsHover ? new ColorRgba(44, 114, 82, 245) : CarbonUiPalette.ConfirmFill)
            : (detailsHover ? CarbonUiPalette.SlotHoverFill : CarbonUiPalette.CardFill);
        ColorRgba btnBorder = hasPoints ? CarbonUiPalette.ConfirmBorder : (detailsHover ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderOuter);
        skin.DrawButton(spriteBatch, in detailsBtn, btnFill, btnBorder);

        _ = _statsPreview.Update(world, world.Progression?.Current, hovered: null);
    }

    public int DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtRepository? art,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        RectangleF dollRect = InventoryModalLayout.GetPaperDollRect(in layout);
        if (art is not null && CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out CompiledVectorRig? heroRig, out CharacterPalette palette) && heroRig is not null)
        {
            ItemSlot activeItem = world.SelectedHotbarSlot < slots.Length ? slots[world.SelectedHotbarSlot] : ItemSlot.Empty;
            CompiledItemVectorArt? weaponArt = null;
            if (!activeItem.IsEmpty)
            {
                _ = art.TryGetItem(activeItem.ItemId, out weaponArt);
            }

            VisualEquipmentLoadout loadout = new(
                PlayerInventoryLayout.HeadSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.HeadSlot].ItemId : (ushort)0,
                PlayerInventoryLayout.ChestSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.ChestSlot].ItemId : (ushort)0,
                PlayerInventoryLayout.LegsSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.LegsSlot].ItemId : (ushort)0,
                PlayerInventoryLayout.FeetSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.FeetSlot].ItemId : (ushort)0,
                (ushort)activeItem.ItemId,
                ItemEnhancementPolicy.GetUpgradeLevel(in activeItem));

            float pedR = MathF.Round(24f * s);
            Vector2 pedPos = new(dollRect.X + (dollRect.Width * 0.5f), dollRect.Bottom - MathF.Round(18f * s));
            batch.FillCircle(pedPos + new Vector2(0f, -4f * s), pedR, new ColorRgba(6, 9, 14, 150), 16);
            batch.DrawCircle(pedPos + new Vector2(0f, -4f * s), pedR + 1f, CarbonUiPalette.BorderSubtle, 16, 1.2f);
            VectorRigRenderer.DrawEntityRig(
                batch,
                heroRig,
                pedPos,
                Direction8.South,
                "idle",
                animTime,
                isNormalized: false,
                targetHeightOverride: MathF.Round(108f * s),
                hitFlash: 0f,
                equippedItem: weaponArt,
                action: default,
                swingTimer: 0f,
                palette: palette,
                equipment: loadout,
                art: art);
        }

        // Wallet icons in top-right of summary card
        if (art is not null)
        {
            (Vector2 coinCenter, Vector2 diamondCenter, float walletIconSize) = GetWalletGeometry(in layout);
            if (art.TryGetUiIcon("coin", out CompiledItemVectorArt? coin))
            {
                VectorRigRenderer.DrawItemIcon(batch, coin, coinCenter, walletIconSize);
            }

            if (art.TryGetUiIcon("diamond", out CompiledItemVectorArt? diamond))
            {
                VectorRigRenderer.DrawItemIcon(batch, diamond, diamondCenter, walletIconSize);
            }
        }

        // Subtle separator bar between Backpack (3x9) and Hotbar (1x9)
        float slotSize = MathF.Round(InventoryModalLayout.BaseSlotSize * s);
        float slotGap = MathF.Round(InventoryModalLayout.BaseSlotGap * s);
        float bagStartY = layout.ContentY + MathF.Round(InventoryModalLayout.BaseStageHeight * s) + MathF.Round(12f * s);
        float divY = bagStartY + (3f * slotSize) + (2f * slotGap) + MathF.Round(8f * s);
        batch.FillRectangle(new RectangleF(layout.ContentX, divY, layout.ContentW, MathF.Max(2f, MathF.Round(2f * s))), CarbonUiPalette.BorderSubtle);

        float bagIconSize = MathF.Round(52f * s);
        float equipIconSize = MathF.Round(34f * s);
        float barInset = MathF.Round(6f * s);
        float barH = MathF.Max(3.5f, MathF.Round(4f * s));
        int hoveredSlot = -1;
        for (int idx = 0; idx < PlayerInventoryLayout.TotalCapacity && idx < slots.Length; idx++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, idx);
            if (mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value))
            {
                hoveredSlot = idx;
            }

            ItemSlot item = slots[idx];
            if (idx >= PlayerInventoryLayout.BagLimit && (item.IsEmpty || idx == this.CarriedSlot))
            {
                DrawEmptyEquipmentSilhouette(batch, in rect, idx - PlayerInventoryLayout.BagLimit);
            }

            if (!item.IsEmpty && idx != this.CarriedSlot)
            {
                byte tierLevel = ItemEnhancementPolicy.GetUpgradeLevel(in item);
                EnhancementSlotDecor.DrawFill(batch, in rect, tierLevel, MathF.Round(3f * s));
                if (art is not null && art.TryGetItem(item.ItemId, out CompiledItemVectorArt? itemArt))
                {
                    float iconSize = idx >= PlayerInventoryLayout.BagLimit ? equipIconSize : bagIconSize;
                    VectorRigRenderer.DrawItemIcon(batch, itemArt, new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.46f)), iconSize);
                }

                EnhancementSlotDecor.DrawOverlay(batch, in rect, tierLevel, s, animTime);

                if (world.Items.Rules.Items.TryGet(item.ItemId, out ItemArchetype? def) && def.MaxDurability > 0f)
                {
                    byte upg = ItemEnhancementPolicy.GetUpgradeLevel(in item);
                    float effMax = MathF.Max(1f, ItemEnhancementPolicy.GetEffectiveMaxDurability(def, upg));
                    float frac = Math.Clamp(item.Durability / effMax, 0f, 1f);
                    ColorRgba dCol = DurabilityBarStyle.GetFill(world.Items.Rules.Repair, item.Durability, effMax);
                    float barW = rect.Width - (barInset * 2f);
                    float barY = rect.Bottom - barH - MathF.Round(4f * s);
                    batch.FillRectangle(new RectangleF(rect.X + barInset, barY, barW, barH), new ColorRgba(8, 10, 14, 240));
                    batch.FillRectangle(new RectangleF(rect.X + barInset, barY, MathF.Max(2f, barW * frac), barH), dCol);
                }
            }
        }

        return hoveredSlot;
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        PlayerModalTabs.DrawWindowChromeText(spriteBatch, font, in layout, GameText.Get("hud.window.inventory"));

        ColorRgba black = CarbonUiPalette.TextOutline;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        this.DrawSummaryText(spriteBatch, font, world, in layout);

        for (int idx = 0; idx < PlayerInventoryLayout.TotalCapacity && idx < slots.Length; idx++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, idx);
            ItemSlot item = slots[idx];

            if (idx >= PlayerInventoryLayout.Accessory1Slot && item.IsEmpty)
            {
                DrawCaption(spriteBatch, font, in rect, GameText.Get("inventory.ring"), layout.TextScale, s);
            }

            if (idx < 9)
            {
                spriteBatch.DrawOutlinedString(
                    font,
                    $"{idx + 1}",
                    new Vector2(rect.X + MathF.Round(5f * s), rect.Y + MathF.Round(3f * s)),
                    CarbonUiPalette.TextMuted,
                    black,
                    1,
                    layout.TextScale);
            }

            if (!item.IsEmpty && idx != this.CarriedSlot)
            {
                EnhancementSlotDecor.DrawBadgeText(spriteBatch, font, in rect, ItemEnhancementPolicy.GetUpgradeLevel(in item), layout.TextScale, s);

                if (item.Quantity > 1)
                {
                    string qTxt = $"{item.Quantity}";
                    TextMeasureResult qSize = font.MeasureString(qTxt, TextLayoutOptions.Default, layout.TextScale);
                    spriteBatch.DrawOutlinedString(
                        font,
                        qTxt,
                        new Vector2(rect.Right - qSize.Width - MathF.Round(5f * s), rect.Bottom - qSize.Height - MathF.Round(3f * s)),
                        CarbonUiPalette.TextPrimary,
                        black,
                        1,
                        layout.TextScale);
                }
            }
        }
    }

    private void DrawSummaryText(SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float ts = layout.TextScale;
        ColorRgba black = CarbonUiPalette.TextOutline;
        RectangleF card = InventoryModalLayout.GetSummaryCardRect(in layout);
        float pad = MathF.Round(12f * s);
        float textX = card.X + pad;

        // Top-right Gold & Diamonds
        (Vector2 coinCenter, Vector2 diamondCenter, float walletIconSize) = GetWalletGeometry(in layout);
        float textOffsetX = (walletIconSize * 0.5f) + MathF.Round(5f * s);
        float textOffsetY = MathF.Round(8f * ts);
        Span<char> goldBuf = stackalloc char[32];
        Span<char> diamondBuf = stackalloc char[32];
        spriteBatch.DrawOutlinedString(font, FormatBalance(world.LocalPlayerGold, goldBuf), new Vector2(coinCenter.X + textOffsetX, coinCenter.Y - textOffsetY), s_goldText, black, 1, ts);
        spriteBatch.DrawOutlinedString(font, FormatBalance(world.LocalPlayerDiamonds, diamondBuf), new Vector2(diamondCenter.X + textOffsetX, diamondCenter.Y - textOffsetY), s_diamondText, black, 1, ts);

        // Top-left Hero + Level
        string hero = string.IsNullOrWhiteSpace(world.ActiveCharacterName) ? GameText.Get("character.hero") : world.ActiveCharacterName;
        string header = $"{hero}  ·  {GameText.Format("hud.level", new TextArg("level", world.LocalPlayerLevel))}";
        float maxHeaderW = MathF.Max(40f, coinCenter.X - (walletIconSize * 0.5f) - textX - MathF.Round(10f * s));
        spriteBatch.DrawOutlinedString(
            font,
            CarbonUiSkin.TruncateToWidth(font, header, maxHeaderW, ts),
            new Vector2(textX, card.Y + MathF.Round(12f * s)),
            CarbonUiPalette.TextWarm,
            black,
            1,
            ts);

        // Vitals row
        float maxBodyW = card.Width - (pad * 2f);
        string vitals = GameText.Format(
            "character.vitals",
            new TextArg("hp", (long)MathF.Ceiling(world.LocalPlayerHealth)),
            new TextArg("max_hp", (long)MathF.Ceiling(world.LocalPlayerMaxHealth)),
            new TextArg("mp", (long)MathF.Floor(world.LocalPlayerMana)),
            new TextArg("max_mp", (long)MathF.Ceiling(world.LocalPlayerMaxMana)));
        spriteBatch.DrawOutlinedString(
            font,
            CarbonUiSkin.TruncateToWidth(font, vitals, maxBodyW, ts),
            new Vector2(textX, card.Y + MathF.Round(50f * s)),
            CarbonUiPalette.TextPrimary,
            black,
            1,
            ts);

        // Concise combat stats row
        DerivedCharacterStats now = _statsPreview.Current;
        string statsText = _statsPreview.Config is null
            ? GameText.Get("character.syncing")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"{GameText.Format("inventory.stat.atk", new TextArg("value", (int)MathF.Round(now.AttackMultiplier * 100f)))}   ·   {GameText.Format("inventory.stat.def", new TextArg("value", (int)MathF.Round(now.Defense)))}   ·   {GameText.Format("inventory.stat.crit", new TextArg("value", (now.CritChance * 100f).ToString("0.#", CultureInfo.InvariantCulture)))}");
        spriteBatch.DrawOutlinedString(
            font,
            CarbonUiSkin.TruncateToWidth(font, statsText, maxBodyW, ts),
            new Vector2(textX, card.Y + MathF.Round(84f * s)),
            CarbonUiPalette.TextMuted,
            black,
            1,
            ts);

        // Details & Points popup button
        RectangleF detailsBtn = InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);
        ushort unspent = world.LocalUnspentStatPoints;
        string btnText = unspent > 0
            ? GameText.Format("inventory.details_btn_points", new TextArg("count", unspent))
            : GameText.Get("inventory.details_btn");
        CarbonUiSkin.DrawCenteredText(
            spriteBatch,
            font,
            CarbonUiSkin.TruncateToWidth(font, btnText, detailsBtn.Width - MathF.Round(12f * s), ts),
            in detailsBtn,
            CarbonUiPalette.TextPrimary,
            black,
            ts);
    }

    private static (Vector2 CoinCenter, Vector2 DiamondCenter, float IconSize) GetWalletGeometry(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF card = InventoryModalLayout.GetSummaryCardRect(in layout);
        float iconSize = MathF.Round(18f * s);
        float diamondColW = MathF.Round(72f * s);
        float goldColW = MathF.Round(88f * s);
        float y = card.Y + MathF.Round(21f * s);
        float diamondX = card.Right - diamondColW;
        float coinX = diamondX - goldColW;
        return (new Vector2(coinX + (iconSize * 0.5f), y), new Vector2(diamondX + (iconSize * 0.5f), y), iconSize);
    }

    /// <summary>Formats <paramref name="value"/> as <c>N0</c> (invariant) into <paramref name="buffer"/>; 32 chars fit any long.</summary>
    internal static ReadOnlySpan<char> FormatBalance(long value, Span<char> buffer) =>
        value.TryFormat(buffer, out int written, "N0", CultureInfo.InvariantCulture) ? buffer[..written] : [];

    private static void DrawCaption(SpriteBatch spriteBatch, BitmapFont font, in RectangleF rect, string text, float textScale, float s)
    {
        TextMeasureResult size = font.MeasureString(text, TextLayoutOptions.Default, textScale);
        spriteBatch.DrawOutlinedString(
            font,
            text,
            new Vector2(rect.X + MathF.Floor((rect.Width - size.Width) * 0.5f), rect.Bottom - size.Height - MathF.Round(3f * s)),
            CarbonUiPalette.TextMuted,
            CarbonUiPalette.TextOutline,
            1,
            textScale);
    }

    public void DrawTopOverlayGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtRepository? art,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        int hoveredSlot)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        if (this.Dialog.IsOpen)
        {
            _dialog.DrawGeometry(batch, world, art, in layout, mouseScreenPos);
            return;
        }

        if (this.CarriedSlot >= 0 && mouseScreenPos.HasValue && art is not null)
        {
            if (this.CarriedSlot < slots.Length)
            {
                ItemSlot carried = slots[this.CarriedSlot];
                if (!carried.IsEmpty && art.TryGetItem(carried.ItemId, out CompiledItemVectorArt? dragArt))
                {
                    VectorRigRenderer.DrawItemIcon(batch, dragArt, mouseScreenPos.Value, MathF.Round(52f * s));
                }
            }

            return;
        }

        if (hoveredSlot >= 0 && hoveredSlot < slots.Length && !slots[hoveredSlot].IsEmpty && mouseScreenPos.HasValue)
        {
            _ = _tooltip.Update(world.Items, hoveredSlot, in slots[hoveredSlot], world.Foods);
            RectangleF tip = this.GetTooltipRect(in layout, mouseScreenPos.Value, viewportWidth, viewportHeight);
            ItemRarity rarity = ItemRarityColors.GetRarity(world.Items.Rules, slots[hoveredSlot].ItemId);
            ColorRgba frame = rarity == ItemRarity.Common ? CarbonUiPalette.BorderOuter : ItemRarityColors.GetBorder(rarity);
            batch.FillRectangle(tip, CarbonUiPalette.WindowFill);
            batch.FillRectangle(new RectangleF(tip.X, tip.Y, tip.Width, MathF.Max(2f, MathF.Round(3f * s))), frame);
            batch.DrawRectangle(tip, frame, 1.5f);
        }
    }

    public void DrawTopOverlayText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        int hoveredSlot)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        ColorRgba black = CarbonUiPalette.TextOutline;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        if (this.Dialog.IsOpen)
        {
            _dialog.DrawText(spriteBatch, font, world, in layout);
            return;
        }

        if (this.CarriedSlot >= 0 && mouseScreenPos.HasValue)
        {
            if (this.CarriedSlot < slots.Length && slots[this.CarriedSlot].Quantity > 1)
            {
                string qty = $"{slots[this.CarriedSlot].Quantity}";
                spriteBatch.DrawOutlinedString(
                    font,
                    qty,
                    mouseScreenPos.Value + new Vector2(MathF.Round(10f * s), MathF.Round(6f * s)),
                    CarbonUiPalette.TextPrimary,
                    black,
                    1,
                    layout.TextScale);
            }

            return;
        }

        if (hoveredSlot < 0 || !mouseScreenPos.HasValue || hoveredSlot >= slots.Length || slots[hoveredSlot].IsEmpty)
        {
            return;
        }

        _ = _tooltip.Update(world.Items, hoveredSlot, in slots[hoveredSlot], world.Foods);
        RectangleF tip = this.GetTooltipRect(in layout, mouseScreenPos.Value, viewportWidth, viewportHeight);
        float padX = MathF.Round(10f * s);
        float lineH = GetTooltipLineHeight(in layout);
        float y = tip.Y + MathF.Round(9f * s);
        IReadOnlyList<ItemTooltipLine> lines = _tooltip.Lines;
        for (int i = 0; i < lines.Count; i++)
        {
            spriteBatch.DrawOutlinedString(
                font,
                CarbonUiSkin.TruncateToWidth(font, lines[i].Text, tip.Width - (padX * 2f), layout.TextScale),
                new Vector2(tip.X + padX, y),
                lines[i].Color,
                black,
                1,
                layout.TextScale);
            y += lineH;
        }
    }

    internal static RectangleF GetCharacterDetailsButtonRectForTesting(in PlayerModalLayout layout) =>
        InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);

    internal static RectangleF GetDialogButtonRectForTesting(in PlayerModalLayout layout, InventoryDialogButton button) =>
        InventoryDialogRenderer.GetButtonRect(in layout, button);

    internal static RectangleF GetSlotRectForTesting(in PlayerModalLayout layout, int slotIndex) =>
        InventoryModalLayout.GetSlotRect(in layout, slotIndex);

    private static float GetTooltipLineHeight(in PlayerModalLayout layout) =>
        MathF.Round(23f * layout.Scale * layout.TextScale);

    private RectangleF GetTooltipRect(in PlayerModalLayout layout, Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        float s = layout.Scale;
        float tipW = MathF.Round(410f * s * layout.TextScale);
        float tipH = MathF.Round(18f * s) + (Math.Max(1, _tooltip.Lines.Count) * GetTooltipLineHeight(in layout));
        float tx = Math.Clamp(mouse.X + MathF.Round(18f * s), 12f, MathF.Max(12f, viewportWidth - tipW - 12f));
        float ty = Math.Clamp(mouse.Y - tipH - MathF.Round(8f * s), 12f, MathF.Max(12f, viewportHeight - tipH - 12f));
        return new RectangleF(tx, ty, tipW, tipH);
    }

    private static void DrawEmptyEquipmentSilhouette(GeometryBatch batch, in RectangleF rect, int armorIndex)
    {
        float cx = rect.X + (rect.Width * 0.5f);
        float cy = rect.Y + (rect.Height * 0.5f);
        float u = rect.Width / 50f;
        ColorRgba ghost = new(76, 86, 102, 115);

        if (armorIndex is < 0 or >= 4)
        {
            float cyRing = rect.Y + (rect.Height * 0.44f);
            batch.DrawCircle(new Vector2(cx, cyRing), 8f * u, ghost, 16, MathF.Max(2f, 3f * u));
            batch.FillCircle(new Vector2(cx, cyRing - (10f * u)), 3f * u, ghost, 8);
            return;
        }

        switch (armorIndex)
        {
            case 0: // Helmet
                batch.FillRectangle(new RectangleF(cx - (10f * u), cy - (9f * u), 20f * u, 12f * u), ghost);
                batch.FillRectangle(new RectangleF(cx - (12f * u), cy + (1f * u), 24f * u, 5f * u), ghost);
                break;
            case 1: // Chestplate
                batch.FillRectangle(new RectangleF(cx - (13f * u), cy - (10f * u), 26f * u, 7f * u), ghost);
                batch.FillRectangle(new RectangleF(cx - (9f * u), cy - (3f * u), 18f * u, 14f * u), ghost);
                break;
            case 2: // Greaves / Legs
                batch.FillRectangle(new RectangleF(cx - (9f * u), cy - (11f * u), 18f * u, 6f * u), ghost);
                batch.FillRectangle(new RectangleF(cx - (9f * u), cy - (5f * u), 7f * u, 16f * u), ghost);
                batch.FillRectangle(new RectangleF(cx + (2f * u), cy - (5f * u), 7f * u, 16f * u), ghost);
                break;
            default: // Boots
                batch.FillRectangle(new RectangleF(cx - (10f * u), cy - (8f * u), 7f * u, 12f * u), ghost);
                batch.FillRectangle(new RectangleF(cx - (12f * u), cy + (3f * u), 10f * u, 6f * u), ghost);
                batch.FillRectangle(new RectangleF(cx + (3f * u), cy - (8f * u), 7f * u, 12f * u), ghost);
                batch.FillRectangle(new RectangleF(cx + (2f * u), cy + (3f * u), 10f * u, 6f * u), ghost);
                break;
        }
    }
}
