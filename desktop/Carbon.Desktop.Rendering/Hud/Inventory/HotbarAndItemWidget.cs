// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Fonts;
using Carbon.Desktop.Rendering.Hud.Character;
using Carbon.Desktop.Rendering.Hud.Crafting;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Survival.Food;

namespace Carbon.Desktop.Rendering.Hud.Inventory;

/// <summary>
/// Centered 9-slot (<c>1..9</c>) hotbar, item tooltips, and composed vitals strip (<see cref="VitalsClusterWidget"/>)
/// framed cleanly with <see cref="CarbonUiPalette"/> (SRP / ISP).
/// </summary>
internal sealed class HotbarAndItemWidget
{
    private const int SlotCount = 9;
    private const float SlotSize = 54f;
    private const float Gap = 5f;
    private const float TotalWidth = (SlotCount * SlotSize) + ((SlotCount - 1) * Gap); // 526px

    private readonly VitalsClusterWidget _vitals = new();
    private readonly CachedText _tooltipStats = new();

    public void DrawSkin(
        SpriteBatch spriteBatch,
        CarbonUiSkin skin,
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
            CarbonUiPalette.BorderOuter,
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
                    ItemEnhancementPolicy.GetEffectiveMaxDurability(borderDef, ItemEnhancementPolicy.GetUpgradeLevel(in item)));
            ColorRgba border = active
                ? CarbonUiPalette.BorderActive
                : (aboutToBreak ? CarbonUiPalette.DangerBorder : CarbonUiPalette.BorderSubtle);
            skin.DrawSlot(
                spriteBatch,
                new RectangleF(sx, sy, SlotSize, SlotSize),
                active ? CarbonUiPalette.SlotSelectedFill : CarbonUiPalette.SlotFill,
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

    public int DrawGeometry(
        GeometryBatch batch,
        IWorldCombatView combat,
        IWorldInventoryView inventory,
        IVectorArtStore? art,
        CombatFeedbackTracker? feedback,
        int viewportWidth,
        int viewportHeight,
        Vector2? mouseScreenPos,
        float animTime = 0f,
        bool hideHotbarSlots = false)
    {
        float startX = MathF.Floor((viewportWidth - TotalWidth) * 0.5f);
        float hotbarY = viewportHeight - SlotSize - 16f;
        float xpY = hideHotbarSlots
            ? viewportHeight - BuildPaletteWidget.DockedTopFromBottom - 13f
            : hotbarY - 15f;
        float barsY = xpY - 24f;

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
            if (!item.IsEmpty)
            {
                RectangleF slotRect = new(sx, sy, SlotSize, SlotSize);
                byte tierLevel = ItemEnhancementPolicy.GetUpgradeLevel(in item);
                EnhancementSlotDecor.DrawFill(batch, in slotRect, tierLevel, 3f);
                Vector2 iconCenter = new(sx + (SlotSize * 0.5f), sy + (SlotSize * 0.46f));
                if (art is not null && art.TryGetItem(item.ItemId, out CompiledItemVectorArt? itemArt))
                {
                    VectorRigRenderer.DrawItemIcon(batch, itemArt, iconCenter, targetSize: 34f);
                }

                EnhancementSlotDecor.DrawOverlay(batch, in slotRect, tierLevel, 0.8f, animTime);

                if (inventory.Items.Rules.Items.TryGet(item.ItemId, out ItemArchetype? archetype) && archetype.MaxDurability > 0f)
                {
                    byte upg = ItemEnhancementPolicy.GetUpgradeLevel(in item);
                    float effMaxDur = MathF.Max(1f, ItemEnhancementPolicy.GetEffectiveMaxDurability(archetype, upg));
                    float frac = Math.Clamp(item.Durability / effMaxDur, 0f, 1f);
                    ColorRgba durColor = DurabilityBarStyle.GetFill(inventory.Items.Rules.Repair, item.Durability, effMaxDur);
                    batch.FillRectangle(new RectangleF(sx + 6f, sy + SlotSize - 7f, SlotSize - 12f, 3f), new ColorRgba(8, 10, 14, 240));
                    batch.FillRectangle(new RectangleF(sx + 6f, sy + SlotSize - 7f, MathF.Max(1f, (SlotSize - 12f) * frac), 3f), durColor);
                }
            }
        }

        if (hoveredSlot >= 0)
        {
            ItemSlot hItem = slots[hoveredSlot];
            if (!hItem.IsEmpty)
            {
                float slotX = startX + (hoveredSlot * (SlotSize + Gap));
                float tipTopY = ComputeTooltipTopY(combat, viewportWidth, viewportHeight, barsY - 10f, slotX);
                DrawTooltipGeometry(batch, inventory, art, slotX, tipTopY, viewportWidth, in hItem);
            }
        }

        return hoveredSlot;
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
        float barsY = xpY - 24f;
        ColorRgba black = CarbonUiPalette.TextOutline;

        _vitals.DrawText(spriteBatch, numericFont, combat, startX, TotalWidth, barsY);
        if (hideHotbarSlots)
        {
            return;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);

        Span<char> qtyBuffer = stackalloc char[11];
        for (int i = 0; i < SlotCount; i++)
        {
            float sx = startX + (i * (SlotSize + Gap));
            bool active = i == inventory.SelectedHotbarSlot;
            float sy = active ? hotbarY - 3f : hotbarY;

            ItemSlot item = slots[i];
            RectangleF slotRect = new(sx, sy, SlotSize, SlotSize);
            EnhancementSlotDecor.DrawBadgeText(spriteBatch, numericFont, in slotRect, ItemEnhancementPolicy.GetUpgradeLevel(in item), 1f, 0.8f);

            if (!item.IsEmpty && item.Quantity > 1)
            {
                _ = item.Quantity.TryFormat(qtyBuffer, out int qtyLength, provider: CultureInfo.CurrentCulture);
                ReadOnlySpan<char> qty = qtyBuffer[..qtyLength];
                TextMeasureOutcome qSize = numericFont.MeasureString(qty, TextLayoutOptions.Default, 1f);
                spriteBatch.DrawOutlinedString(numericFont, qty, new Vector2(MathF.Floor(sx + SlotSize - qSize.Width - 4f), sy + SlotSize - 19f), CarbonUiPalette.TextPrimary, black, 1, 1f);
            }
        }

        if (hoveredSlot >= 0)
        {
            ItemSlot hItem = slots[hoveredSlot];
            if (!hItem.IsEmpty)
            {
                float slotX = startX + (hoveredSlot * (SlotSize + Gap));
                float tipTopY = ComputeTooltipTopY(combat, viewportWidth, viewportHeight, barsY - 10f, slotX);
                this.DrawTooltipText(spriteBatch, uiFont, inventory, slotX, tipTopY, viewportWidth, in hItem);
            }
        }
    }

