// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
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
using Carbon.Survival.Components;
using Carbon.Survival.Food;

namespace Carbon.Desktop.Rendering.Hud.Inventory;

/// <summary>
/// Unified bottom action cluster: consolidated Level, HP, MP, Stamina, XP strip,
/// and centered 9-slot (<c>1..9</c>) hotbar framed cleanly with <see cref="CarbonUiPalette"/> (SRP).
/// </summary>
internal sealed class HotbarAndItemWidget
{
    // Hotbar key labels "1".."9", built once instead of formatted per slot per frame (audit round 2, PERF-7).
    private static readonly string[] s_slotNumbers = ["1", "2", "3", "4", "5", "6", "7", "8", "9"];

    private const int SlotCount = 9;
    private const float SlotSize = 54f;
    private const float Gap = 5f;
    private const float TotalWidth = (SlotCount * SlotSize) + ((SlotCount - 1) * Gap); // 526px
    private const int VitalsBarCount = 5; // HP, MP, stamina, hunger, rest

    private readonly CachedText _levelLabel = new();
    private readonly CachedText _restLabel = new();
    private readonly CachedText _hungerLabel = new();
    private readonly CachedText _tooltipStats = new();

    public void DrawSkin(
        SpriteBatch spriteBatch,
        CarbonUiSkin skin,
        IWorldReadModel world,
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
        IWorldReadModel world,
        IVectorArtRepository? art,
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

        DrawVitalsClusterGeometry(batch, world, feedback, startX, barsY, xpY);
        if (hideHotbarSlots)
        {
            return -1;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        int hoveredSlot = -1;

        for (int i = 0; i < SlotCount; i++)
        {
            float sx = startX + (i * (SlotSize + Gap));
            bool active = i == world.SelectedHotbarSlot;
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

                if (world.Items.Rules.Items.TryGet(item.ItemId, out ItemArchetype? archetype) && archetype.MaxDurability > 0f)
                {
                    byte upg = ItemEnhancementPolicy.GetUpgradeLevel(in item);
                    float effMaxDur = MathF.Max(1f, ItemEnhancementPolicy.GetEffectiveMaxDurability(archetype, upg));
                    float frac = Math.Clamp(item.Durability / effMaxDur, 0f, 1f);
                    ColorRgba durColor = DurabilityBarStyle.GetFill(world.Items.Rules.Repair, item.Durability, effMaxDur);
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
                DrawTooltipGeometry(batch, world, art, startX + (hoveredSlot * (SlotSize + Gap)), barsY - 10f, viewportWidth, in hItem);
            }
        }

        return hoveredSlot;
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        int viewportWidth,
        int viewportHeight,
        int hoveredSlot,
        bool hideHotbarSlots = false)
    {
        float startX = MathF.Floor((viewportWidth - TotalWidth) * 0.5f);
        float hotbarY = viewportHeight - SlotSize - 16f;
        float xpY = hideHotbarSlots
            ? viewportHeight - BuildPaletteWidget.DockedTopFromBottom - 13f
            : hotbarY - 15f;
        float barsY = xpY - 24f;
        ColorRgba black = CarbonUiPalette.TextOutline;

        this.DrawVitalsClusterText(spriteBatch, font, world, startX, barsY);
        if (hideHotbarSlots)
        {
            return;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);

        Span<char> qtyBuffer = stackalloc char[11];
        for (int i = 0; i < SlotCount; i++)
        {
            float sx = startX + (i * (SlotSize + Gap));
            bool active = i == world.SelectedHotbarSlot;
            float sy = active ? hotbarY - 3f : hotbarY;
            spriteBatch.DrawOutlinedString(
                font,
                s_slotNumbers[i],
                new Vector2(sx + 4f, sy + 2f),
                active ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextMuted,
                black,
                1,
                1f);

            ItemSlot item = slots[i];
            RectangleF slotRect = new(sx, sy, SlotSize, SlotSize);
            EnhancementSlotDecor.DrawBadgeText(spriteBatch, font, in slotRect, ItemEnhancementPolicy.GetUpgradeLevel(in item), 1f, 0.8f);

            if (!item.IsEmpty && item.Quantity > 1)
            {
                _ = item.Quantity.TryFormat(qtyBuffer, out int qtyLength, provider: CultureInfo.CurrentCulture);
                ReadOnlySpan<char> qty = qtyBuffer[..qtyLength];
                TextMeasureResult qSize = font.MeasureString(qty, TextLayoutOptions.Default, 1f);
                spriteBatch.DrawOutlinedString(font, qty, new Vector2(MathF.Floor(sx + SlotSize - qSize.Width - 4f), sy + SlotSize - 19f), CarbonUiPalette.TextPrimary, black, 1, 1f);
            }
        }

        if (hoveredSlot >= 0)
        {
            ItemSlot hItem = slots[hoveredSlot];
            if (!hItem.IsEmpty)
            {
                this.DrawTooltipText(spriteBatch, font, world, startX + (hoveredSlot * (SlotSize + Gap)), barsY - 10f, viewportWidth, in hItem);
            }
        }
    }

    private static void DrawVitalsClusterGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        CombatFeedbackTracker? feedback,
        float startX,
        float barsY,
        float xpY)
    {
        const float lvW = 58f;
        const float segGap = 6f;
        const float barW = (TotalWidth - lvW - (VitalsBarCount * segGap)) / VitalsBarCount; // ~88px
        const float barH = 20f;

        // Level badge
        RectangleF lvRect = new(startX, barsY, lvW, barH);
        batch.FillRectangle(lvRect, CarbonUiPalette.WindowFill);
        batch.DrawRectangle(lvRect, world.LocalUnspentStatPoints > 0 ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderOuter, 1.2f);

        // HP bar
        float hpX = startX + lvW + segGap;
        float maxHp = MathF.Max(1f, world.LocalPlayerMaxHealth);
        float hpRatio = Math.Clamp(world.LocalPlayerHealth / maxHp, 0f, 1f);
        float ghostRatio = feedback is not null ? Math.Clamp(feedback.LocalGhostHpRatio, hpRatio, 1f) : hpRatio;
        DrawMeterGeometry(batch, new RectangleF(hpX, barsY, barW, barH), hpRatio, ghostRatio, CarbonUiPalette.HpFill);

        // MP bar
        float mpX = hpX + barW + segGap;
        float mpRatio = Math.Clamp(world.LocalPlayerMana / MathF.Max(1f, world.LocalPlayerMaxMana), 0f, 1f);
        DrawMeterGeometry(batch, new RectangleF(mpX, barsY, barW, barH), mpRatio, mpRatio, CarbonUiPalette.MpFill);

        // Stamina bar
        float staX = mpX + barW + segGap;
        float staRatio = Math.Clamp(world.LocalPlayerStamina / MathF.Max(1f, world.LocalPlayerMaxStamina), 0f, 1f);
        RectangleF staRect = new(staX, barsY, barW, barH);
        DrawMeterGeometry(batch, staRect, staRatio, staRatio, world.LocalPlayerStaminaExhausted ? CarbonUiPalette.StaminaExhaustedFill : CarbonUiPalette.StaminaFill);
        DrawStaminaCues(batch, staRect, world.LocalPlayerStaminaExhausted, world.LocalPlayerStaminaFlash);

        // Hunger bar (food meter) with a thin meal-progress strip while eating
        float foodX = staX + barW + segGap;
        float foodRatio = Math.Clamp(world.LocalPlayerFood / MathF.Max(1f, world.LocalPlayerMaxFood), 0f, 1f);
        HungerState hungerState = (HungerState)world.LocalPlayerHungerState;
        ColorRgba foodFill = world.LocalPlayerFoodPoisoned ? CarbonUiPalette.PoisonFill
            : hungerState >= HungerState.Starving ? CarbonUiPalette.HpFill
            : hungerState >= HungerState.Hungry ? CarbonUiPalette.HungerWarnFill
            : CarbonUiPalette.HungerFill;
        DrawMeterGeometry(batch, new RectangleF(foodX, barsY, barW, barH), foodRatio, foodRatio, foodFill);
        float eatProgress = world.LocalPlayerEatProgress;
        if (eatProgress >= 0f)
        {
            batch.FillRectangle(
                new RectangleF(foodX, barsY + barH - 3f, barW * Math.Clamp(eatProgress, 0f, 1f), 3f),
                new ColorRgba(255, 255, 255, 200));
        }

        // Rest bar (ADR-018); a soft top highlight while sleeping or sitting
        float restX = foodX + barW + segGap;
        float restRatio = Math.Clamp(world.LocalPlayerRest / MathF.Max(1f, world.LocalPlayerMaxRest), 0f, 1f);
        ColorRgba restFill = (RestState)world.LocalPlayerRestState >= RestState.VeryTired ? CarbonUiPalette.RestWarnFill : CarbonUiPalette.RestFill;
        DrawMeterGeometry(batch, new RectangleF(restX, barsY, barW, barH), restRatio, restRatio, restFill);
        if (world.LocalPlayerRestMode != RestMode.None)
        {
            batch.FillRectangle(new RectangleF(restX, barsY, barW, 3f), new ColorRgba(200, 220, 255, 170));
        }

        // Thin XP bar across the hotbar width
        float xpRatio = Math.Clamp(world.LocalPlayerExperience / MathF.Max(1f, world.LocalPlayerXpToNext), 0f, 1f);
        RectangleF xpTrack = new(startX, xpY, TotalWidth, 5f);
        batch.FillRectangle(xpTrack, CarbonUiPalette.SlotFill);
        if (xpRatio > 0.004f)
        {
            batch.FillRectangle(new RectangleF(startX, xpY, TotalWidth * xpRatio, 5f), CarbonUiPalette.XpFill);
        }

        batch.DrawRectangle(xpTrack, CarbonUiPalette.BorderSubtle, 1f);
    }

