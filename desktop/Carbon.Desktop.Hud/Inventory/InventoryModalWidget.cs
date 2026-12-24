// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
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

    private readonly ItemCard _card = new();
    private readonly CharacterStatsPreview _statsPreview = new();
    private readonly InventoryConfirmDialog _dialog = new(state.Marks);
    private readonly CreativeCatalogPanel _creativePanel = new(state);
    private readonly List<SkillDefinition> _skillScratch = new(8);
    private readonly CachedLabel<int>[] _slotQuantities = CachedLabel<int>.Rows(PlayerInventoryLayout.TotalCapacity);
    private readonly CachedLabel<int> _carriedQuantity = new();
    private readonly CachedLabel<(string Hero, ulong Power, int Version)> _summaryHeader = new();
    private readonly CachedText _vitals = new();
    private readonly CachedLabel<(int Attack, int Defense, float Crit, int Version)> _summaryStats = new();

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

    /// <summary>Gets whether the sort button was hit; the creative catalog pages have none.</summary>
    public bool TryHitTestSortButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (state.IsCreativeMode && !state.CreativeCatalog.IsSurvivalTab)
        {
            return false;
        }

        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        return InventoryModalLayout.GetSortButtonRect(in layout).Contains(mousePos);
    }

    /// <summary>Gets whether the quick stack button was hit; the creative catalog pages have none.</summary>
    public bool TryHitTestQuickStackButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (state.IsCreativeMode && !state.CreativeCatalog.IsSurvivalTab)
        {
            return false;
        }

        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        return InventoryModalLayout.GetQuickStackButtonRect(in layout).Contains(mousePos);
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

    /// <summary>Gets whether the close button was hit.</summary>
    public bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        return UiWindowFrame.CloseRect(WindowRect(in layout), layout.Scale).Contains(mousePos);
    }

    private static RectangleF WindowRect(in PlayerModalLayout layout) => new(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH);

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

        RectangleF window = WindowRect(in layout);
        RectangleF close = UiWindowFrame.CloseRect(in window, layout.Scale);
        UiWindowFrame.Draw(spriteBatch, skin, in window, UiButton.Resolve(in close, mouseScreenPos, state.PointerDown), layout.Scale);

        if (world.IsLocalPlayerCreative)
        {
            _creativePanel.DrawSkin(spriteBatch, skin, world, in layout, mouseScreenPos);
        }

        bool showSurvivalBody = !world.IsLocalPlayerCreative || state.CreativeCatalog.IsSurvivalTab;
        if (showSurvivalBody)
        {
            RectangleF stageCard = InventoryModalLayout.GetStageCardRect(in layout);
            UiSurface.DrawCard(spriteBatch, skin, in stageCard);

            RectangleF dollCard = InventoryModalLayout.GetPaperDollRect(in layout);
            UiSurface.DrawCard(spriteBatch, skin, in dollCard);

            RectangleF summaryCard = InventoryModalLayout.GetSummaryCardRect(in layout);
            UiSurface.DrawCard(spriteBatch, skin, in summaryCard);
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        int slotLimit = showSurvivalBody ? PlayerInventoryLayout.TotalCapacity : PlayerInventoryLayout.HotbarCount;
        for (int s = 0; s < slotLimit && s < slots.Length; s++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, s);
            bool hovered = mouseScreenPos.HasValue && rect.Contains(mouseScreenPos.Value);
            bool carried = s == this.CarriedSlot;
            ItemRarity rarity = slots[s].IsEmpty || carried ? ItemRarity.Common : ItemRarityColors.GetRarity(world.Items.Rules, slots[s].ItemId);
            ColorRgba accent = carried ? UiPalette.Ember : rarity != ItemRarity.Common ? ItemRarityColors.GetBorder(rarity) : default;
            UiSurface.DrawSlot(spriteBatch, skin, in rect, slots[s].IsEmpty || carried, hovered, accent);
        }

        if (showSurvivalBody)
        {
            RectangleF potentialsBtn = InventoryModalLayout.GetCharacterDetailsButtonRect(in layout);
            this.DrawSummaryActionSkin(spriteBatch, skin, in potentialsBtn, highlighted: world.LocalPlayerPotential >= 100UL, enabled: true, mouseScreenPos);

            RectangleF sortBtn = InventoryModalLayout.GetSortButtonRect(in layout);
            this.DrawSummaryActionSkin(spriteBatch, skin, in sortBtn, highlighted: false, enabled: true, mouseScreenPos);

            RectangleF stackBtn = InventoryModalLayout.GetQuickStackButtonRect(in layout);
            this.DrawSummaryActionSkin(spriteBatch, skin, in stackBtn, highlighted: false, enabled: true, mouseScreenPos);

            RectangleF skillsBtn = InventoryModalLayout.GetSkillsButtonRect(in layout);
            bool hasClassSkills = PlayerModalTabs.HasClassSkills(world, _skillScratch);
            this.DrawSummaryActionSkin(spriteBatch, skin, in skillsBtn, highlighted: hasClassSkills && world.LocalTrainingSkillId != 0, enabled: hasClassSkills, mouseScreenPos);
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
            batch.FillRectangle(new RectangleF(layout.ContentX, divY, layout.ContentW, 1f), UiPalette.Hairline);
        }

        float bagIconSize = MathF.Round(InventoryModalLayout.BaseBagIconSize * s);
        float equipIconSize = MathF.Round(InventoryModalLayout.BaseEquipIconSize * s);
        RectangleF window = WindowRect(in layout);
        UiWindowFrame.DrawCloseGlyph(batch, in window, s);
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

                if (state.Marks.IsFavorite(item.ItemId))
                {
                    UiGlyphs.DrawStar(batch, new Vector2(rect.X + MathF.Round(8f * s), rect.Y + MathF.Round(8f * s)), MathF.Round(6f * s), UiPalette.TextWarm);
                }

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
        int viewportHeight,
        Vector2? mouseScreenPos = null)
    {
        BitmapFont uiFont = fonts.Ui;
        BitmapFont numericFont = fonts.Numeric;
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        string windowTitle = world.IsLocalPlayerCreative
            ? GameText.Get(CreativeCatalogPanel.CategoryKey(state.CreativeCatalog.ActiveCategory))
            : GameText.Get("hud.window.inventory");
        UiWindowFrame.DrawTitle(spriteBatch, uiFont, windowTitle, layout.ContentX, layout.Oy, layout.ContentW * 0.5f, s);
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
            this.DrawSummaryText(spriteBatch, uiFont, numericFont, world, in layout, mouseScreenPos);
        }

        int slotLimit = showSurvivalBody ? PlayerInventoryLayout.TotalCapacity : PlayerInventoryLayout.HotbarCount;
        for (int idx = 0; idx < slotLimit && idx < slots.Length; idx++)
        {
            RectangleF rect = InventoryModalLayout.GetSlotRect(in layout, idx);
            ItemSlot item = slots[idx];

            if (!item.IsEmpty && idx != this.CarriedSlot)
            {
                EnhancementSlotOverlay.DrawBadgeText(spriteBatch, numericFont, in rect, ItemEnhancementPolicy.GetUpgradeLevel(in item), UiMetrics.BodyScale, s);

                if (item.Quantity > 1)
                {
                    string qTxt = _slotQuantities[idx].Get(item.Quantity, static q => $"{q}");
                    TextMeasureOutcome qSize = numericFont.MeasureString(qTxt, TextLayoutOptions.Default, UiMetrics.BodyScale);
                    spriteBatch.DrawOutlinedString(
                        numericFont,
                        qTxt,
                        new Vector2(rect.Right - qSize.Width - MathF.Round(4f * s), rect.Bottom - qSize.Height - MathF.Round(2f * s)),
                        UiPalette.TextPrimary,
                        black,
                        1,
                        UiMetrics.BodyScale);
                }
            }
        }
    }

    private void DrawSummaryText(SpriteBatch spriteBatch, BitmapFont uiFont, BitmapFont numericFont, IWorldReadModel world, in PlayerModalLayout layout,
        Vector2? mouse)
    {
        float s = layout.Scale;
        const float ts = UiMetrics.BodyScale;
        ColorRgba black = UiPalette.TextOutline;
        RectangleF card = InventoryModalLayout.GetSummaryCardRect(in layout);
        float pad = MathF.Round(10f * s);
        float textX = card.X + pad;
        float maxBodyW = card.Width - (pad * 2f);

        // Row 1: Hero (left) + Exact SM (right)
        string hero = string.IsNullOrWhiteSpace(world.ActiveCharacterName) ? GameText.Get("character.hero") : world.ActiveCharacterName;
        string smText = _summaryHeader.Get((string.Empty, world.LocalPlayerPower, GameText.Current.Version), static k => GameText.Format("hud.power_short", new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatExact(k.Power))));
        float smW = numericFont.MeasureString(smText, scale: ts).Width;
        float heroMaxW = MathF.Max(40f, maxBodyW - smW - MathF.Round(8f * s));
        spriteBatch.DrawOutlinedString(
            uiFont,
            NineSliceUiSkin.TruncateToWidth(uiFont, hero, heroMaxW, ts),
            new Vector2(textX, card.Y + MathF.Round(10f * s)),
            UiPalette.TextWarm,
            black,
            1,
            ts);
        spriteBatch.DrawOutlinedString(
            numericFont,
            smText,
            new Vector2(card.Right - pad - smW, card.Y + MathF.Round(10f * s)),
            UiPalette.TextPrimary,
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
        this.DrawSummaryActionText(spriteBatch, uiFont, in potentialsBtn, GameText.Get("inventory.potentials_btn"), enabled: true, mouse, s, ts);

        RectangleF sortBtn = InventoryModalLayout.GetSortButtonRect(in layout);
        this.DrawSummaryActionText(spriteBatch, uiFont, in sortBtn, GameText.Get("inventory.sort"), enabled: true, mouse, s, ts);
        RectangleF stackBtn = InventoryModalLayout.GetQuickStackButtonRect(in layout);
        this.DrawSummaryActionText(spriteBatch, uiFont, in stackBtn, GameText.Get("inventory.quick_stack"), enabled: true, mouse, s, ts);

        RectangleF skillsBtn = InventoryModalLayout.GetSkillsButtonRect(in layout);
        bool hasClassSkills = PlayerModalTabs.HasClassSkills(world, _skillScratch);
        string skillsText = hasClassSkills && world.LocalTrainingSkillId != 0
            ? GameText.Get("inventory.skills_btn_training")
            : GameText.Get("inventory.skills_btn");
        this.DrawSummaryActionText(spriteBatch, uiFont, in skillsBtn, skillsText, enabled: hasClassSkills, mouse, s, ts);
    }

    private void DrawSummaryActionSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in RectangleF rect,
        bool highlighted,
        bool enabled,
        Vector2? mouseScreenPos) =>
        UiButton.Draw(
            spriteBatch,
            skin,
            in rect,
            highlighted ? UiButtonKind.Primary : UiButtonKind.Secondary,
            UiButton.Resolve(in rect, mouseScreenPos, state.PointerDown, enabled));

    private void DrawSummaryActionText(
        SpriteBatch spriteBatch,
        BitmapFont uiFont,
        in RectangleF rect,
        string label,
        bool enabled,
        Vector2? mouse,
        float s,
        float ts)
    {
        UiButtonState button = UiButton.Resolve(in rect, mouse, state.PointerDown, enabled);
        RectangleF at = UiButton.LabelRect(in rect, button);
        NineSliceUiSkin.DrawCenteredText(
            spriteBatch,
            uiFont,
            NineSliceUiSkin.TruncateToWidth(uiFont, label, rect.Width - MathF.Round(8f * s), ts),
            in at,
            UiButton.TextColor(button),
            UiPalette.TextOutline,
            ts);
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
        int hoveredSlot,
        bool softShadows)
    {
        PlayerModalLayout layout = this.ComputeCurrentLayout(viewportWidth, viewportHeight);
        float s = layout.Scale;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        if (this.Dialog.IsOpen)
        {
            _dialog.DrawGeometry(batch, world, art, in layout, mouseScreenPos, state.PointerDown, softShadows);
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
            _ = _card.Fill(world, in slots[hoveredSlot], hoveredSlot, state.Marks.IsFavorite(slots[hoveredSlot].ItemId));
            RectangleF tip = ComputeTooltipRect(_card.Lines, fonts, in layout, InventoryModalLayout.GetSlotRect(in layout, hoveredSlot), viewportWidth, viewportHeight);
            ItemCard.DrawPanel(batch, world, slots[hoveredSlot].ItemId, in tip, s);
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
            _dialog.DrawText(spriteBatch, fonts.Ui, world, in layout, mouseScreenPos, state.PointerDown);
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
                    UiMetrics.BodyScale);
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
            _ = _card.Fill(world, in slots[hoveredSlot], hoveredSlot, state.Marks.IsFavorite(slots[hoveredSlot].ItemId));
            RectangleF tip = ComputeTooltipRect(_card.Lines, fonts, in layout, InventoryModalLayout.GetSlotRect(in layout, hoveredSlot), viewportWidth, viewportHeight);
            TooltipRenderer.DrawLines(spriteBatch, fonts, _card.Lines, in tip, layout.Scale, layout.TextScale);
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

    /// <summary>Gets the item tooltip's rectangle for <paramref name="lines"/> beside the hovered <paramref name="anchor"/>.</summary>
    internal static RectangleF ComputeTooltipRect(IReadOnlyList<ItemTooltipLine> lines, GameFontSet fonts, in PlayerModalLayout layout, in RectangleF anchor, int viewportWidth, int viewportHeight, float textScale = 0f) =>
        TooltipRenderer.Place(lines, fonts, in anchor, WindowRect(in layout), viewportWidth, viewportHeight, layout.Scale, textScale > 0f ? textScale : layout.TextScale);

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
