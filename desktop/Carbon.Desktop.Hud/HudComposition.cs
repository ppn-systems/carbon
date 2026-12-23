// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud;

/// <summary>
/// The draw lists <see cref="HudOverlayRenderer"/> walks in Z order. When any full-screen modal is open,
/// <see cref="MainHud"/> is hidden completely to keep the player focused on the modal workspace.
/// </summary>
internal static class HudComposition
{
    private static readonly HudElement[] s_mainHud =
    [
        HudElement.UnderwaterVeil,
        HudElement.TargetFrame,
        HudElement.Clock, HudElement.Mail,
        HudElement.Minimap,
        HudElement.PlayerTargetFrame,
        HudElement.PetFrame,
        HudElement.TradeInvite,
        HudElement.DuelNotice,
        HudElement.TreasureTracker,
        HudElement.WorldBoss,
        HudElement.GuildWar,
        HudElement.QuestTracker,
        HudElement.Party,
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
        HudElement.Chat,
        HudElement.Toasts,
        HudElement.StatusEffects,
    ];

    private static readonly HudElement[] s_deathVeil = [HudElement.DeathVeil];

    private static readonly HudElement[] s_deathScreen = [HudElement.DeathScreen];

    private static readonly HudElement[] s_coveredNotices = [HudElement.Toasts];

    private static readonly HudElement[] s_connectionBanner = [HudElement.ConnectionBanner];

    private static readonly HudElement[] s_modAssetSyncBanner = [HudElement.ModAssetSyncBanner];

    /// <summary>Gets the always-on HUD elements drawn over the world.</summary>
    internal static ReadOnlySpan<HudElement> MainHud => s_mainHud;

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