    private static float ComputeTooltipTopY(IWorldCombatView combat, int viewportWidth, int viewportHeight, float defaultTopY, float slotX)
    {
        Span<ushort> skillScratch = stackalloc ushort[HudLayout.SkillBarSlotCount];
        int visibleSkills = SkillBarWidget.CountVisibleSlots(combat, skillScratch);
        if (visibleSkills == 0)
        {
            return defaultTopY;
        }

        const float cardW = 264f;
        float tipX = Math.Clamp(MathF.Floor(slotX + (SlotSize * 0.5f) - (cardW * 0.5f)), 12f, viewportWidth - cardW - 12f);
        RectangleF skillFrame = HudLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, visibleSkills);
        if (tipX < skillFrame.Right && tipX + cardW > skillFrame.X)
        {
            return MathF.Min(defaultTopY, skillFrame.Y - 6f);
        }

        return defaultTopY;
    }

    private static void DrawTooltipGeometry(
        GeometryBatch batch,
        IWorldInventoryView world,
        IVectorArtStore? art,
        float slotX,
        float topY,
        int viewportWidth,
        in ItemSlot item)
    {
        const float cardW = 264f;
        const float cardH = 66f;
        float x = Math.Clamp(MathF.Floor(slotX + (SlotSize * 0.5f) - (cardW * 0.5f)), 12f, viewportWidth - cardW - 12f);
        float y = topY - cardH;

        batch.FillRectangle(new RectangleF(x, y, cardW, cardH), CarbonUiPalette.WindowFill);
        batch.DrawRectangle(new RectangleF(x, y, cardW, cardH), CarbonUiPalette.BorderOuter, 1.4f);

        RectangleF iconBox = new(x + 8f, y + 8f, 38f, 38f);
        batch.FillRectangle(iconBox, CarbonUiPalette.SlotFill);
        if (art is not null && art.TryGetItem(item.ItemId, out CompiledItemVectorArt? bp))
        {
            VectorRigRenderer.DrawItemIcon(batch, bp, new Vector2(x + 27f, y + 27f), 26f);
        }

        batch.DrawRectangle(iconBox, CarbonUiPalette.BorderSubtle, 1f);

        if (world.Items.Rules.Items.TryGet(item.ItemId, out ItemArchetype? archetype) && archetype.MaxDurability > 0f)
        {
            byte upg = ItemEnhancementPolicy.GetUpgradeLevel(in item);
            float effMaxDur = MathF.Max(1f, ItemEnhancementPolicy.GetEffectiveMaxDurability(archetype, upg));
            float frac = Math.Clamp(item.Durability / effMaxDur, 0f, 1f);
            ColorRgba durFill = DurabilityBarStyle.GetFill(world.Items.Rules.Repair, item.Durability, effMaxDur);
            RectangleF durBg = new(x + 8f, y + 53f, cardW - 16f, 5f);
            batch.FillRectangle(durBg, CarbonUiPalette.SlotFill);
            batch.FillRectangle(new RectangleF(x + 8f, y + 53f, (cardW - 16f) * frac, 5f), durFill);
        }
    }

    private void DrawTooltipText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView world,
        float slotX,
        float topY,
        int viewportWidth,
        in ItemSlot item)
    {
        const float cardW = 264f;
        const float cardH = 66f;
        float x = Math.Clamp(MathF.Floor(slotX + (SlotSize * 0.5f) - (cardW * 0.5f)), 12f, viewportWidth - cardW - 12f);
        float y = topY - cardH;
        ColorRgba black = CarbonUiPalette.TextOutline;

        string name = world.Items.GetDisplayName(item.ItemId);

        byte upg = ItemEnhancementPolicy.GetUpgradeLevel(in item);
        string titleName = upg > 0 ? $"{name} +{upg}" : name;
        spriteBatch.DrawOutlinedString(font, CarbonUiSkin.TruncateToWidth(font, titleName, cardW - 62f, 1f), new Vector2(x + 54f, y + 8f), upg > 0 ? EnhancementTierStyles.Get(upg).Accent : CarbonUiPalette.TextWarm, black, 1, 1f);

        float upgMult = ItemEnhancementPolicy.GetStatMultiplier(upg);
        string stats = world.Items.Rules.Items.TryGet(item.ItemId, out ItemArchetype? def)
            ? def.Category switch
            {
                ItemCategory.Armor => _tooltipStats.Format(
                    "hud.tooltip.armor",
                    new TextArg("def", (int)MathF.Round(def.ArmorDefense * upgMult)),
                    new TextArg("hp", (int)MathF.Round(def.BonusHealth * upgMult))),
                ItemCategory.Weapon => _tooltipStats.Format(
                    "hud.tooltip.weapon",
                    new TextArg("dmg", (int)MathF.Round(def.BaseDamage * upgMult)),
                    new TextArg("range", (int)def.AttackRange)),
                ItemCategory.Tool => _tooltipStats.Format("hud.tooltip.tool", new TextArg("tier", def.HarvestTier)),
                ItemCategory.Consumable => _tooltipStats.Format(
                    "hud.tooltip.consumable",
                    new TextArg("hp", (int)def.HealHealth),
                    new TextArg("mp", (int)def.RestoreMana)),
                ItemCategory.Placeable or ItemCategory.Accessory or ItemCategory.Resource or ItemCategory.Quest or ItemCategory.None or _ => _tooltipStats.Format(
                    "hud.tooltip.stack",
                    new TextArg("count", item.Quantity),
                    new TextArg("max", def.MaxStackSize)),
            }
            : $"x{item.Quantity}";

        if (world.Foods is not null && world.Foods.TryGet(world.Items, item.ItemId, out FoodDefinition? food))
        {
            stats = SyncedFoodCatalog.FormatTooltip(food, item.FreshnessSeconds);
        }

        spriteBatch.DrawOutlinedString(font, CarbonUiSkin.TruncateToWidth(font, stats, cardW - 62f, 1f), new Vector2(x + 54f, y + 29f), CarbonUiPalette.TextMuted, black, 1, 1f);
    }
}
