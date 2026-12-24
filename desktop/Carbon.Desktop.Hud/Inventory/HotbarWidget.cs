// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Items.Enhancement;
using Carbon.Desktop.Hud.Vitals;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Build;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// Centered 9-slot (<c>1..9</c>) hotbar on the HUD plate and the composed vitals strip
/// (<see cref="VitalsClusterWidget"/>), delegating slot hover tooltips to <see cref="HotbarItemTooltip"/> and the slots'
/// answers to <see cref="SlotReactions"/>.
/// </summary>
internal sealed class HotbarWidget
{
    private const int SlotCount = SlotReactions.HotbarSlots;
    internal const float SlotSize = 54f;

    /// <summary>Item icon size in a hotbar slot: icons cover at least 65% of the slot edge.</summary>
    internal const float IconSize = 42f;

    /// <summary>Icon centre height as a share of the slot edge.</summary>
    internal const float IconCenterShare = 0.44f;

    /// <summary>Height of the wear (durability) bar near the slot's foot.</summary>
    internal const float WearBarHeight = 2f;

    /// <summary>Under these shares of its durability an item's bar turns amber, then red.</summary>
    internal const float WornShare = 0.5f;

    internal const float BrokenShare = 0.15f;

    /// <summary>How far the selected slot stands above the others.</summary>
    internal const float SelectedLift = 5f;

    private const float WearBarInset = 8f;
    private const float WearBarAboveFoot = 5f;
    private const float RarityBarHeight = 3f;
    private const float Gap = 5f;
    private const float TotalWidth = (SlotCount * SlotSize) + ((SlotCount - 1) * Gap); // 526px
    private const float BottomMargin = 16f;
    private const float PlatePad = 7f;

    /// <summary>Inset of the slot's key number from the slot's top-left corner.</summary>
    private const float KeyInset = 5f;

    /// <summary>Rate of the selection ring's exponential slide toward the selected slot (per second).</summary>
    internal const float SelectionSlideRate = 22f;

    private static readonly ColorRgba s_emptyFill = new(255, 255, 255, 12);
    private static readonly ColorRgba s_emptyOutline = new(255, 255, 255, 32);
    private static readonly ColorRgba s_filledFill = new(255, 255, 255, 20);
    private static readonly ColorRgba s_emptyKey = new(176, 186, 202, 160);
    private static readonly ColorRgba s_pressRing = new(224, 202, 152);
    private static readonly ColorRgba s_gainText = new(168, 226, 186);
    private static readonly ColorRgba s_wearGood = new(96, 168, 128);
    private static readonly ColorRgba s_wearLow = new(190, 156, 98);
    private static readonly ColorRgba s_wearBroken = new(188, 76, 82);

    private readonly VitalsClusterWidget _vitals = new();
    private readonly SlotReactions _reactions;
    private readonly HotbarItemTooltip _tooltip = new();
    private float _selectionX = float.NaN;
    private float _lastAnimTime;
    private bool _reduceMotion;
    private bool _extras = true;

    public HotbarWidget(SlotReactions? reactions = null) => _reactions = reactions ?? new SlotReactions();

    /// <summary>Gets where slot <paramref name="index"/> is drawn; the selected one stands higher.</summary>
    internal static RectangleF SlotRect(int index, int selected, int viewportWidth, int viewportHeight)
    {
        float x = MathF.Floor((viewportWidth - TotalWidth) * 0.5f) + (index * (SlotSize + Gap));
        float y = viewportHeight - SlotSize - BottomMargin - (index == selected ? SelectedLift : 0f);
        return new RectangleF(x, y, SlotSize, SlotSize);
    }

    /// <summary>Gets the plate under the nine slots.</summary>
    internal static RectangleF PlateRect(int viewportWidth, int viewportHeight)
    {
        RectangleF first = SlotRect(0, -1, viewportWidth, viewportHeight);
        return new RectangleF(first.X - PlatePad, first.Y - PlatePad, TotalWidth + (PlatePad * 2f), SlotSize + (PlatePad * 2f));
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont captionFont,
        IWorldCombatView combat,
        IWorldInventoryView world,
        int viewportWidth,
        int viewportHeight,
        float animTime = 0f,
        bool hideHotbarSlots = false)
    {
        float startX = MathF.Floor((viewportWidth - TotalWidth) * 0.5f);
        _vitals.DrawSkin(spriteBatch, skin, captionFont, combat, startX, BarsTop(viewportHeight, hideHotbarSlots));
        this.Observe(world, animTime);
        if (hideHotbarSlots)
        {
            return;
        }

        RectangleF plate = PlateRect(viewportWidth, viewportHeight);
        HudPlate.Draw(spriteBatch, skin, in plate);
        for (int i = 0; i < SlotCount; i++)
        {
            RectangleF slot = SlotRect(i, world.SelectedHotbarSlot, viewportWidth, viewportHeight);
            if (world.GetInventorySlot(i).IsEmpty)
            {
                skin.DrawFill(spriteBatch, in slot, s_emptyFill);
                skin.DrawOutline(spriteBatch, in slot, s_emptyOutline);
            }
            else
            {
                skin.DrawFill(spriteBatch, in slot, s_filledFill);
            }
        }
    }

