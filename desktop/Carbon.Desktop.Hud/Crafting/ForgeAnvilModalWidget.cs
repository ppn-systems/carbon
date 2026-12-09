// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Maps.Building.Structures;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// Dedicated Blacksmith Forge Anvil enhancement window (<c>[U]</c>) skinned with <see cref="NineSliceUiSkin"/>,
/// decoupled cleanly from personal backpack storage and gated by server proximity to a Blacksmith NPC or Forge Anvil (SRP).
/// Its Enchant tab hosts the <see cref="EnchantingPanel"/> (ADR-052), so enchanting needs no extra station.
/// </summary>
internal sealed class ForgeAnvilModalWidget
{
    /// <summary>Smallest scale a protection button label shrinks to before it is cut.</summary>
    private const float MinLabelScale = 0.72f;

    private readonly List<ushort> _eligibleScratch = new(24);
    private readonly CachedLabel<(string Name, byte Level)>[] _gearRowLabels = CachedLabel<(string Name, byte Level)>.Rows(ForgeAnvilLayout.MaxVisibleGearRows);
    private readonly CachedLabel<(string Name, byte Level)> _targetTitle = new();
    private readonly CachedLabel<(byte Level, int Now, int Next)> _targetStep = new();
    private readonly CachedLabel<(string Name, int Have, int Need)>[] _materialLabels = CachedLabel<(string Name, int Have, int Need)>.Rows(ForgeAnvilLayout.MaxMaterialRows);
    private readonly CachedText _gearCountText = new();
    private readonly CachedText _feeText = new();
    private readonly CachedText _forgeBtnText = new();
    private readonly CachedText _maxLevelText = new();
    private readonly CachedText[] _slotTags = CreateTexts(ForgeAnvilLayout.MaxVisibleGearRows);
    private readonly CachedText[] _scrollChoices = CreateTexts(4);

    private static CachedText[] CreateTexts(int count)
    {
        CachedText[] array = new CachedText[count];
        for (int i = 0; i < count; i++)
        {
            array[i] = new CachedText();
        }

        return array;
    }
    private int _selectedSlot = -1;
    private int _scrollOffset;
    private int _protectionChoice = -1;
    private uint _lastTargetItemId;
    private bool _enchantMode;
    private float _animTime;

    /// <summary>Gets the hammer-on-anvil animation shown in the enhance stage (ADR-024).</summary>
    public ForgeEnhancementVfx Vfx { get; } = new();

    /// <summary>Gets the Enchant tab (ADR-052).</summary>
    public EnchantingPanel Enchanting { get; } = new();

    /// <summary>Gets or sets a value indicating whether the Enchant tab is shown instead of Enhance.</summary>
    public bool EnchantMode
    {
        get => _enchantMode;
        set
        {
            if (_enchantMode != value)
            {
                _enchantMode = value;
                _selectedSlot = -1;
                _scrollOffset = 0;
            }
        }
    }

    /// <summary>Advances the forge animation and picks up new server results.</summary>
    public void Update(float dt, IWorldEconomyView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _animTime += dt;
        this.Vfx.Update(dt, world.ForgeResultSerial, world.LastForgeOutcome);
        this.Enchanting.Update(dt, world);
    }

    /// <summary>
    /// Handles a click on the Enchant tab's card (ADR-052). Returns whether it was consumed; <paramref name="submit"/>
    /// names the request to send when the action button was pressed on a valid action.
    /// </summary>
    public bool TryHandleEnchantClick(Vector2 mousePos, IWorldReadModel world, int viewportWidth, int viewportHeight, out EnchantRequest submit)
    {
        ArgumentNullException.ThrowIfNull(world);
        submit = default;
        if (!_enchantMode)
        {
            return false;
        }

        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        int slot = this.ResolveTargetSlot(world);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        ItemSlot target = slot >= 0 && slot < slots.Length ? slots[slot] : ItemSlot.Empty;
        if (!this.Enchanting.HandleClick(mousePos, ox, oy, world, in target, out bool send))
        {
            return false;
        }

        if (send && slot >= 0)
        {
            submit = new EnchantRequest(
                (ushort)slot,
                this.Enchanting.Action,
                (ushort)this.Enchanting.ResolveScroll(world.Items.Rules),
                (byte)Math.Max(0, this.Enchanting.SelectedLine));
        }

        return true;
    }

