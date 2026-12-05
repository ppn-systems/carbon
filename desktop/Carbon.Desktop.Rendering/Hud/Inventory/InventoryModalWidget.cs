// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Fonts;
using Carbon.Desktop.Rendering.Hud.Character;
using Carbon.Desktop.Rendering.Hud.Crafting;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Desktop.Rendering.VectorArt.Animation;
using Carbon.Desktop.Rendering.VectorArt.Characters;
using Carbon.Desktop.Rendering.VectorArt.Items;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Progression;

namespace Carbon.Desktop.Rendering.Hud.Inventory;

/// <summary>
/// 42-slot Bag, Armor &amp; Ring modal (<c>[I]</c>) framed in a compact Minecraft-style standalone window: 4 vertical armor
/// slots beside the character preview, 2 top-aligned vertical ring slots, a concise stats &amp; wallet summary card
/// with a Details &amp; Points popup button, rarity borders, clean tooltips, and split/drop dialogs (ADR-020).
/// </summary>
internal sealed class InventoryModalWidget(HudUiState state)
{
    private static readonly ColorRgba s_goldText = new(250, 204, 21, 255);
    private static readonly ColorRgba s_diamondText = new(103, 232, 249, 255);

    private readonly ItemTooltipBuilder _tooltip = new();
    private readonly CharacterStatsPreview _statsPreview = new();
    private readonly InventoryDialogRenderer _dialog = new();
    private readonly List<SkillDefinition> _skillScratch = new(8);
    private readonly CachedLabel<int>[] _slotQuantities = CachedLabel<int>.Rows(PlayerInventoryLayout.TotalCapacity);
    private readonly CachedLabel<int> _carriedQuantity = new();
    private readonly CachedLabel<(string Hero, int Level, int Version)> _summaryHeader = new();
    private readonly CachedText _vitals = new();
    private readonly CachedLabel<(int Attack, int Defense, float Crit, int Version)> _summaryStats = new();

    /// <summary>Gets the split/confirm dialog state shown on top of the bag.</summary>
    public InventoryDialogState Dialog => _dialog.State;