    /// <summary>
    /// ADR-033 cues on the stamina bar: a slow breathing pulse while exhausted, and a red flash that fades after a refused
    /// action.
    /// </summary>
    private static void DrawStaminaCues(GeometryBatch batch, in RectangleF rect, bool exhausted, float flash)
    {
        if (exhausted)
        {
            // About one breath every 1.6 s.
            double seconds = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            float breath = 0.5f + (0.5f * MathF.Sin((float)(seconds * Math.Tau / 1.6)));
            batch.FillRectangle(rect, new ColorRgba(0, 0, 0, (byte)(40f + (70f * breath))));
        }

        if (flash > 0f)
        {
            ColorRgba red = CarbonUiPalette.StaminaRefusedFlash;
            byte alpha = (byte)(200f * Math.Clamp(flash, 0f, 1f));
            batch.FillRectangle(rect, new ColorRgba(red.R, red.G, red.B, alpha));
            batch.DrawRectangle(rect, new ColorRgba(255, 230, 220, alpha), 2f);
        }
    }

    private static void DrawMeterGeometry(
        GeometryBatch batch,
        in RectangleF rect,
        float ratio,
        float ghostRatio,
        ColorRgba fillColor)
    {
        batch.FillRectangle(new RectangleF(rect.X - 1f, rect.Y - 1f, rect.Width + 2f, rect.Height + 2f), new ColorRgba(8, 10, 14, 245));
        batch.FillRectangle(rect, CarbonUiPalette.SlotFill);
        if (ghostRatio > ratio + 0.004f)
        {
            batch.FillRectangle(new RectangleF(rect.X, rect.Y, rect.Width * ghostRatio, rect.Height), CarbonUiPalette.BorderActive);
        }

        float fillW = rect.Width * ratio;
        if (fillW > 0.5f)
        {
            batch.FillRectangle(new RectangleF(rect.X, rect.Y, fillW, rect.Height), fillColor);
            batch.FillRectangle(new RectangleF(rect.X, rect.Y, fillW, 3f), new ColorRgba(255, 255, 255, 50));
        }

        batch.DrawRectangle(rect, CarbonUiPalette.BorderSubtle, 1f);
    }