    /// <summary>
    /// Returns the protection scroll the player picked for the selected item, or <c>0</c> when none is picked, none is
    /// owned, or it cannot apply at this level (the server re-checks all of it).
    /// </summary>
    public ushort ResolveProtection(IWorldInventoryView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        int target = this.ResolveTargetSlot(world);
        ItemSlot item = target >= 0 && target < slots.Length ? slots[target] : ItemSlot.Empty;
        EnhancementTable table = world.Items.Rules.Enhancement;
        if (_protectionChoice < 0 || _protectionChoice >= table.Protections.Length ||
            !ItemEnhancementPolicy.TryGetStep(world.Items.Rules, in item, out EnhancementStep? step))
        {
            return 0;
        }

        EnhancementProtection scroll = table.Protections[_protectionChoice];
        return scroll.AppliesTo(step) && CountItemInSpan(slots, scroll.ItemId) > 0 ? (ushort)scroll.ItemId : (ushort)0;
    }

    public void Scroll(int delta) => _scrollOffset = Math.Max(0, _scrollOffset + delta);

    public bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        return mousePos.X >= ox && mousePos.X <= ox + ForgeAnvilLayout.PanelW && mousePos.Y >= oy && mousePos.Y <= oy + ForgeAnvilLayout.PanelH;
    }

    public bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        return ForgeAnvilLayout.GetCloseButtonRect(ox, oy).Contains(mousePos);
    }

    public bool TryHitTestForgeButton(Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        return !_enchantMode && ForgeAnvilLayout.GetForgeButtonRect(ox, oy).Contains(mousePos);
    }

    public bool TrySelectGearAt(Vector2 mousePos, IWorldInventoryView world, int viewportWidth, int viewportHeight)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        for (int tab = 0; tab < 2; tab++)
        {
            if (ForgeAnvilLayout.GetTabRect(ox, oy, tab).Contains(mousePos))
            {
                this.EnchantMode = tab == 1;
                return true;
            }
        }

        if (ForgeAnvilLayout.GetScrollUpRect(ox, oy).Contains(mousePos))
        {
            this.Scroll(-1);
            return true;
        }

        if (ForgeAnvilLayout.GetScrollDownRect(ox, oy).Contains(mousePos))
        {
            this.Scroll(1);
            return true;
        }

        int protections = _enchantMode ? -1 : world.Items.Rules.Enhancement.Protections.Length;
        for (int i = -1; i < protections; i++)
        {
            if (ForgeAnvilLayout.GetProtectionRect(ox, oy, i, protections).Contains(mousePos))
            {
                _protectionChoice = i;
                return true;
            }
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        this.CollectEligibleSlots(world.Items.Rules, slots);
        this.ClampScrollOffset();

        for (int i = 0; i < ForgeAnvilLayout.MaxVisibleGearRows && (_scrollOffset + i) < _eligibleScratch.Count; i++)
        {
            RectangleF row = ForgeAnvilLayout.GetGearRowRect(ox, oy, i);
            if (row.Contains(mousePos))
            {
                _selectedSlot = _eligibleScratch[_scrollOffset + i];
                return true;
            }
        }

        return false;
    }

    public int ResolveTargetSlot(IWorldInventoryView world)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        this.CollectEligibleSlots(world.Items.Rules, slots);

        if (_selectedSlot >= 0 && _eligibleScratch.Contains((ushort)_selectedSlot))
        {
            return _selectedSlot;
        }

        if (_eligibleScratch.Count > 0)
        {
            _selectedSlot = _eligibleScratch[0];
            if (this.Vfx.IsPreview)
            {
                // Screenshot previews frame the most enhanced item, where every outcome is possible.
                for (int i = 1; i < _eligibleScratch.Count; i++)
                {
                    if (slots[_eligibleScratch[i]].UpgradeLevel > slots[_selectedSlot].UpgradeLevel)
                    {
                        _selectedSlot = _eligibleScratch[i];
                    }
                }
            }

            return _selectedSlot;
        }

        return -1;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        this.CollectEligibleSlots(inventory.Items.Rules, slots);
        this.ClampScrollOffset();

        ColorRgba frameCol = economy.ForgeFeedbackTimer > 0f
            ? (economy.LastForgeSucceeded ? UiPalette.ConfirmBorder : UiPalette.DangerBorder)
            : UiPalette.BorderOuter;
        skin.DrawWindow(spriteBatch, new RectangleF(ox, oy, ForgeAnvilLayout.PanelW, ForgeAnvilLayout.PanelH), frameCol, bodyAlpha: 246);
        skin.DrawCard(spriteBatch, ForgeAnvilLayout.GetListCardRect(ox, oy), UiPalette.BorderSubtle, bodyAlpha: 236);
        skin.DrawCard(spriteBatch, ForgeAnvilLayout.GetDetailCardRect(ox, oy), UiPalette.BorderSubtle, bodyAlpha: 236);

        RectangleF closeBtn = ForgeAnvilLayout.GetCloseButtonRect(ox, oy);
        bool hoverClose = mouseScreenPos.HasValue && closeBtn.Contains(mouseScreenPos.Value);
        skin.DrawButton(spriteBatch, in closeBtn, hoverClose ? UiPalette.DangerHoverFill : UiPalette.DangerFill, UiPalette.DangerBorder);

        if (_eligibleScratch.Count > ForgeAnvilLayout.MaxVisibleGearRows)
        {
            RectangleF upBtn = ForgeAnvilLayout.GetScrollUpRect(ox, oy);
            RectangleF dnBtn = ForgeAnvilLayout.GetScrollDownRect(ox, oy);
            skin.DrawButton(spriteBatch, in upBtn, UiPalette.CardFill, UiPalette.BorderSubtle);
            skin.DrawButton(spriteBatch, in dnBtn, UiPalette.CardFill, UiPalette.BorderSubtle);
        }

        int activeSlot = this.ResolveTargetSlot(inventory);
        for (int i = 0; i < ForgeAnvilLayout.MaxVisibleGearRows && (_scrollOffset + i) < _eligibleScratch.Count; i++)
        {
            ushort sIdx = _eligibleScratch[_scrollOffset + i];
            bool sel = sIdx == activeSlot;
            RectangleF row = ForgeAnvilLayout.GetGearRowRect(ox, oy, i);
            skin.DrawSlot(
                spriteBatch,
                in row,
                sel ? UiPalette.SlotSelectedFill : UiPalette.SlotFill,
                sel ? UiPalette.BorderActive : UiPalette.BorderSubtle);
        }

        for (int tab = 0; tab < 2; tab++)
        {
            RectangleF tabRect = ForgeAnvilLayout.GetTabRect(ox, oy, tab);
            bool on = tab == 1 == _enchantMode;
            skin.DrawButton(
                spriteBatch,
                in tabRect,
                on ? (tab == 1 ? EnchantGlint.Wash : UiPalette.AccentFill) : UiPalette.SlotFill,
                on ? (tab == 1 ? EnchantGlint.Violet : UiPalette.BorderActive) : UiPalette.BorderSubtle);
        }

        if (_enchantMode)
        {
            ItemSlot enchantTarget = activeSlot >= 0 && activeSlot < slots.Length ? slots[activeSlot] : ItemSlot.Empty;
            this.Enchanting.DrawSkin(spriteBatch, skin, inventory, economy, in enchantTarget, ox, oy, mouseScreenPos);
            return;
        }

        RectangleF anvilBox = ForgeAnvilLayout.GetStageRect(ox, oy);
        skin.DrawSlot(spriteBatch, in anvilBox, UiPalette.SlotFill, UiPalette.BorderOuter);

        ItemSlot target = activeSlot >= 0 && activeSlot < slots.Length ? slots[activeSlot] : ItemSlot.Empty;
        _ = ItemEnhancementPolicy.TryGetStep(inventory.Items.Rules, in target, out EnhancementStep? step);
        bool canForge = !this.Vfx.IsActive &&
            step is not null &&
            HasMaterials(slots, step) &&
            economy.LocalPlayerGold >= step.Gold &&
            economy.IsNearForgeStation();

        if (step is not null && step.IsRisky)
        {
            EnhancementTable table = inventory.Items.Rules.Enhancement;
            for (int i = -1; i < table.Protections.Length; i++)
            {
                RectangleF btn = ForgeAnvilLayout.GetProtectionRect(ox, oy, i, table.Protections.Length);
                bool usable = i < 0 || (table.Protections[i].AppliesTo(step) && CountItemInSpan(slots, table.Protections[i].ItemId) > 0);
                bool picked = i == _protectionChoice || (i < 0 && _protectionChoice < 0);
                skin.DrawButton(
                    spriteBatch,
                    in btn,
                    picked ? UiPalette.SlotSelectedFill : UiPalette.SlotFill,
                    picked && usable ? UiPalette.BorderActive : UiPalette.BorderSubtle);
            }
        }

        RectangleF forgeBtn = ForgeAnvilLayout.GetForgeButtonRect(ox, oy);
        bool hoverForge = mouseScreenPos.HasValue && forgeBtn.Contains(mouseScreenPos.Value);
        skin.DrawButton(
            spriteBatch,
            in forgeBtn,
            canForge ? (hoverForge ? UiPalette.AccentHoverFill : UiPalette.AccentFill) : UiPalette.SlotFill,
            canForge ? UiPalette.BorderActive : UiPalette.BorderSubtle);
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView world,
        IVectorArtLibrary? art,
        int viewportWidth,
        int viewportHeight,
        float animTime = 0f,
        GraphicsQuality quality = GraphicsQuality.Medium)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        UiGlyphs.DrawClose(batch, ForgeAnvilLayout.GetCloseButtonRect(ox, oy), UiPalette.TextPrimary);
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        this.CollectEligibleSlots(world.Items.Rules, slots);
        this.ClampScrollOffset();

        for (int i = 0; i < ForgeAnvilLayout.MaxVisibleGearRows && (_scrollOffset + i) < _eligibleScratch.Count; i++)
        {
            ushort sIdx = _eligibleScratch[_scrollOffset + i];
            if (art is not null && art.TryGetItem(slots[sIdx].ItemId, out CompiledItemVectorArt? gearArt))
            {
                EnchantGlow rowGlow = world.Items.Rules.Enchantments.GetGlow(slots[sIdx].Enchantments);
                GearIcon.Draw(batch, gearArt, ForgeAnvilLayout.GetGearIconCenter(ox, oy, i), 28f, ItemEnhancementPolicy.GetUpgradeLevel(in slots[sIdx]), rowGlow, animTime, quality);
            }
        }

        int activeSlot = this.ResolveTargetSlot(world);
        ItemSlot target = activeSlot >= 0 && activeSlot < slots.Length ? slots[activeSlot] : ItemSlot.Empty;
        if (_enchantMode)
        {
            this.Enchanting.DrawGeometry(batch, world, art, in target, ox, oy, quality);
            return;
        }

        RectangleF stage = ForgeAnvilLayout.GetStageRect(ox, oy);
        Vector2 itemCenter = new(stage.X + (stage.Width * 0.5f), stage.Y + 40f);
        if (!this.Vfx.IsActive && !target.IsEmpty)
        {
            _lastTargetItemId = target.ItemId;
        }

        uint shownItem = this.Vfx.IsActive && _lastTargetItemId != 0U ? _lastTargetItemId : target.ItemId;
        CompiledItemVectorArt? targetArt = null;
        _ = shownItem != 0U && art is not null && art.TryGetItem(shownItem, out targetArt);
        if (art is not null &&
            art.TryGetStructure((byte)StructureKind.ForgeAnvil, out CompiledStructureArt? anvilArt) &&
            anvilArt.Shapes.Length > 0)
        {
            float scale = 64f / 32f;
            Vector2 center = new(itemCenter.X, stage.Bottom - 24f);
            Vector2 origin = center - new Vector2(16f * scale, 16f * scale);
            BonePose pose = BonePose.Identity;
            CompiledVectorShape[] shapes = anvilArt.Shapes;
            for (int s = 0; s < shapes.Length; s++)
            {
                VectorRigRenderer.DrawShapeAt(batch, in shapes[s], in pose, origin, scale, scale, hitFlash: 0f, alpha: 255);
            }
        }

        this.Vfx.DrawBehind(batch, itemCenter, stage);
        if (targetArt is not null && !this.Vfx.HidesItem)
        {
            EnchantGlow targetGlow = world.Items.Rules.Enchantments.GetGlow(target.Enchantments);
            GearIcon.Draw(batch, targetArt, itemCenter + this.Vfx.GetItemOffset(), 40f, ItemEnhancementPolicy.GetUpgradeLevel(in target), targetGlow, animTime, quality);
        }

        this.Vfx.DrawFront(batch, itemCenter, targetArt?.AccentColor ?? UiPalette.TextMuted);

        if (ItemEnhancementPolicy.TryGetStep(world.Items.Rules, in target, out EnhancementStep? step))
        {
            ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
            for (int i = 0; i < materials.Length && i < ForgeAnvilLayout.MaxMaterialRows; i++)
            {
                if (art is not null && art.TryGetItem(materials[i].ItemId, out CompiledItemVectorArt? matArt))
                {
                    VectorRigRenderer.DrawItemIcon(batch, matArt, new Vector2(ox + ForgeAnvilLayout.ColumnX + 14f, oy + ForgeAnvilLayout.MaterialRowY + 8f + (i * ForgeAnvilLayout.MaterialRowH)), 18f);
                }
            }

            ForgeOutcomeStyle.DrawOutcomeBar(batch, ForgeAnvilLayout.GetOutcomeBarRect(ox, oy), step);

            if (step.IsRisky && art is not null)
            {
                EnhancementTable table = world.Items.Rules.Enhancement;
                for (int i = 0; i < table.Protections.Length; i++)
                {
                    RectangleF btn = ForgeAnvilLayout.GetProtectionRect(ox, oy, i, table.Protections.Length);
                    if (art.TryGetItem(table.Protections[i].ItemId, out CompiledItemVectorArt? scrollArt))
                    {
                        VectorRigRenderer.DrawItemIcon(batch, scrollArt, new Vector2(btn.X + (btn.Width * 0.5f) - 18f, btn.Y + (btn.Height * 0.5f)), 18f);
                    }
                }
            }
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView inventory,
        IWorldEconomyView economy,
        int viewportWidth,
        int viewportHeight)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(viewportWidth, viewportHeight);
        ColorRgba black = UiPalette.TextOutline;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        this.CollectEligibleSlots(inventory.Items.Rules, slots);

        this.DrawHeaderText(spriteBatch, font, economy, ox, oy, black);
        this.DrawGearListText(spriteBatch, font, inventory, slots, ox, oy, black);

        int activeSlot = this.ResolveTargetSlot(inventory);
        ItemSlot target = activeSlot >= 0 && activeSlot < slots.Length ? slots[activeSlot] : ItemSlot.Empty;
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("enchanting.tab.enhance"), ForgeAnvilLayout.GetTabRect(ox, oy, 0), _enchantMode ? UiPalette.TextMuted : UiPalette.TextWarm, black, 1f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("enchanting.tab.enchant"), ForgeAnvilLayout.GetTabRect(ox, oy, 1), _enchantMode ? EnchantGlint.Lavender : UiPalette.TextMuted, black, 1f);
        if (_enchantMode)
        {
            this.Enchanting.DrawText(spriteBatch, font, inventory, economy, in target, ox, oy);
            return;
        }

        spriteBatch.DrawOutlinedString(font, GameText.Get("forge.enhance"), new Vector2(ox + ForgeAnvilLayout.ColumnX, oy + ForgeAnvilLayout.HeadingY), UiPalette.TextWarm, black, 1, 1f);
        this.DrawOutcomeText(spriteBatch, font, inventory, economy, slots, ox, oy, black);
        this.DrawTargetText(spriteBatch, font, inventory, economy, slots, in target, ox, oy, black);
    }

    // Title, station state, close button, gear count and scroll arrows.
    private void DrawHeaderText(SpriteBatch spriteBatch, BitmapFont font, IWorldEconomyView world, float ox, float oy, ColorRgba black)
    {
        spriteBatch.DrawOutlinedString(font, GameText.Get("forge.title"), new Vector2(ox + 18f, oy + 13f), UiPalette.TextWarm, black, 1, 1f);
        bool stationNear = world.IsNearForgeStation();
        string station = GameText.Get(stationNear ? "forge.station_active" : "forge.station_missing");
        float stationW = font.MeasureString(station, TextLayoutOptions.Default, 1f).Width;
        spriteBatch.DrawOutlinedString(
            font,
            station,
            new Vector2(ForgeAnvilLayout.GetCloseButtonRect(ox, oy).X - 12f - stationW, oy + 14f),
            stationNear ? UiPalette.ConfirmBorder : UiPalette.DangerBorder,
            black,
            1,
            1f);

        spriteBatch.DrawOutlinedString(font, _gearCountText.Format("forge.gear_count", new TextArg("count", _eligibleScratch.Count)), new Vector2(ox + 26f, oy + ForgeAnvilLayout.HeadingY), UiPalette.TextMuted, black, 1, 1f);
        if (_eligibleScratch.Count > ForgeAnvilLayout.MaxVisibleGearRows)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "^", ForgeAnvilLayout.GetScrollUpRect(ox, oy), UiPalette.TextPrimary, black, 1f);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, "v", ForgeAnvilLayout.GetScrollDownRect(ox, oy), UiPalette.TextPrimary, black, 1f);
        }
    }

    // One row per eligible item in the scrolled gear list: name, +N badge and where it sits.
    private void DrawGearListText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView world, ReadOnlySpan<ItemSlot> slots, float ox, float oy, ColorRgba black)
    {
        this.ClampScrollOffset();
        for (int i = 0; i < ForgeAnvilLayout.MaxVisibleGearRows && (_scrollOffset + i) < _eligibleScratch.Count; i++)
        {
            ushort sIdx = _eligibleScratch[_scrollOffset + i];
            ItemSlot item = slots[sIdx];
            byte upg = ItemEnhancementPolicy.GetUpgradeLevel(in item);
            RectangleF row = ForgeAnvilLayout.GetGearRowRect(ox, oy, i);
            float ry = row.Y + 6f;
            string tag = sIdx >= PlayerInventoryLayout.BagLimit
                ? GameText.Get("forge.tag.equipped")
                : (sIdx < 9 ? _slotTags[i].Format("forge.tag.slot", new TextArg("slot", sIdx + 1)) : GameText.Get("forge.tag.bag"));
            string name = world.Items.GetDisplayName(item.ItemId);
            string rowLabel = upg > 0 ? _gearRowLabels[i].Get((name, upg), static k => $"{k.Name} +{k.Level}") : name;
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, rowLabel, new Vector2(row.X + 46f, ry), 190f, UiPalette.TextPrimary, black, 1f);
            float tagX = row.X + 46f;
            if (upg > 0)
            {
                string badge = EnhancementTierStyles.Badge(upg);
                spriteBatch.DrawOutlinedString(font, badge, new Vector2(row.X + 24f, ry + 18f), EnhancementTierStyles.Get(upg).Accent, black, 1, 1f);
                tagX = MathF.Max(tagX, row.X + 24f + font.MeasureString(badge, TextLayoutOptions.Default).Width + UiMetrics.Space1);
            }

            spriteBatch.DrawOutlinedString(font, tag, new Vector2(tagX, ry + 20f), UiPalette.TextMuted, black, 1, 1f);
        }
    }

    // The caption of the outcome being played or just received.
    private void DrawOutcomeText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, IWorldEconomyView economy, ReadOnlySpan<ItemSlot> slots, float ox, float oy, ColorRgba black)
    {
        EnhancementOutcome shown = this.Vfx.PlayingOutcome != EnhancementOutcome.None
            ? this.Vfx.PlayingOutcome
            : (economy.ForgeFeedbackTimer > 0f && !this.Vfx.IsActive ? economy.LastForgeOutcome : EnhancementOutcome.None);
        if (shown != EnhancementOutcome.None)
        {
            byte shownLevel = economy.LastForgeNewLevel;
            if (this.Vfx.IsPreview)
            {
                // A preview has no server result: label it with the level the selected item would reach.
                int targetSlot = this.ResolveTargetSlot(inventory);
                byte level = targetSlot >= 0 ? ItemEnhancementPolicy.GetUpgradeLevel(in slots[targetSlot]) : (byte)0;
                shownLevel = shown switch
                {
                    EnhancementOutcome.Success => (byte)(level + 1),
                    EnhancementOutcome.Downgrade => (byte)Math.Max(0, level - 1),
                    EnhancementOutcome.NoChange or EnhancementOutcome.Destroyed or EnhancementOutcome.None => level,
                    _ => level,
                };
            }

            spriteBatch.DrawOutlinedString(
                font,
                ForgeOutcomeStyle.DescribeOutcome(shown, shownLevel),
                new Vector2(ox + ForgeAnvilLayout.InfoX, oy + ForgeAnvilLayout.HeadingY),
                ForgeOutcomeStyle.OutcomeTextColor(shown),
                black,
                1,
                1f);
        }
    }

    // The selected item: level change, risk, materials, fee, chances, protection picker and the forge button.
    private void DrawTargetText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, IWorldEconomyView economy, ReadOnlySpan<ItemSlot> slots, in ItemSlot target, float ox, float oy, ColorRgba black)
    {
        if (target.IsEmpty)
        {
            spriteBatch.DrawOutlinedString(font, GameText.Get("forge.no_gear"), new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 106f), UiPalette.TextMuted, black, 1, 1f);
            return;
        }

        byte curLv = ItemEnhancementPolicy.GetUpgradeLevel(in target);
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            _targetTitle.Get((inventory.Items.GetDisplayName(target.ItemId), curLv), static k => $"{k.Name} (+{k.Level})"),
            new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 86f),
            210f,
            UiPalette.TextPrimary,
            black,
            1.25f);

        if (ItemEnhancementPolicy.TryGetStep(inventory.Items.Rules, in target, out EnhancementStep? step))
        {
            float multNow = ItemEnhancementPolicy.GetStatMultiplier(inventory.Items.Rules, curLv);
            float multNext = ItemEnhancementPolicy.GetStatMultiplier(inventory.Items.Rules, (byte)(curLv + 1));
            spriteBatch.DrawOutlinedString(
                font,
                _targetStep.Get((curLv, (int)(multNow * 100), (int)(multNext * 100)), static k => $"+{k.Level} -> +{k.Level + 1}  ({k.Now}% -> {k.Next}%)"),
                new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 116f),
                UiPalette.TextMuted,
                black,
                1,
                1f);

            string risk = GameText.Get(step.DestroyPermille > 0 ? "forge.risk.break"
                : step.DowngradePermille > 0 ? "forge.risk.drop"
                : "forge.risk.safe");
            DrawWrapped(
                spriteBatch,
                font,
                risk,
                new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 140f),
                ForgeAnvilLayout.InfoWidth,
                step.DestroyPermille > 0 ? ForgeOutcomeStyle.Destroy : (step.DowngradePermille > 0 ? ForgeOutcomeStyle.Downgrade : ForgeOutcomeStyle.Success),
                black);

            spriteBatch.DrawOutlinedString(font, GameText.Get("forge.materials"), new Vector2(ox + ForgeAnvilLayout.ColumnX, oy + ForgeAnvilLayout.MaterialRowY - 22f), UiPalette.TextWarm, black, 1, 1f);
            ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
            for (int i = 0; i < materials.Length && i < ForgeAnvilLayout.MaxMaterialRows; i++)
            {
                int have = CountItemInSpan(slots, materials[i].ItemId);
                spriteBatch.DrawOutlinedString(
                    font,
                    _materialLabels[i].Get((inventory.Items.GetDisplayName(materials[i].ItemId), have, materials[i].Quantity), static k => $"{k.Name}: {k.Have}/{k.Need}"),
                    new Vector2(ox + ForgeAnvilLayout.ColumnX + 34f, oy + ForgeAnvilLayout.MaterialRowY + (i * ForgeAnvilLayout.MaterialRowH)),
                    have >= materials[i].Quantity ? UiPalette.ConfirmBorder : UiPalette.DangerBorder,
                    black,
                    1,
                    1f);
            }

            long fee = step.Gold;
            spriteBatch.DrawOutlinedString(
                font,
                _feeText.Format("forge.fee", new TextArg("gold", fee)),
                new Vector2(ox + ForgeAnvilLayout.ColumnX, oy + ForgeAnvilLayout.OutcomeBarY - 24f),
                economy.LocalPlayerGold >= fee ? UiPalette.TextWarm : UiPalette.DangerBorder,
                black,
                1,
                1f);

            ForgeOutcomeStyle.DrawChance(spriteBatch, font, GameText.Get("forge.chance.success"), step.SuccessPermille, new Vector2(ox + ForgeAnvilLayout.ColumnX, oy + ForgeAnvilLayout.OutcomeBarY + 18f), ForgeOutcomeStyle.Success);
            ForgeOutcomeStyle.DrawChance(spriteBatch, font, GameText.Get("forge.chance.no_change"), step.NoChangePermille, new Vector2(ox + ForgeAnvilLayout.ChanceColumnX, oy + ForgeAnvilLayout.OutcomeBarY + 18f), ForgeOutcomeStyle.NoChange);
            ForgeOutcomeStyle.DrawChance(spriteBatch, font, GameText.Get("forge.chance.downgrade"), step.DowngradePermille, new Vector2(ox + ForgeAnvilLayout.ColumnX, oy + ForgeAnvilLayout.OutcomeBarY + 38f), ForgeOutcomeStyle.Downgrade);
            ForgeOutcomeStyle.DrawChance(spriteBatch, font, GameText.Get("forge.chance.destroy"), step.DestroyPermille, new Vector2(ox + ForgeAnvilLayout.ChanceColumnX, oy + ForgeAnvilLayout.OutcomeBarY + 38f), ForgeOutcomeStyle.Destroy);

            this.DrawProtectionChoicesText(spriteBatch, font, inventory, slots, step, ox, oy, black);

            string action = this.Vfx.IsActive && this.Vfx.PlayingOutcome == EnhancementOutcome.None
                ? GameText.Get("forge.forging")
                : _forgeBtnText.Format("forge.button", new TextArg("level", curLv + 1));
            NineSliceUiSkin.DrawCenteredText(spriteBatch, font, action, ForgeAnvilLayout.GetForgeButtonRect(ox, oy), UiPalette.TextPrimary, black, 1f);
        }
        else
        {
            spriteBatch.DrawOutlinedString(font, _maxLevelText.Format("forge.max_level", new TextArg("level", inventory.Items.Rules.Enhancement.MaxLevel)), new Vector2(ox + ForgeAnvilLayout.InfoX, oy + 116f), UiPalette.TextWarm, black, 1, 1f);
        }
    }

    // The "no scroll" choice plus one button per protection scroll, each with the count carried.
    private void DrawProtectionChoicesText(SpriteBatch spriteBatch, BitmapFont font, IWorldInventoryView inventory, ReadOnlySpan<ItemSlot> slots, EnhancementStep step, float ox, float oy, ColorRgba black)
    {
        if (step.IsRisky)
        {
            EnhancementTable table = inventory.Items.Rules.Enhancement;
            for (int i = -1; i < table.Protections.Length; i++)
            {
                RectangleF btn = ForgeAnvilLayout.GetProtectionRect(ox, oy, i, table.Protections.Length);
                int protCount = i < 0 ? 0 : CountItemInSpan(slots, table.Protections[i].ItemId);
                string label = i < 0
                    ? GameText.Get("forge.scroll.none")
                    : (i < _scrollChoices.Length
                        ? _scrollChoices[i].Format("forge.scroll.choice", new TextArg("count", protCount))
                        : GameText.Format("forge.scroll.choice", new TextArg("count", protCount)));
                bool usable = i < 0 || (table.Protections[i].AppliesTo(step) && protCount > 0);
                RectangleF textRect = i < 0 ? btn : new RectangleF(btn.X + 16f, btn.Y, btn.Width - 16f, btn.Height);

                // A label wider than its button (Vietnamese "Không dùng cuộn") shrinks down to MinLabelScale before it is cut.
                float scale = LabelScale(font.MeasureString(label, TextLayoutOptions.Default, 1f).Width, textRect.Width - 8f);
                NineSliceUiSkin.DrawCenteredTruncatedText(
                    spriteBatch,
                    font,
                    label,
                    in textRect,
                    textRect.Width - 8f,
                    usable ? UiPalette.TextPrimary : UiPalette.TextMuted,
                    black,
                    scale);
            }
        }
    }

    /// <summary>Gets the scale a protection button label is drawn at: 1, or smaller (not under <see cref="MinLabelScale"/>) so it fits <paramref name="available"/>.</summary>
    internal static float LabelScale(float labelWidth, float available) =>
        labelWidth > 0f ? Math.Clamp(available / labelWidth, MinLabelScale, 1f) : 1f;

    /// <summary>Gets where <paramref name="text"/> breaks onto a second line: the last space whose prefix fits <paramref name="width"/>, or the whole length when it fits or no space does.</summary>
    internal static int WrapPoint(BitmapFont font, string text, float width)
    {
        if (font.MeasureString(text, TextLayoutOptions.Default, 1f).Width <= width)
        {
            return text.Length;
        }

        for (int i = text.LastIndexOf(' '); i > 0; i = text.LastIndexOf(' ', i - 1))
        {
            if (font.MeasureString(text.AsSpan(0, i), TextLayoutOptions.Default, 1f).Width <= width)
            {
                return i;
            }
        }

        return text.Length;
    }

    /// <summary>Draws <paramref name="text"/> on one line, or two at <see cref="WrapPoint"/>; slices spans, so a steady frame does not allocate.</summary>
    private static void DrawWrapped(SpriteBatch spriteBatch, BitmapFont font, string text, Vector2 position, float width, ColorRgba color, ColorRgba outline)
    {
        int split = WrapPoint(font, text, width);
        spriteBatch.DrawOutlinedString(font, text.AsSpan(0, split), position, color, outline, 1, 1f);
        if (split < text.Length)
        {
            spriteBatch.DrawOutlinedString(font, text.AsSpan(split + 1), position + new Vector2(0f, MathF.Ceiling(font.LineHeight)), color, outline, 1, 1f);
        }
    }

    private static bool HasMaterials(ReadOnlySpan<ItemSlot> slots, EnhancementStep step)
    {
        ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
        for (int i = 0; i < materials.Length; i++)
        {
            if (CountItemInSpan(slots, materials[i].ItemId) < materials[i].Quantity)
            {
                return false;
            }
        }

        return true;
    }

    private void CollectEligibleSlots(ItemRules rules, ReadOnlySpan<ItemSlot> slots)
    {
        _eligibleScratch.Clear();
        // Order: Equipped Armor (36..39; accessories 40..41 too when enchanting), Hotbar (0..8), Backpack (9..35)
        int lastEquip = _enchantMode ? PlayerInventoryLayout.Accessory2Slot : PlayerInventoryLayout.FeetSlot;
        for (int s = PlayerInventoryLayout.HeadSlot; s <= lastEquip && s < slots.Length; s++)
        {
            if (this.IsEligibleGear(rules, in slots[s]))
            {
                _eligibleScratch.Add((ushort)s);
            }
        }

        for (int s = 0; s < PlayerInventoryLayout.BagLimit && s < slots.Length; s++)
        {
            if (this.IsEligibleGear(rules, in slots[s]))
            {
                _eligibleScratch.Add((ushort)s);
            }
        }
    }

    private bool IsEligibleGear(ItemRules rules, in ItemSlot slot) =>
        !slot.IsEmpty && (_enchantMode
            ? rules.Items.TryGet(slot.ItemId, out ItemArchetype? item) && EnchantmentCatalog.GetTargetKind(item) != EnchantTargets.None
            : ItemEnhancementPolicy.IsEnhanceable(rules, slot.ItemId));

    private static int CountItemInSpan(ReadOnlySpan<ItemSlot> slots, uint itemId)
    {
        if (itemId == 0U)
        {
            return 0;
        }

        int total = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].ItemId == itemId)
            {
                total += slots[i].Quantity;
            }
        }

        return total;
    }

    private void ClampScrollOffset()
    {
        int maxScroll = Math.Max(0, _eligibleScratch.Count - ForgeAnvilLayout.MaxVisibleGearRows);
        if (_scrollOffset > maxScroll)
        {
            _scrollOffset = maxScroll;
        }
    }

}
