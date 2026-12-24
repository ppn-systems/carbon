// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Tooltips;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Survival.Food;
using Carbon.Desktop.Abstractions.Configuration.Synced;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// Builds and renders the compact hover tooltip card above a hotbar slot.
/// </summary>
internal sealed class HotbarItemTooltip
{
    private readonly CachedText _tooltipStats = new();
    private readonly CachedLabel<(string Name, byte Level)> _title = new();
    private readonly CachedLabel<int> _quantity = new();
    private readonly CachedLabel<(string ItemId, int FreshnessWholeSec, int Version)> _foodTooltip = new();

    public static float ComputeTopY(
        IWorldCombatView combat,
        int viewportWidth,
        int viewportHeight,
        float defaultTopY,
        float slotX,
        float slotSize)
    {
        Span<ushort> skillScratch = stackalloc ushort[HudBarLayout.SkillBarSlotCount];
        int visibleSkills = SkillBarWidget.CountVisibleSlots(combat, skillScratch);
        if (visibleSkills == 0)
        {
            return defaultTopY;
        }

        const float cardW = 264f;
        float tipX = Math.Clamp(MathF.Floor(slotX + (slotSize * 0.5f) - (cardW * 0.5f)), 12f, viewportWidth - cardW - 12f);
        RectangleF skillFrame = HudBarLayout.GetSkillBarFrameRect(viewportWidth, viewportHeight, visibleSkills);
        if (tipX < skillFrame.Right && tipX + cardW > skillFrame.X)
        {
            return MathF.Min(defaultTopY, skillFrame.Y - 6f);
        }

        return defaultTopY;
    }

    public static void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView world,
        IVectorArtLibrary? art,
        float slotX,
        float slotSize,
        float topY,
        int viewportWidth,
        in ItemSlot item,
        float effectiveMaxDurability,
        float animTime,
        GraphicsQuality quality)
    {
        const float cardW = 264f;
        const float cardH = 66f;
        float x = Math.Clamp(MathF.Floor(slotX + (slotSize * 0.5f) - (cardW * 0.5f)), 12f, viewportWidth - cardW - 12f);
        float y = topY - cardH;

        TooltipRenderer.DrawPanel(batch, new RectangleF(x, y, cardW, cardH), UiPalette.BorderOuter);

        RectangleF iconBox = new(x + 8f, y + 8f, 38f, 38f);
        batch.FillRectangle(iconBox, UiPalette.SlotFill);
        if (art is not null && art.TryGetItem(item.ItemId, out CompiledItemVectorArt? bp))
        {
            EnchantGlow glow = world.Items.Rules.Enchantments.GetGlow(item.Enchantments);
            GearIcon.Draw(batch, bp, new Vector2(x + 27f, y + 27f), 26f, item.UpgradeLevel, glow, animTime, quality);
        }

        batch.DrawRectangle(iconBox, UiPalette.BorderSubtle, 1f);

        if (effectiveMaxDurability > 0f)
        {
            float frac = Math.Clamp(item.Durability / effectiveMaxDurability, 0f, 1f);
            ColorRgba durFill = DurabilityBarStyle.GetFill(world.Items.Rules.Repair, item.Durability, effectiveMaxDurability);
            RectangleF durBg = new(x + 8f, y + 53f, cardW - 16f, 5f);
            batch.FillRectangle(durBg, UiPalette.SlotFill);
            batch.FillRectangle(new RectangleF(x + 8f, y + 53f, (cardW - 16f) * frac, 5f), durFill);
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldInventoryView world,
        float slotX,
        float slotSize,
        float topY,
        int viewportWidth,
        in ItemSlot item,
        byte upgradeLevel,
        float statMultiplier)
    {
        const float cardW = 264f;
        const float cardH = 66f;
        float x = Math.Clamp(MathF.Floor(slotX + (slotSize * 0.5f) - (cardW * 0.5f)), 12f, viewportWidth - cardW - 12f);
        float y = topY - cardH;
        ColorRgba black = UiPalette.TextOutline;

        string name = world.Items.GetDisplayName(item.ItemId);
        string titleName = upgradeLevel > 0 ? _title.Get((name, upgradeLevel), static k => $"{k.Name} +{k.Level}") : name;
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            titleName,
            new Vector2(x + 54f, y + 8f),
            cardW - 62f,
            upgradeLevel > 0 ? EnhancementTierStyles.Get(upgradeLevel).Accent : UiPalette.TextWarm,
            black,
            1f);

        string stats = world.Items.Rules.Items.TryGet(item.ItemId, out ItemArchetype? def)
            ? def.Category switch
            {
                ItemCategory.Armor => _tooltipStats.Format(
                    "hud.tooltip.armor",
                    new TextArg("def", (int)MathF.Round(def.ArmorDefense * statMultiplier)),
                    new TextArg("hp", (int)MathF.Round(def.BonusHealth * statMultiplier))),
                ItemCategory.Weapon => _tooltipStats.Format(
                    "hud.tooltip.weapon",
                    new TextArg("dmg", (int)MathF.Round(def.BaseDamage * statMultiplier)),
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
            : _quantity.Get(item.Quantity, static q => $"x{q}");

        if (world.Foods is not null && world.Foods.TryGet(world.Items, item.ItemId, out FoodDefinition? food))
        {
            float rawFreshness = item.FreshnessSeconds;
            float effSeconds = food.IsPerishable ? (rawFreshness > 0f ? rawFreshness : food.SpoilSeconds) : 0f;
            int secBucket = (int)MathF.Floor(MathF.Max(0f, effSeconds));
            stats = _foodTooltip.Get((food.ItemId, secBucket, GameText.Current.Version), _ => SyncedFoodCatalog.FormatTooltip(food, rawFreshness));
        }

        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            stats,
            new Vector2(x + 54f, y + 29f),
            cardW - 62f,
            UiPalette.TextMuted,
            black,
            1f);
    }
}