    public bool TryHitTestHotbar(Vector2 mousePos, int viewportWidth, int viewportHeight, out byte slotIndex)
    {
        slotIndex = 0;
        float hotbarY = viewportHeight - SlotSize - BottomMargin;
        if (mousePos.Y < hotbarY - SelectedLift || mousePos.Y > hotbarY + SlotSize)
        {
            return false;
        }

        for (int i = 0; i < SlotCount; i++)
        {
            float sx = SlotRect(i, -1, viewportWidth, viewportHeight).X;
            if (mousePos.X >= sx && mousePos.X <= sx + SlotSize)
            {
                slotIndex = (byte)i;
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets the durability bar of the slot whose top-left corner is (<paramref name="slotX"/>, <paramref name="slotY"/>).</summary>
    /// <param name="slotX">Slot left edge.</param>
    /// <param name="slotY">Slot top edge.</param>
    /// <returns>The bar rectangle, inside the slot and below the icon.</returns>
    internal static RectangleF DurabilityBarRect(float slotX, float slotY) => new(
        slotX + WearBarInset,
        slotY + SlotSize - WearBarAboveFoot - WearBarHeight,
        SlotSize - (2f * WearBarInset),
        WearBarHeight);

    /// <summary>Gets the colour of the wear bar at <paramref name="share"/> of full durability.</summary>
    internal static ColorRgba WearColor(float share) => share < BrokenShare ? s_wearBroken : share < WornShare ? s_wearLow : s_wearGood;

    public int DrawGeometry(
        GeometryBatch batch,
        IWorldCombatView combat,
        IWorldInventoryView inventory,
        IVectorArtLibrary? art,
        CombatFeedbackTracker? feedback,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime = 0f,
        bool hideHotbarSlots = false,
        GraphicsQuality quality = GraphicsQuality.Medium,
        bool reduceMotion = false,
        bool reduceFlashes = false,
        bool extras = true)
    {
        _reduceMotion = reduceMotion;
        _extras = extras;
        float startX = MathF.Floor((viewportWidth - TotalWidth) * 0.5f);
        float barsY = BarsTop(viewportHeight, hideHotbarSlots);

        _vitals.DrawGeometry(batch, combat, feedback, startX, barsY, animTime, reduceMotion, reduceFlashes);
        if (hideHotbarSlots)
        {
            return -1;
        }

        int hoveredSlot = -1;
        for (int i = 0; i < SlotCount; i++)
        {
            RectangleF slotRect = SlotRect(i, inventory.SelectedHotbarSlot, viewportWidth, viewportHeight);
            if (mouseScreenPos is { } mouse && slotRect.Contains(mouse))
            {
                hoveredSlot = i;
            }

            ItemSlot item = inventory.GetInventorySlot(i);
            if (!item.IsEmpty)
            {
                this.DrawItem(batch, inventory, art, in item, in slotRect, i, animTime, quality);
            }
        }

        this.DrawSelectionRing(batch, SlotRect(inventory.SelectedHotbarSlot, inventory.SelectedHotbarSlot, viewportWidth, viewportHeight), animTime);
        if (_extras)
        {
            this.DrawPressRings(batch, inventory.SelectedHotbarSlot, viewportWidth, viewportHeight);
        }

        if (hoveredSlot >= 0)
        {
            ItemSlot hItem = inventory.GetInventorySlot(hoveredSlot);
            if (!hItem.IsEmpty)
            {
                float slotX = SlotRect(hoveredSlot, -1, viewportWidth, viewportHeight).X;
                float tipTopY = HotbarItemTooltip.ComputeTopY(combat, viewportWidth, viewportHeight, barsY - 20f, slotX, SlotSize);
                float effMaxDur = inventory.Items.Rules.Items.TryGet(hItem.ItemId, out ItemArchetype? archetype) && archetype.MaxDurability > 0f
                    ? MathF.Max(1f, ItemEnhancementPolicy.GetEffectiveMaxDurability(inventory.Items.Rules, archetype, ItemEnhancementPolicy.GetUpgradeLevel(in hItem)))
                    : 0f;
                HotbarItemTooltip.DrawGeometry(batch, inventory, art, slotX, SlotSize, tipTopY, viewportWidth, in hItem, effMaxDur, animTime, quality);
            }
        }

        return hoveredSlot;
    }

    /// <summary>Moves <paramref name="current"/> toward <paramref name="target"/> with frame-rate independent exponential easing.</summary>
    /// <param name="current">Current position (<see cref="float.NaN"/> before the first frame snaps to the target).</param>
    /// <param name="target">Target position.</param>
    /// <param name="dt">Elapsed seconds.</param>
    /// <returns>The eased position, snapped once within half a unit.</returns>
    internal static float StepSelection(float current, float target, float dt)
    {
        if (float.IsNaN(current))
        {
            return target;
        }

        float next = current + ((target - current) * (1f - MathF.Exp(-SelectionSlideRate * Math.Clamp(dt, 0f, 0.1f))));
        return MathF.Abs(target - next) < 0.5f ? target : next;
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldCombatView combat,
        IWorldInventoryView inventory,
        int viewportWidth,
        int viewportHeight,
        int hoveredSlot,
        bool hideHotbarSlots = false)
    {
        BitmapFont uiFont = fonts.Ui;
        BitmapFont numericFont = fonts.Numeric;
        float startX = MathF.Floor((viewportWidth - TotalWidth) * 0.5f);
        float barsY = BarsTop(viewportHeight, hideHotbarSlots);
        ColorRgba black = UiPalette.TextOutline;

        _vitals.DrawText(spriteBatch, numericFont, fonts.NumericCaption, combat, startX, barsY);
        if (hideHotbarSlots)
        {
            return;
        }

        // Group draws by font role so SpriteBatch flushes NumericCaption once and Numeric once across all slots.
        for (int i = 0; i < SlotCount; i++)
        {
            RectangleF slot = SlotRect(i, inventory.SelectedHotbarSlot, viewportWidth, viewportHeight);
            ColorRgba color = i == inventory.SelectedHotbarSlot ? UiPalette.TextWarm
                : inventory.GetInventorySlot(i).IsEmpty ? s_emptyKey : UiPalette.KeyHintText;
            spriteBatch.DrawOutlinedString(fonts.NumericCaption, GameText.CompactKeyName(GameAction.Hotbar1 + i), new Vector2(slot.X + KeyInset, slot.Y + KeyInset), color, black, 1, 1f);
        }

        Span<char> qtyBuffer = stackalloc char[12];
        for (int i = 0; i < SlotCount; i++)
        {
            RectangleF slotRect = SlotRect(i, inventory.SelectedHotbarSlot, viewportWidth, viewportHeight);
            ItemSlot item = inventory.GetInventorySlot(i);
            EnhancementSlotOverlay.DrawBadgeText(spriteBatch, numericFont, in slotRect, ItemEnhancementPolicy.GetUpgradeLevel(in item), 1f, 0.8f, atFoot: true);

            if (!item.IsEmpty && item.Quantity > 1)
            {
                _ = item.Quantity.TryFormat(qtyBuffer, out int qtyLength, provider: CultureInfo.CurrentCulture);
                ReadOnlySpan<char> qty = qtyBuffer[..qtyLength];
                TextMeasureOutcome qSize = numericFont.MeasureString(qty, TextLayoutOptions.Default, 1f);
                spriteBatch.DrawOutlinedString(numericFont, qty, new Vector2(MathF.Floor(slotRect.Right - qSize.Width - 4f), slotRect.Bottom - 20f), UiPalette.TextPrimary, black, 1, 1f);
            }
        }

        for (int i = 0; _extras && i < SlotCount; i++)
        {
            if (_reactions.TryGain(i, _reduceMotion, out int amount, out float rise, out float alpha))
            {
                qtyBuffer[0] = '+';
                _ = amount.TryFormat(qtyBuffer[1..], out int length, provider: CultureInfo.CurrentCulture);
                ReadOnlySpan<char> label = qtyBuffer[..(length + 1)];
                RectangleF slot = SlotRect(i, inventory.SelectedHotbarSlot, viewportWidth, viewportHeight);
                float width = numericFont.MeasureString(label, TextLayoutOptions.Default, 1f).Width;
                Vector2 at = new(MathF.Floor(slot.X + ((slot.Width - width) * 0.5f)), MathF.Round(slot.Y - 4f - rise));
                spriteBatch.DrawOutlinedString(numericFont, label, at, s_gainText with { A = (byte)(255f * alpha) }, black with { A = (byte)(black.A * alpha) }, 1, 1f);
            }
        }

        if (hoveredSlot >= 0)
        {
            ItemSlot hItem = inventory.GetInventorySlot(hoveredSlot);
            if (!hItem.IsEmpty)
            {
                float slotX = SlotRect(hoveredSlot, -1, viewportWidth, viewportHeight).X;
                float tipTopY = HotbarItemTooltip.ComputeTopY(combat, viewportWidth, viewportHeight, barsY - 20f, slotX, SlotSize);
                byte upg = ItemEnhancementPolicy.GetUpgradeLevel(in hItem);
                float upgMult = ItemEnhancementPolicy.GetStatMultiplier(inventory.Items.Rules, upg);
                _tooltip.DrawText(spriteBatch, uiFont, inventory, slotX, SlotSize, tipTopY, viewportWidth, in hItem, upg, upgMult);
            }
        }
    }

    private static float BarsTop(int viewportHeight, bool hideHotbarSlots)
    {
        float xpY = hideHotbarSlots
            ? viewportHeight - BuildPaletteWidget.DockedTopFromBottom - 13f
            : viewportHeight - SlotSize - BottomMargin - 15f;
        return xpY - VitalsClusterWidget.RowHeight;
    }

    private void Observe(IWorldInventoryView world, float animTime)
    {
        _reactions.Step(animTime);
        Span<uint> ids = stackalloc uint[SlotCount];
        Span<int> counts = stackalloc int[SlotCount];
        for (int i = 0; i < SlotCount; i++)
        {
            ItemSlot item = world.GetInventorySlot(i);
            ids[i] = item.IsEmpty ? 0U : item.ItemId;
            counts[i] = item.IsEmpty ? 0 : item.Quantity;
        }

        _reactions.ObserveHotbar(ids, counts, world.SelectedHotbarSlot);
    }

    // The item over its slot, then the bars at the slot's foot: rarity, and wear once the item is worn.
    private void DrawItem(
        GeometryBatch batch,
        IWorldInventoryView inventory,
        IVectorArtLibrary? art,
        in ItemSlot item,
        in RectangleF slot,
        int index,
        float animTime,
        GraphicsQuality quality)
    {
        byte tierLevel = ItemEnhancementPolicy.GetUpgradeLevel(in item);
        if (art is not null && art.TryGetItem(item.ItemId, out CompiledItemVectorArt? itemArt))
        {
            Vector2 center = new(slot.X + (SlotSize * 0.5f), slot.Y + (SlotSize * IconCenterShare));
            ItemTierBackdrop.Draw(batch, itemArt, center, SlotSize);
            EnchantGlow glow = inventory.Items.Rules.Enchantments.GetGlow(item.Enchantments);
            GearIcon.Draw(batch, itemArt, center, IconSize * _reactions.IconScale(index, _reduceMotion), tierLevel, glow, animTime, quality);
        }

        ItemRarity rarity = ItemRarityColors.GetRarity(inventory.Items.Rules, item.ItemId);
        if (rarity != ItemRarity.Common)
        {
            batch.FillRectangle(new RectangleF(slot.X, slot.Bottom - RarityBarHeight, slot.Width, RarityBarHeight), ItemRarityColors.GetBorder(rarity));
        }

        EnhancementSlotOverlay.DrawFrame(batch, in slot, tierLevel, 0.8f, atFoot: true);

        if (inventory.Items.Rules.Items.TryGet(item.ItemId, out ItemArchetype? archetype) && archetype.MaxDurability > 0f)
        {
            float max = MathF.Max(1f, ItemEnhancementPolicy.GetEffectiveMaxDurability(inventory.Items.Rules, archetype, tierLevel));
            float share = Math.Clamp(item.Durability / max, 0f, 1f);
            if (share < 1f)
            {
                RectangleF bar = DurabilityBarRect(slot.X, slot.Y);
                batch.FillRectangle(new RectangleF(bar.X - 1f, bar.Y - 1f, bar.Width + 2f, bar.Height + 2f), UiPalette.BarRim);
                batch.FillRectangle(new RectangleF(bar.X, bar.Y, MathF.Max(1f, MathF.Round(bar.Width * share)), bar.Height), WearColor(share));
            }
        }
    }

    /// <summary>The 2-unit ember selection ring, sliding from the previous slot to the selected one.</summary>
    private void DrawSelectionRing(GeometryBatch batch, in RectangleF selected, float animTime)
    {
        _selectionX = _reduceMotion ? selected.X : StepSelection(_selectionX, selected.X, animTime - _lastAnimTime);
        _lastAnimTime = animTime;
        float x = MathF.Round(_selectionX);
        batch.DrawRectangle(new RectangleF(x - 1f, selected.Y - 1f, SlotSize + 2f, SlotSize + 2f), UiPalette.Ember, 2f);
    }

    private void DrawPressRings(GeometryBatch batch, int selected, int viewportWidth, int viewportHeight)
    {
        for (int i = 0; i < SlotCount; i++)
        {
            if (_reactions.TryPressRing(i, _reduceMotion, out float grow, out float alpha))
            {
                RectangleF slot = SlotRect(i, selected, viewportWidth, viewportHeight);
                RectangleF ring = new(slot.X - grow, slot.Y - grow, slot.Width + (grow * 2f), slot.Height + (grow * 2f));
                batch.DrawRectangle(ring, s_pressRing with { A = (byte)(255f * alpha) }, 2f);
            }
        }
    }
}
