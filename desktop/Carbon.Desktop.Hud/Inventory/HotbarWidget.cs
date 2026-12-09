// Copyright (c) 2026 PPN Systems. All rights reserved.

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
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Items.Enhancement;
using Carbon.Desktop.Hud.Vitals;
using Carbon.Desktop.Hud.Build;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// Centered 9-slot (<c>1..9</c>) hotbar and composed vitals strip (<see cref="VitalsClusterWidget"/>)
/// framed cleanly with <see cref="UiPalette"/>, delegating slot hover tooltips to <see cref="HotbarItemTooltip"/>.
/// </summary>
internal sealed class HotbarWidget
{
    private const int SlotCount = 9;
    internal const float SlotSize = 54f;

    /// <summary>Item icon size in a hotbar slot: icons cover at least 65% of the slot edge.</summary>
    internal const float IconSize = 42f;

    /// <summary>Icon centre height as a share of the slot edge.</summary>
    internal const float IconCenterShare = 0.46f;

    /// <summary>Thickness of the wear (durability) bar, which runs along the slot's bottom edge below the icon.</summary>
    internal const float WearBarHeight = 3f;

    private const float WearBarInset = 8f;
    private const float WearBarBottomMargin = 2f;

    private const float Gap = 5f;
    private const float TotalWidth = (SlotCount * SlotSize) + ((SlotCount - 1) * Gap); // 526px

    /// <summary>Inset of the slot's key number from the slot's top-left corner.</summary>
    private const float KeyInset = 5f;

    /// <summary>Rate of the selection ring's exponential slide toward the selected slot (per second).</summary>
    internal const float SelectionSlideRate = 22f;

