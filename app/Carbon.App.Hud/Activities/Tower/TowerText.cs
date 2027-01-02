// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Ui.Skin;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Activities.Tower;

/// <summary>The words and colours the tower window picks by what it shows.</summary>
internal static class TowerText
{
    /// <summary>Gets the key of the word for monsters of <paramref name="level"/> against a hero of <paramref name="stage"/>.</summary>
    public static string DifficultyKey(int level, int stage) => (level - stage) switch
    {
        <= -5 => "tower.window.easy",
        <= 2 => "tower.window.even",
        <= 10 => "tower.window.hard",
        _ => "tower.window.deadly",
    };

    public static ColorRgba DifficultyColor(int level, int stage) => (level - stage) switch
    {
        <= -5 => UiPalette.SuccessText,
        <= 2 => UiPalette.TextPrimary,
        <= 10 => UiPalette.HungerFill,
        _ => UiPalette.DangerText,
    };

    public static string ErrorKey(TowerError error) => error switch
    {
        TowerError.OutOfRange => "tower.error.out_of_range",
        TowerError.Full => "tower.error.full",
        TowerError.FloorLocked => "tower.error.floor_locked",
        TowerError.NothingWaiting => "tower.error.nothing_waiting",
        TowerError.NotResting => "tower.error.not_resting",
        TowerError.InventoryFull => "tower.error.inventory_full",
        TowerError.WalletCapReached => "tower.error.wallet_cap",
        TowerError.BagFrozen => "tower.error.bag_frozen",
        TowerError.Unavailable => "tower.error.unavailable",
        TowerError.InvalidRequest or TowerError.None or _ => "tower.error.invalid",
    };
}
