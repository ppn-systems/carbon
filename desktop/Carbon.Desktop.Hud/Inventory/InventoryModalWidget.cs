// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Items;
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
using Carbon.Progression.Characters;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Items.Enhancement;
using Carbon.Progression.Skills;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Hud.Inventory;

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
    private readonly InventoryConfirmDialog _dialog = new();
    private readonly CreativeCatalogPanel _creativePanel = new(state);
    private readonly List<SkillDefinition> _skillScratch = new(8);
    private readonly CachedLabel<int>[] _slotQuantities = CachedLabel<int>.Rows(PlayerInventoryLayout.TotalCapacity);
    private readonly CachedLabel<int> _carriedQuantity = new();
    private readonly CachedLabel<(string Hero, int Level, int Version)> _summaryHeader = new();
    private readonly CachedText _vitals = new();
    private readonly CachedLabel<(int Attack, int Defense, float Crit, int Version)> _summaryStats = new();
    private readonly CachedText _potentialsBtn = new();
    private readonly CachedText _skillsBtn = new();

    /// <summary>Gets the split/confirm dialog state shown on top of the bag.</summary>
    public InventoryDialogState Dialog => _dialog.State;

    /// <summary>Gets the carried slot (<see cref="HudUiState.CarriedInventorySlot"/>), drawn highlighted.</summary>
    public int CarriedSlot => state.CarriedInventorySlot;

    /// <summary>Gets the right-hand Creative Catalog panel (ADR-078).</summary>
    internal CreativeCatalogPanel CreativePanel => _creativePanel;

    private bool ShowCreativeCatalog => state.IsCreativeMode;

    private PlayerModalLayout ComputeCurrentLayout(int viewportWidth, int viewportHeight) =>
        PlayerModalTabs.ComputeInventoryLayout(viewportWidth, viewportHeight, this.ShowCreativeCatalog);

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        return state.IsCreativeMode
            ? CreativeCatalogLayout.ContainsCreativeModal(in layout, mousePos, (int)state.CreativeCatalog.ActiveCategory)
            : PlayerModalTabs.ContainsWindow(in layout, mousePos);
    }

    public bool TryHitTestSlot(Vector2 mousePos, int viewportWidth, int viewportHeight, out ushort slotIndex)
    {
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        int limit = state.IsCreativeMode && !state.CreativeCatalog.IsSurvivalTab
            ? PlayerInventoryLayout.HotbarCount
            : PlayerInventoryLayout.TotalCapacity;
        for (int s = 0; s < limit; s++)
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
        if (state.IsCreativeMode && !state.CreativeCatalog.IsSurvivalTab)
        {
            return false;
        }

        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        return InventoryModalLayout.GetCharacterDetailsButtonRect(in layout).Contains(mousePos);
    }

    public bool TryHitTestSkillsButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (state.IsCreativeMode && !state.CreativeCatalog.IsSurvivalTab)
        {
            return false;
        }

        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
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
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        if (world.IsLocalPlayerCreative)
        {
            _creativePanel.DrawInactiveTabsSkin(spriteBatch, skin, in layout, mouseScreenPos);
        }

        PlayerModalTabs.DrawWindowChromeSkin(spriteBatch, skin, in layout);

        if (world.IsLocalPlayerCreative)
        {
            _creativePanel.DrawSkin(spriteBatch, skin, world, in layout, mouseScreenPos);
        }

        bool showSurvivalBody = !world.IsLocalPlayerCreative || state.CreativeCatalog.IsSurvivalTab;
        if (showSurvivalBody)
        {
            RectangleF stageCard = InventoryModalLayout.GetStageCardRect(in layout);
            skin.DrawCard(spriteBatch, in stageCard, UiPalette.BorderSubtle, bodyAlpha: 236);

            RectangleF dollCard = InventoryModalLayout.GetPaperDollRect(in layout);
            skin.DrawInset(spriteBatch, in dollCard, UiPalette.SlotFill, UiPalette.BorderSubtle);

            RectangleF summaryCard = InventoryModalLayout.GetSummaryCardRect(in layout);
            skin.DrawInset(spriteBatch, in summaryCard, UiPalette.SlotFill, UiPalette.BorderSubtle);
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        int slotLimit = showSurvivalBody ? PlayerInventoryLayout.TotalCapacity : PlayerInventoryLayout.HotbarCount;
        for (int s = 0; s < slotLimit && s < slots.Length; s++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, s);
            bool hovered = mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value);
            bool carried = s == this.CarriedSlot;
            bool isEquip = s >= PlayerInventoryLayout.BagLimit;
            ItemRarity rarity = slots[s].IsEmpty || carried ? ItemRarity.Common : ItemRarityColors.GetRarity(world.Items.Rules, slots[s].ItemId);

            bool underLevel = !world.IsLocalPlayerCreative &&
                !carried &&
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
                    : (hovered || isEquip ? UiPalette.BorderOuter : slots[s].IsEmpty ? UiPalette.SocketEmptyBorder : UiPalette.BorderSubtle);
            skin.DrawSlot(spriteBatch, in rect, fill, border);
        }

        if (showSurvivalBody)
        {
            RectangleF potentialsBtn = InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);
            DrawSummaryActionSkin(spriteBatch, skin, in potentialsBtn, highlighted: world.LocalUnspentStatPoints > 0, enabled: true, mouseScreenPos);

            RectangleF skillsBtn = InventoryModalLayout.GetSkillsButtonRect(in layout);
            bool hasClassSkills = PlayerModalTabs.HasClassSkills(world, _skillScratch);
            DrawSummaryActionSkin(spriteBatch, skin, in skillsBtn, highlighted: hasClassSkills && world.LocalUnspentSkillPoints > 0, enabled: hasClassSkills, mouseScreenPos);
        }

        _ = _statsPreview.Update(world, world, world.Progression?.Current, hovered: null);
    }

    public int DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime,
        GraphicsQuality quality = GraphicsQuality.Medium,
        BitmapFont? searchFont = null)
    {
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        bool showSurvivalBody = !world.IsLocalPlayerCreative || state.CreativeCatalog.IsSurvivalTab;

        if (showSurvivalBody)
        {
            RectangleF dollRect = InventoryModalLayout.GetPaperDollRect(in layout);
            if (art is not null && CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out CompiledVectorRig? heroRig, out CharacterPalette palette) && heroRig is not null)
            {
                ItemSlot activeItem = world.SelectedHotbarSlot < slots.Length ? slots[world.SelectedHotbarSlot] : ItemSlot.Empty;
                CompiledItemVectorArt? weaponArt = null;
                if (!activeItem.IsEmpty)
                {
                    _ = art.TryGetItem(activeItem.ItemId, out weaponArt);
                }

                CodexView codex = world.Codex;
                ushort rawHead = PlayerInventoryLayout.HeadSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.HeadSlot].ItemId : (ushort)0;
                ushort rawChest = PlayerInventoryLayout.ChestSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.ChestSlot].ItemId : (ushort)0;
                ushort rawLegs = PlayerInventoryLayout.LegsSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.LegsSlot].ItemId : (ushort)0;
                ushort rawFeet = PlayerInventoryLayout.FeetSlot < slots.Length ? (ushort)slots[PlayerInventoryLayout.FeetSlot].ItemId : (ushort)0;
                VisualEquipmentLoadout loadout = new(
                    CosmeticSlotIds.ResolveVisualItemId(rawHead, codex.CosmeticHeadId),
                    CosmeticSlotIds.ResolveVisualItemId(rawChest, codex.CosmeticChestId),
                    CosmeticSlotIds.ResolveVisualItemId(rawLegs, codex.CosmeticLegsId),
                    CosmeticSlotIds.ResolveVisualItemId(rawFeet, codex.CosmeticFeetId),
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
                (Vector2 coinCenter, Vector2 diamondCenter, float walletIconSize) = InventoryModalLayout.GetWalletGeometry(in layout);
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
        }

        float bagIconSize = MathF.Round(InventoryModalLayout.BaseBagIconSize * s);
        float equipIconSize = MathF.Round(InventoryModalLayout.BaseEquipIconSize * s);
        float barInset = MathF.Round(5f * s);
        float barH = MathF.Max(3f, MathF.Round(3.5f * s));
        int hoveredSlot = -1;
        int slotLimit = showSurvivalBody ? PlayerInventoryLayout.TotalCapacity : PlayerInventoryLayout.HotbarCount;
        for (int idx = 0; idx < slotLimit && idx < slots.Length; idx++)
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

                EnhancementSlotOverlay.DrawFrame(batch, in rect, tierLevel, s);

                if (world.Items.Rules.Items.TryGet(item.ItemId, out ItemArchetype? def) && def.MaxDurability > 0f)
                {
                    byte upg = ItemEnhancementPolicy.GetUpgradeLevel(in item);
                    float effMax = MathF.Max(1f, ItemEnhancementPolicy.GetEffectiveMaxDurability(world.Items.Rules, def, upg));
                    float frac = Math.Clamp(item.Durability / effMax, 0f, 1f);
                    ColorRgba dCol = DurabilityBarStyle.GetFill(world.Items.Rules.Repair, item.Durability, effMax);
                    float barW = rect.Width - (barInset * 2f);
                    float barY = rect.Bottom - barH - MathF.Round(3f * s);
                    batch.FillRectangle(new RectangleF(rect.X + barInset, barY, barW, barH), UiPalette.BarRim);
                    batch.FillRectangle(new RectangleF(rect.X + barInset, barY, MathF.Max(2f, barW * frac), barH), dCol);
                }
            }
        }

        if (world.IsLocalPlayerCreative)
        {
            _ = _creativePanel.DrawGeometry(batch, world, art, searchFont, in layout, animTime, quality);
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
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        string windowTitle = world.IsLocalPlayerCreative
            ? GameText.Get(CreativeCatalogPanel.CategoryKey(state.CreativeCatalog.ActiveCategory))
            : GameText.Get("hud.window.inventory");
        PlayerModalTabs.DrawWindowChromeText(spriteBatch, uiFont, in layout, windowTitle);
        if (world.IsLocalPlayerCreative)
        {
            _creativePanel.DrawText(spriteBatch, uiFont, fonts.Caption, in layout, UiPalette.TextOutline);
        }

        ColorRgba black = UiPalette.TextOutline;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        bool showSurvivalBody = !world.IsLocalPlayerCreative || state.CreativeCatalog.IsSurvivalTab;
        if (showSurvivalBody)
        {
            this.DrawSummaryText(spriteBatch, uiFont, numericFont, world, in layout);
        }

        int slotLimit = showSurvivalBody ? PlayerInventoryLayout.TotalCapacity : PlayerInventoryLayout.HotbarCount;
        for (int idx = 0; idx < slotLimit && idx < slots.Length; idx++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, idx);
            ItemSlot item = slots[idx];

            if (!item.IsEmpty && idx != this.CarriedSlot)
            {
                EnhancementSlotOverlay.DrawBadgeText(spriteBatch, numericFont, in rect, ItemEnhancementPolicy.GetUpgradeLevel(in item), layout.TextScale, s);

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
        (Vector2 coinCenter, Vector2 diamondCenter, float walletIconSize) = InventoryModalLayout.GetWalletGeometry(in layout);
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
            ? _potentialsBtn.Format("inventory.potentials_btn_points", new TextArg("count", unspentStats))
            : GameText.Get("inventory.potentials_btn");
        DrawSummaryActionText(spriteBatch, uiFont, in potentialsBtn, potentialsText, enabled: true, s, ts);

        RectangleF skillsBtn = InventoryModalLayout.GetSkillsButtonRect(in layout);
        bool hasClassSkills = PlayerModalTabs.HasClassSkills(world, _skillScratch);
        ushort unspentSkills = world.LocalUnspentSkillPoints;
        string skillsText = hasClassSkills && unspentSkills > 0
            ? _skillsBtn.Format("inventory.skills_btn_points", new TextArg("count", unspentSkills))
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

    /// <summary>Formats <paramref name="value"/> as <c>N0</c> (invariant) into <paramref name="buffer"/>; 32 chars fit any long.</summary>
    internal static ReadOnlySpan<char> FormatBalance(long value, Span<char> buffer) =>
        value.TryFormat(buffer, out int written, "N0", CultureInfo.InvariantCulture) ? buffer[..written] : [];

    public void DrawTopOverlayGeometry(
        GeometryBatch batch,
        GameFontSet fonts,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        int hoveredSlot)
    {
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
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

        if (world.IsLocalPlayerCreative && state.CreativeCatalog.CarriedItemId != 0)
        {
            _creativePanel.DrawTopOverlayGeometry(batch, fonts, world, art, in layout, viewportWidth, viewportHeight, mouseScreenPos);
            return;
        }

        if (hoveredSlot >= 0 && hoveredSlot < slots.Length && !slots[hoveredSlot].IsEmpty && mouseScreenPos.HasValue)
        {
            _ = _tooltip.Update(world.Items, hoveredSlot, in slots[hoveredSlot], world.IsLocalPlayerCreative ? ushort.MaxValue : world.LocalPlayerLevel, world.Foods);
            RectangleF tip = ComputeTooltipRect(_tooltip.Lines, fonts, in layout, mouseScreenPos.Value, viewportWidth, viewportHeight);
            ItemRarity rarity = ItemRarityColors.GetRarity(world.Items.Rules, slots[hoveredSlot].ItemId);
            ColorRgba frame = rarity == ItemRarity.Common ? UiPalette.BorderOuter : ItemRarityColors.GetBorder(rarity);
            TooltipRenderer.DrawPanel(batch, in tip, frame, s);
        }
        else if (world.IsLocalPlayerCreative)
        {
            _creativePanel.DrawTopOverlayGeometry(batch, fonts, world, art, in layout, viewportWidth, viewportHeight, mouseScreenPos);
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
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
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

        if (world.IsLocalPlayerCreative && state.CreativeCatalog.CarriedItemId != 0)
        {
            _creativePanel.DrawTopOverlayText(spriteBatch, fonts, world, in layout, viewportWidth, viewportHeight, mouseScreenPos);
            return;
        }

        if (hoveredSlot >= 0 && mouseScreenPos.HasValue && hoveredSlot < slots.Length && !slots[hoveredSlot].IsEmpty)
        {
            _ = _tooltip.Update(world.Items, hoveredSlot, in slots[hoveredSlot], world.IsLocalPlayerCreative ? ushort.MaxValue : world.LocalPlayerLevel, world.Foods);
            RectangleF tip = ComputeTooltipRect(_tooltip.Lines, fonts, in layout, mouseScreenPos.Value, viewportWidth, viewportHeight);
            TooltipRenderer.DrawLines(spriteBatch, fonts, _tooltip.Lines, in tip, layout.Scale, layout.TextScale);
        }
        else if (world.IsLocalPlayerCreative)
        {
            _creativePanel.DrawTopOverlayText(spriteBatch, fonts, world, in layout, viewportWidth, viewportHeight, mouseScreenPos);
        }
    }

    internal static RectangleF GetCharacterDetailsButtonRectForTesting(in PlayerModalLayout layout) =>
        InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);

    internal static RectangleF GetSkillsButtonRectForTesting(in PlayerModalLayout layout) =>
        InventoryModalLayout.GetSkillsButtonRect(in layout);

    internal static RectangleF GetDialogButtonRectForTesting(in PlayerModalLayout layout, InventoryDialogButton button) =>
        InventoryConfirmDialog.GetButtonRect(in layout, button);

    internal static RectangleF GetSlotRectForTesting(in PlayerModalLayout layout, int slotIndex) =>
        InventoryModalLayout.GetSlotRect(in layout, slotIndex);

    /// <summary>Gets the item tooltip's rectangle for <paramref name="lines"/> next to the mouse, kept on screen.</summary>
    internal static RectangleF ComputeTooltipRect(IReadOnlyList<ItemTooltipLine> lines, GameFontSet fonts, in PlayerModalLayout layout, Vector2 mouse, int viewportWidth, int viewportHeight) =>
        TooltipRenderer.Place(lines, fonts, mouse, viewportWidth, viewportHeight, layout.Scale, layout.TextScale);

    private static void DrawEmptyEquipmentSilhouette(GeometryBatch batch, in RectangleF rect, int armorIndex)
    {
        float cx = rect.X + (rect.Width * 0.5f);
        float cy = rect.Y + (rect.Height * 0.5f);
        float u = rect.Width / 46f;
        ColorRgba ghost = UiPalette.SocketSilhouette;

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