    /// <summary>Gets the carried slot (<see cref="HudUiState.CarriedInventorySlot"/>), drawn highlighted.</summary>
    public int CarriedSlot => state.CarriedInventorySlot;

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        return PlayerModalTabs.ContainsWindow(in layout, mousePos);
    }

    public bool TryHitTestSlot(Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort slotIndex)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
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
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        return InventoryModalLayout.GetCharacterDetailsButtonRect(in layout).Contains(mousePos);
    }

    public bool TryHitTestSkillsButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        return InventoryModalLayout.GetSkillsButtonRect(in layout).Contains(mousePos);
    }

    public InventoryDialogButton HitTestDialog(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        _dialog.HitTest(mousePos, viewportWidth, viewportHeight);

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        PlayerModalTabs.DrawWindowChromeSkin(spriteBatch, skin, in layout);

        RectangleF stageCard = InventoryModalLayout.GetStageCardRect(in layout);
        skin.DrawCard(spriteBatch, in stageCard, UiPalette.BorderSubtle, bodyAlpha: 236);

        RectangleF dollCard = InventoryModalLayout.GetPaperDollRect(in layout);
        skin.DrawInset(spriteBatch, in dollCard, UiPalette.SlotFill, UiPalette.BorderSubtle);

        RectangleF summaryCard = InventoryModalLayout.GetSummaryCardRect(in layout);
        skin.DrawInset(spriteBatch, in summaryCard, UiPalette.SlotFill, UiPalette.BorderSubtle);

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        for (int s = 0; s < PlayerInventoryLayout.TotalCapacity && s < slots.Length; s++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, s);
            bool hovered = mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value);
            bool carried = s == this.CarriedSlot;
            bool isEquip = s >= PlayerInventoryLayout.BagLimit;
            ItemRarity rarity = slots[s].IsEmpty || carried ? ItemRarity.Common : ItemRarityColors.GetRarity(world.Items.Rules, slots[s].ItemId);

            bool underLevel = !carried &&
                !slots[s].IsEmpty &&
                world.Items.Rules.Items.TryGet(slots[s].ItemId, out ItemArchetype? slotDef) &&
                slotDef.EquipSlot != EquipmentSlotKind.None &&
                world.LocalPlayerLevel < slotDef.RequiredLevel;
            ColorRgba fill = carried
                ? UiPalette.SlotSelectedFill
                : underLevel ? UiPalette.DangerFill : (hovered ? UiPalette.SlotHoverFill : UiPalette.SlotFill);
            ColorRgba border = carried
                ? UiPalette.BorderActive
                : underLevel ? UiPalette.DangerBorder : rarity != ItemRarity.Common
                    ? ItemRarityColors.GetBorder(rarity)
                    : (hovered || isEquip ? UiPalette.BorderOuter : UiPalette.BorderSubtle);
            skin.DrawSlot(spriteBatch, in rect, fill, border);
        }

        RectangleF potentialsBtn = InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);
        DrawSummaryActionSkin(spriteBatch, skin, in potentialsBtn, highlighted: world.LocalUnspentStatPoints > 0, enabled: true, mouseScreenPos);

        RectangleF skillsBtn = InventoryModalLayout.GetSkillsButtonRect(in layout);
        bool hasClassSkills = PlayerModalTabs.HasClassSkills(world, _skillScratch);
        DrawSummaryActionSkin(spriteBatch, skin, in skillsBtn, highlighted: hasClassSkills && world.LocalUnspentSkillPoints > 0, enabled: hasClassSkills, mouseScreenPos);

        _ = _statsPreview.Update(world, world, world.Progression?.Current, hovered: null);
    }

    public int DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtStore? art,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime,
        GraphicsQuality quality = GraphicsQuality.Medium)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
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

            float pedR = MathF.Round(19f * s);
            Vector2 pedPos = new(dollRect.X + (dollRect.Width * 0.5f), dollRect.Bottom - MathF.Round(38f * s));
            batch.FillCircle(pedPos + new Vector2(0f, -3f * s), pedR, new ColorRgba(6, 9, 14, 150), 16);
            batch.DrawCircle(pedPos + new Vector2(0f, -3f * s), pedR + 1f, UiPalette.BorderSubtle, 16, 1.2f);
            VectorRigRenderer.DrawEntityRig(
                batch,
                heroRig,
                pedPos,
                Direction8.South,
                "idle",
                animTime,
                isNormalized: false,
                targetHeightOverride: MathF.Round(96f * s),
                hitFlash: 0f,
                equippedItem: weaponArt,
                action: default,
                swingTimer: 0f,
                palette: palette,
                equipment: loadout,
                art: art);
        }

        // Wallet icons on Row 2 inside the summary card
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
        float bagStartY = layout.ContentY + MathF.Round(InventoryModalLayout.BaseStageHeight * s) + MathF.Round(10f * s);
        float divY = bagStartY + (3f * slotSize) + (2f * slotGap) + MathF.Round(6f * s);
        batch.FillRectangle(new RectangleF(layout.ContentX, divY, layout.ContentW, MathF.Max(2f, MathF.Round(2f * s))), UiPalette.BorderSubtle);

        float bagIconSize = MathF.Round(InventoryModalLayout.BaseBagIconSize * s);
        float equipIconSize = MathF.Round(InventoryModalLayout.BaseEquipIconSize * s);
        float barInset = MathF.Round(5f * s);
        float barH = MathF.Max(3f, MathF.Round(3.5f * s));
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
                CompiledItemVectorArt? itemArt = null;
                if (art is not null && art.TryGetItem(item.ItemId, out itemArt))
                {
                    ItemTierBackdrop.Draw(batch, itemArt, new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.46f)), rect.Width);
                }

                if (itemArt is not null)
                {
                    float iconSize = idx >= PlayerInventoryLayout.BagLimit ? equipIconSize : bagIconSize;
                    EnchantGlow glow = world.Items.Rules.Enchantments.GetGlow(item.Enchantments);
                    GearIcon.Draw(batch, itemArt, new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.46f)), iconSize, tierLevel, glow, animTime, quality);
                }

                EnhancementSlotDecor.DrawFrame(batch, in rect, tierLevel, s);

                if (world.Items.Rules.Items.TryGet(item.ItemId, out ItemArchetype? def) && def.MaxDurability > 0f)
                {
                    byte upg = ItemEnhancementPolicy.GetUpgradeLevel(in item);
                    float effMax = MathF.Max(1f, ItemEnhancementPolicy.GetEffectiveMaxDurability(world.Items.Rules, def, upg));
                    float frac = Math.Clamp(item.Durability / effMax, 0f, 1f);
                    ColorRgba dCol = DurabilityBarStyle.GetFill(world.Items.Rules.Repair, item.Durability, effMax);
                    float barW = rect.Width - (barInset * 2f);
                    float barY = rect.Bottom - barH - MathF.Round(3f * s);
                    batch.FillRectangle(new RectangleF(rect.X + barInset, barY, barW, barH), new ColorRgba(8, 10, 14, 240));
                    batch.FillRectangle(new RectangleF(rect.X + barInset, barY, MathF.Max(2f, barW * frac), barH), dCol);
                }
            }
        }

        return hoveredSlot;
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight)
    {
        BitmapFont uiFont = fonts.Ui;
        BitmapFont numericFont = fonts.Numeric;
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        PlayerModalTabs.DrawWindowChromeText(spriteBatch, uiFont, in layout, GameText.Get("hud.window.inventory"));

        ColorRgba black = UiPalette.TextOutline;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        this.DrawSummaryText(spriteBatch, uiFont, numericFont, world, in layout);

        for (int idx = 0; idx < PlayerInventoryLayout.TotalCapacity && idx < slots.Length; idx++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, idx);
            ItemSlot item = slots[idx];

            if (!item.IsEmpty && idx != this.CarriedSlot)
            {
                EnhancementSlotDecor.DrawBadgeText(spriteBatch, numericFont, in rect, ItemEnhancementPolicy.GetUpgradeLevel(in item), layout.TextScale, s);

                if (item.Quantity > 1)
                {
                    string qTxt = _slotQuantities[idx].Get(item.Quantity, static q => $"{q}");
                    TextMeasureOutcome qSize = numericFont.MeasureString(qTxt, TextLayoutOptions.Default, layout.TextScale);
                    spriteBatch.DrawOutlinedString(
                        numericFont,
                        qTxt,
                        new Vector2(rect.Right - qSize.Width - MathF.Round(4f * s), rect.Bottom - qSize.Height - MathF.Round(2f * s)),
                        UiPalette.TextPrimary,
                        black,
                        1,
                        layout.TextScale);
                }
            }
        }
    }

    private void DrawSummaryText(SpriteBatch spriteBatch, BitmapFont uiFont, BitmapFont numericFont, IWorldReadModel world, in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float ts = layout.TextScale;
        ColorRgba black = UiPalette.TextOutline;
        RectangleF card = InventoryModalLayout.GetSummaryCardRect(in layout);
        float pad = MathF.Round(10f * s);
        float textX = card.X + pad;
        float maxBodyW = card.Width - (pad * 2f);

        // Row 1: Hero + Level
        string hero = string.IsNullOrWhiteSpace(world.ActiveCharacterName) ? GameText.Get("character.hero") : world.ActiveCharacterName;
        string header = _summaryHeader.Get((hero, world.LocalPlayerLevel, GameText.Current.Version), static k => $"{k.Hero}  ·  {GameText.Format("hud.level", new TextArg("level", k.Level))}");
        spriteBatch.DrawOutlinedString(
            uiFont,
            NineSliceUiSkin.TruncateToWidth(uiFont, header, maxBodyW, ts),
            new Vector2(textX, card.Y + MathF.Round(10f * s)),
            UiPalette.TextWarm,
            black,
            1,
            ts);

        // Row 2: Gold & Diamonds
        (Vector2 coinCenter, Vector2 diamondCenter, float walletIconSize) = GetWalletGeometry(in layout);
        float textOffsetX = (walletIconSize * 0.5f) + MathF.Round(5f * s);
        float textOffsetY = MathF.Round(8f * ts);
        Span<char> goldBuf = stackalloc char[32];
        Span<char> diamondBuf = stackalloc char[32];
        spriteBatch.DrawOutlinedString(numericFont, FormatBalance(world.LocalPlayerGold, goldBuf), new Vector2(coinCenter.X + textOffsetX, coinCenter.Y - textOffsetY), s_goldText, black, 1, ts);
        spriteBatch.DrawOutlinedString(numericFont, FormatBalance(world.LocalPlayerDiamonds, diamondBuf), new Vector2(diamondCenter.X + textOffsetX, diamondCenter.Y - textOffsetY), s_diamondText, black, 1, ts);

        // Row 3: Vitals
        string vitals = _vitals.Format(
            "character.vitals",
            new TextArg("hp", (long)MathF.Ceiling(world.LocalPlayerHealth)),
            new TextArg("max_hp", (long)MathF.Ceiling(world.LocalPlayerMaxHealth)),
            new TextArg("mp", (long)MathF.Floor(world.LocalPlayerMana)),
            new TextArg("max_mp", (long)MathF.Ceiling(world.LocalPlayerMaxMana)));
        spriteBatch.DrawOutlinedString(
            numericFont,
            NineSliceUiSkin.TruncateToWidth(numericFont, vitals, maxBodyW, ts),
            new Vector2(textX, card.Y + MathF.Round(64f * s)),
            UiPalette.TextPrimary,
            black,
            1,
            ts);

        // Row 4: Concise combat stats
        DerivedCharacterStats now = _statsPreview.Current;
        string statsText = _statsPreview.Config is null
            ? GameText.Get("character.syncing")
            : _summaryStats.Get(
                ((int)MathF.Round(now.AttackMultiplier * 100f), (int)MathF.Round(now.Defense), now.CritChance, GameText.Current.Version),
                static k => string.Create(
                    CultureInfo.InvariantCulture,
                    $"{GameText.Format("inventory.stat.atk", new TextArg("value", k.Attack))} · {GameText.Format("inventory.stat.def", new TextArg("value", k.Defense))} · {GameText.Format("inventory.stat.crit", new TextArg("value", (k.Crit * 100f).ToString("0.#", CultureInfo.InvariantCulture)))}"));
        spriteBatch.DrawOutlinedString(
            numericFont,
            NineSliceUiSkin.TruncateToWidth(numericFont, statsText, maxBodyW, ts),
            new Vector2(textX, card.Y + MathF.Round(90f * s)),
            UiPalette.TextMuted,
            black,
            1,
            ts);

        // Potentials (left) & Skills (right) popup buttons
        RectangleF potentialsBtn = InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);
        ushort unspentStats = world.LocalUnspentStatPoints;
        string potentialsText = unspentStats > 0
            ? GameText.Format("inventory.potentials_btn_points", new TextArg("count", unspentStats))
            : GameText.Get("inventory.potentials_btn");
        DrawSummaryActionText(spriteBatch, uiFont, in potentialsBtn, potentialsText, enabled: true, s, ts);

        RectangleF skillsBtn = InventoryModalLayout.GetSkillsButtonRect(in layout);
        bool hasClassSkills = PlayerModalTabs.HasClassSkills(world, _skillScratch);
        ushort unspentSkills = world.LocalUnspentSkillPoints;
        string skillsText = hasClassSkills && unspentSkills > 0
            ? GameText.Format("inventory.skills_btn_points", new TextArg("count", unspentSkills))
            : GameText.Get("inventory.skills_btn");
        DrawSummaryActionText(spriteBatch, uiFont, in skillsBtn, skillsText, enabled: hasClassSkills, s, ts);
    }

    private static void DrawSummaryActionSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in RectangleF rect,
        bool highlighted,
        bool enabled,
        Vector2? mouseScreenPos)
    {
        bool hovered = enabled && mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value);
        ColorRgba fill = !enabled
            ? UiPalette.SlotFill
            : highlighted
                ? (hovered ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill)
                : (hovered ? UiPalette.SlotHoverFill : UiPalette.CardFill);
        ColorRgba border = !enabled
            ? UiPalette.BorderSubtle
            : highlighted
                ? UiPalette.ConfirmBorder
                : (hovered ? UiPalette.BorderActive : UiPalette.BorderOuter);
        skin.DrawButton(spriteBatch, in rect, fill, border);
    }

    private static void DrawSummaryActionText(
        SpriteBatch spriteBatch,
        BitmapFont uiFont,
        in RectangleF rect,
        string label,
        bool enabled,
        float s,
        float ts)
    {
        float textScale = 0.90f * ts;
        NineSliceUiSkin.DrawCenteredText(
            spriteBatch,
            uiFont,
            NineSliceUiSkin.TruncateToWidth(uiFont, label, rect.Width - MathF.Round(8f * s), textScale),
            in rect,
            enabled ? UiPalette.TextPrimary : UiPalette.TextMuted,
            UiPalette.TextOutline,
            textScale);
    }

    private static (Vector2 CoinCenter, Vector2 DiamondCenter, float IconSize) GetWalletGeometry(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF card = InventoryModalLayout.GetSummaryCardRect(in layout);
        float pad = MathF.Round(10f * s);
        float iconSize = MathF.Round(16f * s);
        float y = card.Y + MathF.Round(42f * s);
        float coinX = card.X + pad;
        float diamondX = card.X + MathF.Round(card.Width * 0.52f);
        return (new Vector2(coinX + (iconSize * 0.5f), y), new Vector2(diamondX + (iconSize * 0.5f), y), iconSize);
    }

    /// <summary>Formats <paramref name="value"/> as <c>N0</c> (invariant) into <paramref name="buffer"/>; 32 chars fit any long.</summary>
    internal static ReadOnlySpan<char> FormatBalance(long value, Span<char> buffer) =>
        value.TryFormat(buffer, out int written, "N0", CultureInfo.InvariantCulture) ? buffer[..written] : [];

    public void DrawTopOverlayGeometry(
        GeometryBatch batch,
        GameFontSet fonts,
        IWorldReadModel world,
        IVectorArtStore? art,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        int hoveredSlot)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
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
                    VectorRigRenderer.DrawItemIcon(batch, dragArt, mouseScreenPos.Value, MathF.Round(InventoryModalLayout.BaseBagIconSize * s));
                }
            }

            return;
        }

        if (hoveredSlot >= 0 && hoveredSlot < slots.Length && !slots[hoveredSlot].IsEmpty && mouseScreenPos.HasValue)
        {
            _ = _tooltip.Update(world.Items, hoveredSlot, in slots[hoveredSlot], world.LocalPlayerLevel, world.Foods);
            RectangleF tip = this.GetTooltipRect(in layout, fonts, mouseScreenPos.Value, viewportWidth, viewportHeight);
            ItemRarity rarity = ItemRarityColors.GetRarity(world.Items.Rules, slots[hoveredSlot].ItemId);
            ColorRgba frame = rarity == ItemRarity.Common ? UiPalette.BorderOuter : ItemRarityColors.GetBorder(rarity);
            batch.FillRectangle(tip, UiPalette.WindowFill);
            batch.FillRectangle(new RectangleF(tip.X, tip.Y, tip.Width, MathF.Max(2f, MathF.Round(3f * s))), frame);
            batch.DrawRectangle(tip, frame, 1.5f);
        }
    }

    public void DrawTopOverlayText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        int hoveredSlot)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        ColorRgba black = UiPalette.TextOutline;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        if (this.Dialog.IsOpen)
        {
            _dialog.DrawText(spriteBatch, fonts.Ui, world, in layout);
            return;
        }

        if (this.CarriedSlot >= 0 && mouseScreenPos.HasValue)
        {
            if (this.CarriedSlot < slots.Length && slots[this.CarriedSlot].Quantity > 1)
            {
                string qty = _carriedQuantity.Get(slots[this.CarriedSlot].Quantity, static q => $"{q}");
                spriteBatch.DrawOutlinedString(
                    fonts.Numeric,
                    qty,
                    mouseScreenPos.Value + new Vector2(MathF.Round(8f * s), MathF.Round(5f * s)),
                    UiPalette.TextPrimary,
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

        _ = _tooltip.Update(world.Items, hoveredSlot, in slots[hoveredSlot], world.LocalPlayerLevel, world.Foods);
        RectangleF tip = this.GetTooltipRect(in layout, fonts, mouseScreenPos.Value, viewportWidth, viewportHeight);
        float padX = MathF.Round(10f * s);
        float minLineH = GetTooltipLineHeight(in layout);
        float innerW = tip.Width - (padX * 2f);
        TextLayoutOptions wrap = new(innerW, wordWrap: true);
        float y = tip.Y + MathF.Round(9f * s);
        IReadOnlyList<ItemTooltipLine> lines = _tooltip.Lines;
        for (int i = 0; i < lines.Count; i++)
        {
            BitmapFont lineFont = fonts.Resolve(lines[i].FontRole);
            spriteBatch.DrawOutlinedString(
                lineFont,
                lines[i].Text,
                new Vector2(tip.X + padX, y),
                in wrap,
                lines[i].Color,
                black,
                1,
                layout.TextScale);
            float measuredH = lineFont.MeasureString(lines[i].Text, innerW, wordWrap: true, layout.TextScale).Height + MathF.Round(4f * s);
            y += MathF.Max(minLineH, measuredH);
        }
    }

    internal static RectangleF GetCharacterDetailsButtonRectForTesting(in PlayerModalLayout layout) =>
        InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);

    internal static RectangleF GetSkillsButtonRectForTesting(in PlayerModalLayout layout) =>
        InventoryModalLayout.GetSkillsButtonRect(in layout);

    internal static RectangleF GetDialogButtonRectForTesting(in PlayerModalLayout layout, InventoryDialogButton button) =>
        InventoryDialogRenderer.GetButtonRect(in layout, button);

    internal static RectangleF GetSlotRectForTesting(in PlayerModalLayout layout, int slotIndex) =>
        InventoryModalLayout.GetSlotRect(in layout, slotIndex);

    private static float GetTooltipLineHeight(in PlayerModalLayout layout) =>
        MathF.Round(23f * layout.Scale * layout.TextScale);

    private RectangleF GetTooltipRect(in PlayerModalLayout layout, GameFontSet fonts, Vector2 mouse, int viewportWidth, int viewportHeight)
    {
        float s = layout.Scale;
        float padX = MathF.Round(10f * s);
        float maxLineW = 0f;
        IReadOnlyList<ItemTooltipLine> lines = _tooltip.Lines;
        for (int i = 0; i < lines.Count; i++)
        {
            BitmapFont lineFont = fonts.Resolve(lines[i].FontRole);
            float w = lineFont.MeasureString(lines[i].Text, TextLayoutOptions.Default, layout.TextScale).Width;
            if (w > maxLineW)
            {
                maxLineW = w;
            }
        }

        float tipW = Math.Clamp(MathF.Ceiling(maxLineW + (padX * 2f) + (4f * s)), MathF.Round(300f * s * layout.TextScale), MathF.Round(420f * s * layout.TextScale));
        float innerW = tipW - (padX * 2f);
        float minLineH = GetTooltipLineHeight(in layout);
        float contentH = 0f;
        for (int i = 0; i < lines.Count; i++)
        {
            BitmapFont lineFont = fonts.Resolve(lines[i].FontRole);
            float measuredH = lineFont.MeasureString(lines[i].Text, innerW, wordWrap: true, layout.TextScale).Height + MathF.Round(4f * s);
            contentH += MathF.Max(minLineH, measuredH);
        }

        float tipH = MathF.Round(18f * s) + MathF.Max(minLineH, contentH);
        float tx = Math.Clamp(mouse.X + MathF.Round(16f * s), 12f, MathF.Max(12f, viewportWidth - tipW - 12f));
        float ty = Math.Clamp(mouse.Y - tipH - MathF.Round(8f * s), 12f, MathF.Max(12f, viewportHeight - tipH - 12f));
        return new RectangleF(tx, ty, tipW, tipH);
    }

    private static void DrawEmptyEquipmentSilhouette(GeometryBatch batch, in RectangleF rect, int armorIndex)
    {
        float cx = rect.X + (rect.Width * 0.5f);
        float cy = rect.Y + (rect.Height * 0.5f);
        float u = rect.Width / 46f;
        ColorRgba ghost = new(76, 86, 102, 115);

        if (armorIndex is < 0 or >= 4)
        {
            batch.DrawCircle(new Vector2(cx, cy + (1f * u)), 8f * u, ghost, 16, MathF.Max(2f, 3f * u));
            batch.FillCircle(new Vector2(cx, cy - (9f * u)), 3f * u, ghost, 8);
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
