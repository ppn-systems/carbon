// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Hud.ItemCells;
using System.Globalization;
using System;
using System.Numerics;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Enchanting;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The forge and enchant review sheets of the <c>--showcase</c> capture (prompt #19): item icons in inventory slots at
/// +0..+10 for a weapon and an armour piece, the enchant aura for 1..4 lines of every category, combined examples, the
/// aura animating over time, and held weapons on the hero rig drawn at one world unit per pixel (the capture tool
/// upscales that region with nearest-neighbour filtering, as the pixel-art world target does). Same renderers as the
/// game: <see cref="GearIcon"/>, <see cref="EnhancementTierStyles"/> and <see cref="VectorRigRenderer"/>.
/// </summary>
public static class GearEffectsSheet
{
    /// <summary>The clock the still rows are drawn at (light sweeps of +7..+10 are mid-item).</summary>
    public const float StillTime = 0.7f;

    /// <summary>Held-weapon cells: left edge, top and size in pixels of the region drawn at one world unit per pixel.</summary>
    public static readonly RectangleF HeldRegion = new(0f, 0f, 660f, 120f);

    private const float Slot = 60f;
    private const float Icon = 44f;
    private const float HeldCell = 60f;

    private static readonly float[] s_motionTimes = [0f, 0.3f, 0.6f, 0.9f, 1.2f, 1.5f, 1.8f, 2.1f];

    // Combined examples (item code, forge level, aura): +10/4 offense sword, +10/4 defense chest, +9/3 mixed bow,
    // +7/2 utility pickaxe, +5/1 offense blade, +10/4 mixed staff.
    private static readonly (string Item, byte Level, EnchantAuraKind Kind, byte Lines)[] s_combined =
    [
        ("iron_sword", 10, EnchantAuraKind.Offense, 4),
        ("iron_chestplate", 10, EnchantAuraKind.Defense, 4),
        ("crystal_bow", 9, EnchantAuraKind.Mixed, 3),
        ("crystal_pickaxe", 7, EnchantAuraKind.Utility, 2),
        ("ember_blade", 5, EnchantAuraKind.Offense, 1),
        ("crystal_staff", 10, EnchantAuraKind.Mixed, 4),
    ];

    // Held sword: +0, +3, +6, +8, +10, then 4 offense / defense / utility lines at +0; then a hero in full iron armour
    // at +0, +10, +4 with 4 defense lines, and +8 with 3 mixed lines (the last value pair is the armour).
    private static readonly (byte Level, EnchantAuraKind Kind, byte Lines, byte ArmourLevel, EnchantAuraKind ArmourKind, byte ArmourLines)[] s_held =
    [
        (0, EnchantAuraKind.None, 0, 0, EnchantAuraKind.None, 0),
        (3, EnchantAuraKind.None, 0, 0, EnchantAuraKind.None, 0),
        (6, EnchantAuraKind.None, 0, 0, EnchantAuraKind.None, 0),
        (8, EnchantAuraKind.None, 0, 0, EnchantAuraKind.None, 0),
        (10, EnchantAuraKind.None, 0, 0, EnchantAuraKind.None, 0),
        (0, EnchantAuraKind.Offense, 4, 0, EnchantAuraKind.None, 0),
        (0, EnchantAuraKind.Defense, 4, 0, EnchantAuraKind.None, 0),
        (0, EnchantAuraKind.Utility, 4, 0, EnchantAuraKind.None, 0),
        (0, EnchantAuraKind.None, 0, 0, EnchantAuraKind.None, 255),
        (10, EnchantAuraKind.None, 0, 10, EnchantAuraKind.None, 0),
        (4, EnchantAuraKind.Defense, 2, 4, EnchantAuraKind.Defense, 4),
    ];

    /// <summary>Draws the icon sheet geometry (slots, icons, frames) in screen pixels.</summary>
    /// <param name="geom">Geometry batch (begun with the screen projection).</param>
    /// <param name="art">Vector art library.</param>
    /// <param name="rules">Item rules (item ids and enchant catalog).</param>
    public static void DrawIconGeometry(GeometryBatch geom, IVectorArtLibrary art, ItemRules rules)
    {
        ArgumentNullException.ThrowIfNull(geom);
        ArgumentNullException.ThrowIfNull(art);
        ArgumentNullException.ThrowIfNull(rules);
        uint sword = rules.ItemCatalog.ResolveId("iron_sword");
        uint chest = rules.ItemCatalog.ResolveId("iron_chestplate");
        for (byte level = 0; level <= 10; level++)
        {
            DrawSlot(geom, art, rules, sword, LadderCell(level, 0), level, EnchantGlow.None, StillTime);
            DrawSlot(geom, art, rules, chest, LadderCell(level, 1), level, EnchantGlow.None, StillTime);
        }

        for (int k = 0; k < 4; k++)
        {
            EnchantAuraKind kind = (EnchantAuraKind)(k + 1);
            for (byte lines = 1; lines <= 4; lines++)
            {
                DrawSlot(geom, art, rules, k % 2 == 0 ? sword : chest, AuraCell(k, lines), 0, new EnchantGlow(lines, kind), StillTime);
            }
        }

        for (int i = 0; i < s_combined.Length; i++)
        {
            (string code, byte level, EnchantAuraKind kind, byte lines) = s_combined[i];
            DrawSlot(geom, art, rules, rules.ItemCatalog.ResolveId(code), CombinedCell(i), level, new EnchantGlow(lines, kind), StillTime);
        }

        for (int i = 0; i < s_motionTimes.Length; i++)
        {
            DrawSlot(geom, art, rules, sword, MotionCell(i), 10, new EnchantGlow(4, EnchantAuraKind.Mixed), s_motionTimes[i]);
        }
    }

    /// <summary>
    /// Draws the item cells in their three sizes: each mark alone, then every mark at once (bag marks of prompt 175).
    /// </summary>
    /// <param name="geom">Geometry batch.</param>
    /// <param name="sprites">Sprite batch.</param>
    /// <param name="skin">The UI skin.</param>
    /// <param name="fonts">The HUD font set.</param>
    /// <param name="art">Vector art library.</param>
    /// <param name="rules">Item rules.</param>
    /// <param name="projection">Screen projection; the sheet is drawn larger than the canvas.</param>
    internal static void DrawCells(
        GeometryBatch geom,
        SpriteBatch sprites,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IVectorArtLibrary art,
        ItemRules rules,
        in Matrix4x4 projection)
    {
        uint chest = rules.ItemCatalog.ResolveId("iron_chestplate");
        uint logs = rules.ItemCatalog.ResolveId("wood_log");
        ItemCellState plain = ItemCellState.OfStack(rules, chest) with { Rarity = RarityPalette.Uncommon };
        ItemWear wear = new(0.3f, UiPalette.DangerText);
        ItemCellState[] states =
        [
            new() { Empty = true },
            plain,
            plain with { Hover = true },
            plain with { Chosen = true },
            plain with { SetAside = true },
            plain with { Wear = wear },
            plain with { Level = 10 },
            ItemCellState.OfStack(rules, logs, 40),
            plain with { Favorite = true },
            plain with { Refused = true },
            new() { Locked = true },
            plain with { Level = 10, Wear = wear, Chosen = true, SetAside = true, Hover = true, Favorite = true },
        ];
        float[] sides = [ItemCell.Small, ItemCell.Medium, ItemCell.Large];
        Matrix4x4 larger = Matrix4x4.CreateScale(CellScale, CellScale, 1f) * projection;
        skin.PixelScale = CellScale;

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: larger);
        for (int i = 0; i < sides.Length * states.Length; i++)
        {
            RectangleF cell = Cell(i, states.Length, sides);
            ItemCell.Draw(sprites, skin, in cell, in states[i % states.Length]);
        }

        sprites.End();
        geom.Begin(larger);
        for (int i = 0; i < sides.Length * states.Length; i++)
        {
            RectangleF cell = Cell(i, states.Length, sides);
            ItemCell.DrawIcon(geom, art, in cell, in states[i % states.Length], StillTime, GraphicsQuality.High);
        }

        geom.End();
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: larger);
        for (int i = 0; i < sides.Length * states.Length; i++)
        {
            RectangleF cell = Cell(i, states.Length, sides);
            ItemCell.DrawText(sprites, skin, fonts, in cell, in states[i % states.Length], (i % states.Length) == states.Length - 1 ? "1" : null);
        }

        sprites.End();
        skin.PixelScale = 1f;
    }

    private const float CellScale = 1.5f;

    private static RectangleF Cell(int index, int perRow, float[] sides)
    {
        float side = sides[index / perRow];
        return new RectangleF(16f + (index % perRow * 66f), 24f + (index / perRow * 76f), side, side);
    }

    /// <summary>Gets the number of combined examples (their labels are <see cref="CombinedLabelAnchor"/> left to right).</summary>
    public static int CombinedCount => s_combined.Length;

    /// <summary>Gets the clock of each motion sample, left to right.</summary>
    public static ReadOnlySpan<float> MotionTimes => s_motionTimes;

    /// <summary>Draws the <c>+N</c> badges of the icon sheet (labels are drawn by the capture tool).</summary>
    /// <param name="sprites">Sprite batch (begun with the screen projection).</param>
    /// <param name="numeric">Badge font.</param>
    public static void DrawIconBadges(SpriteBatch sprites, BitmapFont numeric)
    {
        ArgumentNullException.ThrowIfNull(sprites);
        ArgumentNullException.ThrowIfNull(numeric);
        for (byte level = 1; level <= 10; level++)
        {
            DrawBadge(sprites, numeric, LadderCell(level, 0), level);
            DrawBadge(sprites, numeric, LadderCell(level, 1), level);
        }

        for (int i = 0; i < s_combined.Length; i++)
        {
            DrawBadge(sprites, numeric, CombinedCell(i), s_combined[i].Level);
        }

        for (int i = 0; i < s_motionTimes.Length; i++)
        {
            DrawBadge(sprites, numeric, MotionCell(i), 10);
        }
    }

    /// <summary>Gets where the header of aura column <paramref name="kind"/> (offense, defense, utility, mixed) goes.</summary>
    /// <param name="kind">Column <c>0..3</c>.</param>
    /// <returns>Top-left of the label.</returns>
    public static Vector2 AuraHeaderAnchor(int kind)
    {
        RectangleF first = AuraCell(kind, 1);
        return new Vector2(first.X, first.Y - 20f);
    }

    /// <summary>Gets where the label of combined example <paramref name="index"/> goes.</summary>
    /// <param name="index">Example index.</param>
    /// <returns>Top-left of the label.</returns>
    public static Vector2 CombinedLabelAnchor(int index)
    {
        RectangleF cell = CombinedCell(index);
        return new Vector2(cell.X - 18f, cell.Bottom + 4f);
    }

    /// <summary>Gets where the label of motion sample <paramref name="index"/> goes.</summary>
    /// <param name="index">Sample index.</param>
    /// <returns>Top-left of the label.</returns>
    public static Vector2 MotionLabelAnchor(int index)
    {
        RectangleF cell = MotionCell(index);
        return new Vector2(cell.X + 10f, cell.Bottom + 4f);
    }

    /// <summary>
    /// Draws hero rigs holding an iron sword at several forge levels and enchant auras, in world units (begin the batch
    /// with the screen projection: one world unit per pixel inside <see cref="HeldRegion"/>).
    /// </summary>
    /// <param name="geom">Geometry batch.</param>
    /// <param name="art">Vector art library.</param>
    /// <param name="rules">Item rules.</param>
    /// <param name="time">Effect clock in seconds.</param>
    public static void DrawHeldGeometry(GeometryBatch geom, VectorArtLibrary art, ItemRules rules, float time)
    {
        ArgumentNullException.ThrowIfNull(geom);
        ArgumentNullException.ThrowIfNull(art);
        ArgumentNullException.ThrowIfNull(rules);
        if (art.DefaultCharacterRig is not { } rig)
        {
            return;
        }

        uint sword = rules.ItemCatalog.ResolveId("iron_sword");
        uint head = rules.ItemCatalog.ResolveId("iron_helmet");
        uint chest = rules.ItemCatalog.ResolveId("iron_chestplate");
        uint legs = rules.ItemCatalog.ResolveId("iron_leggings");
        uint feet = rules.ItemCatalog.ResolveId("iron_boots");
        if (!art.TryGetItem(sword, out CompiledItemVectorArt? swordArt))
        {
            return;
        }

        // As in pixel mode: one low-resolution pixel is the minimum stroke, and the effects run at medium quality.
        geom.MinLineThickness = 1f;
        geom.FillRectangle(HeldRegion, new ColorRgba(58, 92, 60, 255));
        for (int i = 0; i < s_held.Length; i++)
        {
            (byte level, EnchantAuraKind kind, byte lines, byte armourLevel, EnchantAuraKind armourKind, byte armourLines) = s_held[i];
            Vector2 foot = new(HeldRegion.X + (i * HeldCell) + (HeldCell * 0.42f), HeldRegion.Y + 92f);
            geom.FillCircle(foot + new Vector2(1f, 1f), 7f, new ColorRgba(0, 0, 0, 70), 12);
            // An armour-lines value of 255 marks plain armour; any other armour row also wears the iron set.
            bool armoured = armourLines > 0 || armourLevel > 0;
            byte armourGlow = armourLines is > 0 and <= 4 ? new EnchantGlow(armourLines, armourKind).Pack() : (byte)0;
            ArmorVfx armour = new(armourLevel, armourGlow, armourLevel, armourGlow, armourLevel, armourGlow, armourLevel, armourGlow);
            VisualEquipmentLoadout loadout = armoured
                ? new((ushort)head, (ushort)chest, (ushort)legs, (ushort)feet, (ushort)sword, level, new EnchantGlow(lines, kind).Pack(), armour)
                : new(0, 0, 0, 0, (ushort)sword, level, new EnchantGlow(lines, kind).Pack());
            VectorRigRenderer.DrawEntityRig(
                geom,
                rig,
                foot,
                Direction8.SouthEast,
                "idle",
                0.3f,
                isNormalized: false,
                equippedItem: swordArt,
                equipment: loadout,
                art: art,
                overlayTime: time + (i * 0.37f));
        }

        geom.MinLineThickness = 0f;
    }

    private static void DrawSlot(GeometryBatch geom, IVectorArtLibrary art, ItemRules rules, uint itemId, RectangleF rect, byte level, EnchantGlow glow, float time)
    {
        geom.FillRectangle(rect, UiPalette.SlotFill);
        geom.DrawRectangle(rect, ItemRarityColors.GetBorder(ItemRarityColors.GetRarity(rules, itemId)), 1.5f);
        if (art.TryGetItem(itemId, out CompiledItemVectorArt? itemArt))
        {
            Vector2 center = new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.46f));
            GearIcon.Draw(geom, itemArt, center, Icon, level, glow, time, GraphicsQuality.High);
        }
    }

    private static void DrawBadge(SpriteBatch sprites, BitmapFont numeric, RectangleF cell, byte level)
    {
        if (level == 0)
        {
            return;
        }

        string text = string.Create(CultureInfo.InvariantCulture, $"+{level}");
        float width = numeric.MeasureString(text).Width;
        Vector2 at = new(MathF.Floor(cell.Right - width - 4f), MathF.Floor(cell.Bottom - numeric.LineHeight - 2f));
        sprites.DrawOutlinedString(numeric, text, at, EnhancementTierStyles.Get(level).Accent, UiPalette.TextOutline, 1, 1f);
    }

    private static RectangleF LadderCell(int level, int row) => new(200f + (level * 96f), 52f + (row * 72f), Slot, Slot);

    private static RectangleF AuraCell(int kind, int lines) =>
        new(200f + (kind % 2 * 520f) + ((lines - 1) * 96f), 236f + (kind / 2 * 92f), Slot, Slot);

    private static RectangleF CombinedCell(int index) => new(200f + (index * 150f), 430f, Slot, Slot);

    private static RectangleF MotionCell(int index) => new(200f + (index * 120f), 560f, Slot, Slot);
}