    private readonly VitalsClusterWidget _vitals = new();
    private float _selectionX = float.NaN;
    private float _lastAnimTime;
    private readonly HotbarItemTooltip _tooltip = new();

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldInventoryView world,
        int viewportWidth,
        int viewportHeight,
        bool hideHotbarSlots = false)
    {
        if (hideHotbarSlots)
        {
            return;
        }

        float startX = MathF.Floor((viewportWidth - TotalWidth) * 0.5f);
        float hotbarY = viewportHeight - SlotSize - 16f;

        skin.DrawCard(
            spriteBatch,
            new RectangleF(startX - 7f, hotbarY - 7f, TotalWidth + 14f, SlotSize + 14f),
            UiPalette.BorderOuter,
            bodyAlpha: 238);

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        for (int i = 0; i < SlotCount; i++)
        {
            float sx = startX + (i * (SlotSize + Gap));
            bool active = i == world.SelectedHotbarSlot;
            float sy = active ? hotbarY - 3f : hotbarY;
            ItemSlot item = slots[i];
            bool aboutToBreak = !item.IsEmpty &&
                world.Items.Rules.Items.TryGet(item.ItemId, out ItemArchetype? borderDef) &&
                borderDef.MaxDurability > 0f &&
                DurabilityBarStyle.IsCritical(
                    world.Items.Rules.Repair,
                    item.Durability,
                    ItemEnhancementPolicy.GetEffectiveMaxDurability(world.Items.Rules, borderDef, ItemEnhancementPolicy.GetUpgradeLevel(in item)));
            ColorRgba border = active
                ? UiPalette.BorderActive
                : (aboutToBreak ? UiPalette.DangerBorder : UiPalette.BorderSubtle);
            skin.DrawSlot(
                spriteBatch,
                new RectangleF(sx, sy, SlotSize, SlotSize),
                active ? UiPalette.SlotSelectedFill : UiPalette.SlotFill,
                border);
        }
    }

    public bool TryHitTestHotbar(Vector2 mousePos, int viewportWidth, int viewportHeight, out byte slotIndex)
    {
        slotIndex = 0;
        float startX = MathF.Floor((viewportWidth - TotalWidth) * 0.5f);
        float hotbarY = viewportHeight - SlotSize - 16f;

        if (mousePos.Y < hotbarY - 4f || mousePos.Y > hotbarY + SlotSize)
        {
            return false;
        }

        for (int i = 0; i < SlotCount; i++)
        {
            float sx = startX + (i * (SlotSize + Gap));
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
        slotY + SlotSize - WearBarBottomMargin - WearBarHeight,
        SlotSize - (2f * WearBarInset),
        WearBarHeight);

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
        GraphicsQuality quality = GraphicsQuality.Medium)
    {
        float startX = MathF.Floor((viewportWidth - TotalWidth) * 0.5f);
        float hotbarY = viewportHeight - SlotSize - 16f;
        float xpY = hideHotbarSlots
            ? viewportHeight - BuildPaletteWidget.DockedTopFromBottom - 13f
            : hotbarY - 15f;
        float barsY = xpY - VitalsClusterWidget.RowHeight;

        VitalsClusterWidget.DrawGeometry(batch, combat, feedback, startX, TotalWidth, barsY, xpY);
        if (hideHotbarSlots)
        {
            return -1;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        int hoveredSlot = -1;

        for (int i = 0; i < SlotCount; i++)
        {
            float sx = startX + (i * (SlotSize + Gap));
            bool active = i == inventory.SelectedHotbarSlot;
            float sy = active ? hotbarY - 3f : hotbarY;
            if (mouseScreenPos.HasValue &&
                mouseScreenPos.Value.X >= sx && mouseScreenPos.Value.X <= sx + SlotSize &&
                mouseScreenPos.Value.Y >= sy && mouseScreenPos.Value.Y <= sy + SlotSize)
            {
                hoveredSlot = i;
            }

            ItemSlot item = slots[i];
            DrawSlotState(batch, sx, sy, active, item.IsEmpty);
            if (active)
            {
                this.DrawSelectionRing(batch, sx, sy, animTime);
            }

            if (!item.IsEmpty)
            {
                RectangleF slotRect = new(sx, sy, SlotSize, SlotSize);
                byte tierLevel = ItemEnhancementPolicy.GetUpgradeLevel(in item);
                CompiledItemVectorArt? itemArt = null;
                if (art is not null && art.TryGetItem(item.ItemId, out itemArt))
                {
                    ItemTierBackdrop.Draw(batch, itemArt, new Vector2(sx + (SlotSize * 0.5f), sy + (SlotSize * IconCenterShare)), SlotSize);
                }

                Vector2 iconCenter = new(sx + (SlotSize * 0.5f), sy + (SlotSize * IconCenterShare));
                if (itemArt is not null)
                {
                    EnchantGlow glow = inventory.Items.Rules.Enchantments.GetGlow(item.Enchantments);
                    GearIcon.Draw(batch, itemArt, iconCenter, IconSize, tierLevel, glow, animTime, quality);
                }

                EnhancementSlotOverlay.DrawFrame(batch, in slotRect, tierLevel, 0.8f);

                if (inventory.Items.Rules.Items.TryGet(item.ItemId, out ItemArchetype? archetype) && archetype.MaxDurability > 0f)
                {
                    float effMaxDur = MathF.Max(1f, ItemEnhancementPolicy.GetEffectiveMaxDurability(inventory.Items.Rules, archetype, tierLevel));
                    float frac = Math.Clamp(item.Durability / effMaxDur, 0f, 1f);
                    ColorRgba durColor = DurabilityBarStyle.GetFill(inventory.Items.Rules.Repair, item.Durability, effMaxDur);
                    RectangleF bar = DurabilityBarRect(sx, sy);
                    batch.FillRectangle(in bar, UiPalette.BarRim);
                    batch.FillRectangle(new RectangleF(bar.X, bar.Y, MathF.Max(1f, MathF.Round(bar.Width * frac)), bar.Height), durColor);
                }
            }
        }

        if (hoveredSlot >= 0)
        {
            ItemSlot hItem = slots[hoveredSlot];
            if (!hItem.IsEmpty)
            {
                float slotX = startX + (hoveredSlot * (SlotSize + Gap));
                float tipTopY = HotbarItemTooltip.ComputeTopY(combat, viewportWidth, viewportHeight, barsY - 10f, slotX, SlotSize);
                float effMaxDur = inventory.Items.Rules.Items.TryGet(hItem.ItemId, out ItemArchetype? archetype) && archetype.MaxDurability > 0f
                    ? MathF.Max(1f, ItemEnhancementPolicy.GetEffectiveMaxDurability(inventory.Items.Rules, archetype, ItemEnhancementPolicy.GetUpgradeLevel(in hItem)))
                    : 0f;
                HotbarItemTooltip.DrawGeometry(batch, inventory, art, slotX, SlotSize, tipTopY, viewportWidth, in hItem, effMaxDur, animTime, quality);
            }
        }

        return hoveredSlot;
    }

    /// <summary>
    /// The selected slot gets a 2-unit brass ring and a warm wash so it reads at a glance; an empty slot a faint inner
    /// bevel so it reads as a socket rather than a hole.
    /// </summary>
    private static void DrawSlotState(GeometryBatch batch, float sx, float sy, bool active, bool empty)
    {
        RectangleF slot = new(sx, sy, SlotSize, SlotSize);
        if (active)
        {
            batch.FillRectangle(new RectangleF(sx + 2f, sy + 2f, SlotSize - 4f, SlotSize - 4f), UiPalette.SelectedSlotWash);
            return;
        }

        if (empty)
        {
            batch.FillRectangle(new RectangleF(slot.X + 3f, slot.Y + 3f, slot.Width - 6f, 1f), UiPalette.BarShade);
            batch.FillRectangle(new RectangleF(slot.X + 3f, slot.Bottom - 4f, slot.Width - 6f, 1f), UiPalette.SocketBevelLight);
        }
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

    /// <summary>The 2-unit brass selection ring, sliding from the previous slot to the selected one.</summary>
    private void DrawSelectionRing(GeometryBatch batch, float sx, float sy, float animTime)
    {
        _selectionX = StepSelection(_selectionX, sx, animTime - _lastAnimTime);
        _lastAnimTime = animTime;
        float x = MathF.Round(_selectionX);
        batch.DrawRectangle(new RectangleF(x - 1f, sy - 1f, SlotSize + 2f, SlotSize + 2f), UiPalette.BorderActive, 2f);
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
        float hotbarY = viewportHeight - SlotSize - 16f;
        float xpY = hideHotbarSlots
            ? viewportHeight - BuildPaletteWidget.DockedTopFromBottom - 13f
            : hotbarY - 15f;
        float barsY = xpY - VitalsClusterWidget.RowHeight;
        ColorRgba black = UiPalette.TextOutline;

        _vitals.DrawText(spriteBatch, numericFont, fonts.NumericCaption, combat, startX, TotalWidth, barsY);
        if (hideHotbarSlots)
        {
            return;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);

        // Group draws by font role so SpriteBatch flushes NumericCaption once and Numeric once across all slots.
        for (int i = 0; i < SlotCount; i++)
        {
            float sx = startX + (i * (SlotSize + Gap));
            bool active = i == inventory.SelectedHotbarSlot;
            float sy = active ? hotbarY - 3f : hotbarY;
            Span<char> key = [(char)('1' + i)];
            // Inset clear of the 2-unit selection ring (and its 1-unit outline), so the number never touches it.
            spriteBatch.DrawOutlinedString(fonts.NumericCaption, key, new Vector2(sx + KeyInset, sy + KeyInset), active ? UiPalette.TextWarm : UiPalette.KeyHintText, black, 1, 1f);
        }

        Span<char> qtyBuffer = stackalloc char[11];
        for (int i = 0; i < SlotCount; i++)
        {
            float sx = startX + (i * (SlotSize + Gap));
            bool active = i == inventory.SelectedHotbarSlot;
            float sy = active ? hotbarY - 3f : hotbarY;

            ItemSlot item = slots[i];
            RectangleF slotRect = new(sx, sy, SlotSize, SlotSize);
            EnhancementSlotOverlay.DrawBadgeText(spriteBatch, numericFont, in slotRect, ItemEnhancementPolicy.GetUpgradeLevel(in item), 1f, 0.8f);

            if (!item.IsEmpty && item.Quantity > 1)
            {
                _ = item.Quantity.TryFormat(qtyBuffer, out int qtyLength, provider: CultureInfo.CurrentCulture);
                ReadOnlySpan<char> qty = qtyBuffer[..qtyLength];
                TextMeasureOutcome qSize = numericFont.MeasureString(qty, TextLayoutOptions.Default, 1f);
                spriteBatch.DrawOutlinedString(numericFont, qty, new Vector2(MathF.Floor(sx + SlotSize - qSize.Width - 4f), sy + SlotSize - 19f), UiPalette.TextPrimary, black, 1, 1f);
            }
        }

        if (hoveredSlot >= 0)
        {
            ItemSlot hItem = slots[hoveredSlot];
            if (!hItem.IsEmpty)
            {
                float slotX = startX + (hoveredSlot * (SlotSize + Gap));
                float tipTopY = HotbarItemTooltip.ComputeTopY(combat, viewportWidth, viewportHeight, barsY - 10f, slotX, SlotSize);
                byte upg = ItemEnhancementPolicy.GetUpgradeLevel(in hItem);
                float upgMult = ItemEnhancementPolicy.GetStatMultiplier(inventory.Items.Rules, upg);
                _tooltip.DrawText(spriteBatch, uiFont, inventory, slotX, SlotSize, tipTopY, viewportWidth, in hItem, upg, upgMult);
            }
        }
    }
}