    private void DrawVitalsClusterText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldReadModel world,
        float startX,
        float barsY)
    {
        const float lvW = 58f;
        const float segGap = 6f;
        const float barW = (TotalWidth - lvW - (VitalsBarCount * segGap)) / VitalsBarCount;
        const float barH = 20f;
        ColorRgba black = CarbonUiPalette.TextOutline;

        string lvText = _levelLabel.Format(
            world.LocalUnspentStatPoints > 0 ? "hud.level_unspent" : "hud.level",
            new TextArg("level", world.LocalPlayerLevel));
        CarbonUiSkin.DrawCenteredText(
            spriteBatch,
            font,
            lvText,
            new RectangleF(startX, barsY, lvW, barH),
            world.LocalUnspentStatPoints > 0 ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary,
            black,
            1f);

        float hpX = startX + lvW + segGap;
        Span<char> hpBuffer = stackalloc char[24];
        _ = hpBuffer.TryWrite($"{(int)MathF.Ceiling(world.LocalPlayerHealth)}/{(int)MathF.Ceiling(world.LocalPlayerMaxHealth)}", out int hpTextLength);
        ReadOnlySpan<char> hpText = hpBuffer[..hpTextLength];
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, hpText, new RectangleF(hpX, barsY, barW, barH), CarbonUiPalette.TextPrimary, black, 1f);

        float mpX = hpX + barW + segGap;
        Span<char> mpBuffer = stackalloc char[24];
        _ = mpBuffer.TryWrite($"{(int)MathF.Floor(world.LocalPlayerMana)}/{(int)MathF.Ceiling(world.LocalPlayerMaxMana)}", out int mpTextLength);
        ReadOnlySpan<char> mpText = mpBuffer[..mpTextLength];
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, mpText, new RectangleF(mpX, barsY, barW, barH), CarbonUiPalette.TextPrimary, black, 1f);

        float staX = mpX + barW + segGap;
        Span<char> staBuffer = stackalloc char[24];
        _ = staBuffer.TryWrite($"{(int)MathF.Floor(world.LocalPlayerStamina)}/{(int)MathF.Ceiling(world.LocalPlayerMaxStamina)}", out int staTextLength);
        ReadOnlySpan<char> staText = world.LocalPlayerStaminaExhausted ? GameText.Get("stamina.exhausted") : staBuffer[..staTextLength];
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, staText, new RectangleF(staX, barsY, barW, barH), CarbonUiPalette.TextPrimary, black, 1f);

        float foodX = staX + barW + segGap;
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, this.BuildHungerLabel(world), new RectangleF(foodX, barsY, barW, barH), CarbonUiPalette.TextPrimary, black, 1f);

        float restX = foodX + barW + segGap;
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, this.BuildRestLabel(world), new RectangleF(restX, barsY, barW, barH), CarbonUiPalette.TextPrimary, black, 1f);
    }

    private string BuildRestLabel(IWorldReadModel world)
    {
        int pct = (int)MathF.Round(100f * Math.Clamp(world.LocalPlayerRest / MathF.Max(1f, world.LocalPlayerMaxRest), 0f, 1f));
        string key = world.LocalPlayerRestMode switch
        {
            RestMode.Sitting => "hud.rest.sitting",
            RestMode.Sleeping => "hud.rest.sleeping",
            RestMode.SleepingComfortable => "hud.rest.sleeping_comfortable",
            RestMode.None => (RestState)world.LocalPlayerRestState switch
            {
                RestState.Exhausted => "hud.rest.exhausted",
                RestState.VeryTired => "hud.rest.very_tired",
                RestState.Tired => "hud.rest.tired",
                RestState.Rested => "hud.rest.normal",
                _ => "hud.rest.normal",
            },
            _ => "hud.rest.normal",
        };
        return _restLabel.Format(key, new TextArg("pct", pct));
    }

    private string BuildHungerLabel(IWorldReadModel world)
    {
        if (world.LocalPlayerEatProgress >= 0f)
        {
            return GameText.Get("hud.food.eating");
        }

        int pct = (int)MathF.Round(100f * Math.Clamp(world.LocalPlayerFood / MathF.Max(1f, world.LocalPlayerMaxFood), 0f, 1f));
        string key = (HungerState)world.LocalPlayerHungerState switch
        {
            HungerState.Hungry => "hud.food.hungry",
            HungerState.UrgentlyHungry => "hud.food.ravenous",
            HungerState.Starving => "hud.food.starving",
            HungerState.Fed => world.LocalPlayerFoodPoisoned ? "hud.food.sick" : "hud.food.normal",
            _ => world.LocalPlayerFoodPoisoned ? "hud.food.sick" : "hud.food.normal",
        };
        return _hungerLabel.Format(key, new TextArg("pct", pct));
    }

    private static void DrawTooltipGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtRepository? art,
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
        IWorldReadModel world,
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
