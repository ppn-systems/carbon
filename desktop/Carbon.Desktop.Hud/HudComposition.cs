// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Hud;

/// <summary>
/// The orders the HUD is composed in: the draw lists <see cref="HudOverlayRenderer"/> walks in Z order. When any full-screen modal is open,
/// <see cref="MainHud"/> is hidden completely to keep the player focused on the modal workspace.
/// The <c>Window*Priority</c> lists say which open window is on top for each question, highest first.
/// </summary>
internal static class HudComposition
{
    private static readonly HudElement[] s_mainHud =
    [
        HudElement.UnderwaterVeil,
        HudElement.TargetFrame,
        HudElement.Clock, HudElement.Mail,
        HudElement.Minimap,
        HudElement.WayArrows,
        HudElement.PlayerFrame,
        HudElement.PlayerTargetFrame,
        HudElement.PetFrame,
        HudElement.Invitations,
        HudElement.TreasureTracker,
        HudElement.WorldBoss,
        HudElement.GuildWar,
        HudElement.QuestTracker,
        HudElement.Party,
        HudElement.PinnedRecipes,
        HudElement.BountyTracker,
        HudElement.Hotbar,
        HudElement.BuildPalette,
        HudElement.OxygenBar,
        HudElement.TowerRun,
        HudElement.RiftRun,
        HudElement.SkillBar,
        HudElement.InteractPrompt,
        HudElement.LevelUpBanner,
        HudElement.AchievementBanner,
        HudElement.WorldEventBanner,
        HudElement.DefenceBanner,
        HudElement.DuelBanner,
        HudElement.Chat,
        HudElement.Toasts,
        HudElement.StatusEffects,
    ];

    // Clocks and feeds, before the GPU resources are ensured. The pet frame pushes its toast before the feed steps, and
    // the mod sync banner makes room for the connection banner stepped before it.
    private static readonly HudElement[] s_stepOrder =
    [
        HudElement.PlayerFrame, HudElement.PetFrame, HudElement.Toasts, HudElement.WorldEventBanner, HudElement.ConnectionBanner,
        HudElement.ModAssetSyncBanner, HudElement.LevelUpBanner, HudElement.AchievementBanner, HudElement.PinnedRecipes, HudElement.DeathScreen,
    ];

    private static readonly HudElement[] s_worldReadOrder = [HudElement.TargetFrame, HudElement.PlayerTargetFrame];

    // After the column inset is applied; the skill bar starts under the status strip's last row.
    private static readonly HudElement[] s_layoutOrder = [
        HudElement.StatusEffects, HudElement.SkillBar, HudElement.QuestTracker, HudElement.BountyTracker, HudElement.DuelBanner, HudElement.RiftRun,
    ];

    private static readonly HudElement[] s_deathVeil = [HudElement.DeathVeil];

    private static readonly HudElement[] s_deathScreen = [HudElement.DeathScreen];

    private static readonly HudElement[] s_coveredNotices = [HudElement.Toasts];

    private static readonly HudElement[] s_connectionBanner = [HudElement.ConnectionBanner];

    private static readonly HudElement[] s_modAssetSyncBanner = [HudElement.ModAssetSyncBanner];

    private static readonly HudModalKind[] s_windowDrawPriority =
    [
        HudModalKind.Settings, HudModalKind.Player, HudModalKind.SkillMaster, HudModalKind.LuckyWheel, HudModalKind.Tower, HudModalKind.Festival, HudModalKind.Quests, HudModalKind.Rift, HudModalKind.Waystones, HudModalKind.Trade, HudModalKind.Repair,
        HudModalKind.Furnace, HudModalKind.Chest, HudModalKind.GuildVault, HudModalKind.Auction, HudModalKind.Mail, HudModalKind.PlayerTrade, HudModalKind.Forge, HudModalKind.Social, HudModalKind.BountyBoard, HudModalKind.Codex, HudModalKind.Pets, HudModalKind.WorldMap,
    ];

