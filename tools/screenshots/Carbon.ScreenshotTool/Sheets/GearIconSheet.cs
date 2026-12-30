// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Rendering.World.Actors.Badges;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Enchanting;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// <c>gear_effects_icons.bmp</c> (prompt #19): item icons in inventory slots at +0..+10 for a weapon and an armour piece, the
/// enchant aura for 1..4 lines of every category, combined examples and the aura animating over time, through the game's own
/// <see cref="GearIcon"/> and <see cref="EnhancementTierStyles"/>.
/// </summary>
internal sealed class GearIconSheet : IShowcaseSheet
{
    private const float Slot = 60f;
    private const float Icon = 44f;

    private static readonly float[] s_motionTimes = [0f, 0.3f, 0.6f, 0.9f, 1.2f, 1.5f, 1.8f, 2.1f];
    private static readonly string[] s_kinds = ["Offense", "Defense", "Utility", "Mixed"];

    public void Draw(SheetSurface surface)
    {
        surface.Clear(SheetColours.Page);
        surface.Geometry.Begin(surface.Screen);
        DrawSlots(surface);
        surface.Geometry.End();
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        DrawBadges(surface);
        DrawLabels(surface);
        surface.Sprites.End();
        surface.Save("gear_effects_icons.bmp");
    }

    private static void DrawSlots(SheetSurface surface)
    {
        uint sword = surface.Items.ItemCatalog.ResolveId("iron_sword");
        uint chest = surface.Items.ItemCatalog.ResolveId("iron_chestplate");
        for (byte level = 0; level <= 10; level++)
        {
            DrawSlot(surface, sword, LadderCell(level, 0), level, EnchantGlow.None, GearSamples.StillTime);
            DrawSlot(surface, chest, LadderCell(level, 1), level, EnchantGlow.None, GearSamples.StillTime);
        }

        for (int k = 0; k < s_kinds.Length; k++)
        {
            EnchantAuraKind kind = (EnchantAuraKind)(k + 1);
            for (byte lines = 1; lines <= 4; lines++)
            {
                DrawSlot(surface, k % 2 == 0 ? sword : chest, AuraCell(k, lines), 0, new EnchantGlow(lines, kind), GearSamples.StillTime);
            }
        }

        for (int i = 0; i < GearSamples.Combined.Length; i++)
        {
            (string code, byte level, EnchantAuraKind kind, byte lines, _) = GearSamples.Combined[i];
            DrawSlot(surface, surface.Items.ItemCatalog.ResolveId(code), CombinedCell(i), level, new EnchantGlow(lines, kind), GearSamples.StillTime);
        }

        for (int i = 0; i < s_motionTimes.Length; i++)
        {
            DrawSlot(surface, sword, MotionCell(i), 10, new EnchantGlow(4, EnchantAuraKind.Mixed), s_motionTimes[i]);
        }
    }

    private static void DrawSlot(SheetSurface surface, uint itemId, RectangleF rect, byte level, EnchantGlow glow, float time)
    {
        surface.Geometry.FillRectangle(rect, UiPalette.SlotFill);
        surface.Geometry.DrawRectangle(rect, ItemRarityColors.GetBorder(ItemRarities.Of(surface.Items, itemId)), 1.5f);
        if (surface.Art.TryGetItem(itemId, out CompiledItemVectorArt? art))
        {
            Vector2 centre = new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.46f));
            GearIcon.Draw(surface.Geometry, art, centre, Icon, level, glow, time, GraphicsQuality.High);
        }
    }

    // The +N badges.
    private static void DrawBadges(SheetSurface surface)
    {
        for (byte level = 1; level <= 10; level++)
        {
            DrawBadge(surface, LadderCell(level, 0), level);
            DrawBadge(surface, LadderCell(level, 1), level);
        }

        for (int i = 0; i < GearSamples.Combined.Length; i++)
        {
            DrawBadge(surface, CombinedCell(i), GearSamples.Combined[i].Level);
        }

        for (int i = 0; i < s_motionTimes.Length; i++)
        {
            DrawBadge(surface, MotionCell(i), 10);
        }
    }

    private static void DrawBadge(SheetSurface surface, RectangleF cell, byte level)
    {
        if (level == 0)
        {
            return;
        }

        string text = string.Create(CultureInfo.InvariantCulture, $"+{level}");
        float width = surface.Fonts.Ui.MeasureString(text).Width;
        Vector2 at = new(MathF.Floor(cell.Right - width - 4f), MathF.Floor(cell.Bottom - surface.Fonts.Ui.LineHeight - 2f));
        surface.Sprites.DrawOutlinedString(surface.Fonts.Ui, text, at, EnhancementTierStyles.Get(level).Accent, UiPalette.TextOutline, 1f);
    }

    private static void DrawLabels(SheetSurface surface)
    {
        ColorRgba white = new(226, 232, 240, 255);
        surface.Label("FORGE (ITEM SHEEN) AND ENCHANT (AURA)", new Vector2(24f, 14f), SheetColours.Gold, 1.2f);
        surface.Label("Weapon +0..+10", new Vector2(24f, 70f), white, 0.85f);
        surface.Label("Armour +0..+10", new Vector2(24f, 140f), white, 0.85f);
        surface.Label("Enchant 1-4 lines", new Vector2(24f, 230f), white, 0.85f);
        surface.Label("Combined", new Vector2(24f, 450f), white, 0.85f);
        surface.Label("Motion (+10, 4 mixed)", new Vector2(24f, 576f), white, 0.85f);
        for (int k = 0; k < s_kinds.Length; k++)
        {
            RectangleF first = AuraCell(k, 1);
            surface.Label(s_kinds[k], new Vector2(first.X, first.Y - 20f), white, 0.75f);
        }

        for (int i = 0; i < GearSamples.Combined.Length; i++)
        {
            RectangleF cell = CombinedCell(i);
            surface.Label(GearSamples.Combined[i].Label, new Vector2(cell.X - 18f, cell.Bottom + 4f), white, 0.7f);
        }

        for (int i = 0; i < s_motionTimes.Length; i++)
        {
            string text = string.Create(CultureInfo.InvariantCulture, $"t={s_motionTimes[i]:0.0}");
            RectangleF cell = MotionCell(i);
            surface.Label(text, new Vector2(cell.X + 10f, cell.Bottom + 4f), white, 0.7f);
        }
    }

    private static RectangleF LadderCell(int level, int row) => new(200f + (level * 96f), 52f + (row * 72f), Slot, Slot);

    private static RectangleF AuraCell(int kind, int lines) =>
        new(200f + (kind % 2 * 520f) + ((lines - 1) * 96f), 236f + (kind / 2 * 92f), Slot, Slot);

    private static RectangleF CombinedCell(int index) => new(200f + (index * 150f), 430f, Slot, Slot);

    private static RectangleF MotionCell(int index) => new(200f + (index * 120f), 560f, Slot, Slot);
}
