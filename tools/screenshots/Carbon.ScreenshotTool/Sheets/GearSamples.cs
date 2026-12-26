// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Enchanting;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>The forge levels and enchant auras the gear sheets show (prompt #19).</summary>
internal static class GearSamples
{
    /// <summary>The clock the still pictures are drawn at (light sweeps of +7..+10 are mid-item).</summary>
    public const float StillTime = 0.7f;

    // Combined examples (item code, forge level, aura): +10/4 offense sword, +10/4 defense chest, +9/3 mixed bow,
    // +7/2 utility pickaxe, +5/1 offense blade, +10/4 mixed staff.
    public static readonly (string Item, byte Level, EnchantAuraKind Kind, byte Lines, string Label)[] Combined =
    [
        ("iron_sword", 10, EnchantAuraKind.Offense, 4, "+10 / 4 offense"),
        ("iron_chestplate", 10, EnchantAuraKind.Defense, 4, "+10 / 4 defense"),
        ("crystal_bow", 9, EnchantAuraKind.Mixed, 3, "+9 / 3 mixed"),
        ("crystal_pickaxe", 7, EnchantAuraKind.Utility, 2, "+7 / 2 utility"),
        ("ember_blade", 5, EnchantAuraKind.Offense, 1, "+5 / 1 offense"),
        ("crystal_staff", 10, EnchantAuraKind.Mixed, 4, "+10 / 4 mixed"),
    ];

    // Held sword: +0, +3, +6, +8, +10, then 4 offense / defense / utility lines at +0; then a hero in full iron armour
    // at +0, +10, +4 with 4 defense lines, and +8 with 3 mixed lines (the last value pair is the armour).
    public static readonly (byte Level, EnchantAuraKind Kind, byte Lines, byte ArmourLevel, EnchantAuraKind ArmourKind, byte ArmourLines)[] Held =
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
}