    // Settings and the player window close through their own chrome.
    private static readonly HudModalKind[] s_windowClosePriority =
    [
        HudModalKind.Forge, HudModalKind.SkillMaster, HudModalKind.LuckyWheel, HudModalKind.Tower, HudModalKind.Festival, HudModalKind.Quests, HudModalKind.Rift, HudModalKind.Waystones, HudModalKind.Trade, HudModalKind.Repair, HudModalKind.Furnace, HudModalKind.Chest, HudModalKind.GuildVault, HudModalKind.Auction, HudModalKind.Mail, HudModalKind.BountyBoard, HudModalKind.Codex, HudModalKind.Pets, HudModalKind.PlayerTrade, HudModalKind.Social, HudModalKind.WorldMap, HudModalKind.Player,
    ];

    // The windows whose whole input is HudWindow.HandlePointer; the others are driven by an interaction of the scene.
    private static readonly HudModalKind[] s_windowClickPriority =
    [
        HudModalKind.SkillMaster, HudModalKind.LuckyWheel, HudModalKind.Rift, HudModalKind.Waystones, HudModalKind.Tower, HudModalKind.Pets, HudModalKind.Quests,
        HudModalKind.Festival, HudModalKind.Codex,
    ];

    private static readonly HudModalKind[] s_windowContainsPriority =
    [
        HudModalKind.WorldMap, HudModalKind.Settings, HudModalKind.Player, HudModalKind.SkillMaster, HudModalKind.LuckyWheel, HudModalKind.Tower, HudModalKind.Festival, HudModalKind.Quests, HudModalKind.Rift, HudModalKind.Waystones, HudModalKind.Forge,
        HudModalKind.Trade, HudModalKind.Repair, HudModalKind.Furnace, HudModalKind.Chest, HudModalKind.GuildVault, HudModalKind.Auction, HudModalKind.Mail, HudModalKind.BountyBoard, HudModalKind.Codex, HudModalKind.Pets, HudModalKind.PlayerTrade, HudModalKind.Social,
    ];

    /// <summary>Gets which open window is drawn and takes the keyboard.</summary>
    internal static ReadOnlySpan<HudModalKind> WindowDrawPriority => s_windowDrawPriority;

    /// <summary>Gets which open window's close button is hit-tested.</summary>
    internal static ReadOnlySpan<HudModalKind> WindowClosePriority => s_windowClosePriority;

    /// <summary>Gets which open window's surface is hit-tested.</summary>
    internal static ReadOnlySpan<HudModalKind> WindowContainsPriority => s_windowContainsPriority;

    /// <summary>Gets the windows that need only the pointer, in the order a click is offered to them.</summary>
    internal static ReadOnlySpan<HudModalKind> WindowClickPriority => s_windowClickPriority;

    /// <summary>Gets the always-on HUD elements drawn over the world.</summary>
    internal static ReadOnlySpan<HudElement> MainHud => s_mainHud;

    /// <summary>Gets the order elements advance their clocks in.</summary>
    internal static ReadOnlySpan<HudElement> StepOrder => s_stepOrder;

    /// <summary>Gets the order elements read the world in.</summary>
    internal static ReadOnlySpan<HudElement> WorldReadOrder => s_worldReadOrder;

    /// <summary>Gets the order elements lay themselves out in.</summary>
    internal static ReadOnlySpan<HudElement> LayoutOrder => s_layoutOrder;

    /// <summary>Gets the veil drawn over everything while the player is dead, before <see cref="DeathScreen"/> (ADR-031).</summary>
    internal static ReadOnlySpan<HudElement> DeathVeil => s_deathVeil;

    /// <summary>Gets the death screen drawn on top of the veil while the player is dead (ADR-031).</summary>
    internal static ReadOnlySpan<HudElement> DeathScreen => s_deathScreen;

    /// <summary>
    /// Gets the notices drawn again over an open window or the death screen, which hide <see cref="MainHud"/>: a refusal
    /// must be readable while the player is still at the control that caused it.
    /// </summary>
    internal static ReadOnlySpan<HudElement> CoveredNotices => s_coveredNotices;

    /// <summary>Gets the server link banner, drawn last so neither a modal nor the death screen hides it.</summary>
    internal static ReadOnlySpan<HudElement> ConnectionBanner => s_connectionBanner;

    /// <summary>Gets the server resource-pack download progress banner, drawn above HUD and modals.</summary>
    internal static ReadOnlySpan<HudElement> ModAssetSyncBanner => s_modAssetSyncBanner;
}
