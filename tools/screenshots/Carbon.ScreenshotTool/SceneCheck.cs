// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Session;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Social.Mail;
using Carbon.App.Hud.Windows;
using Carbon.App.Hud.Windows.Menus;
using Carbon.App.Hud.Windows.Stations;
using Carbon.App.Hud.Windows.Storage;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Items.Forge;
using Carbon.App.Gameplay.Automation;
using Carbon.App.Gameplay.PlayerTrade;
using Carbon.Items.Rift;
using Carbon.ScreenshotTool.Previews;

namespace Carbon.ScreenshotTool;

/// <summary>
/// What a world scenario asks to see, checked at the moment of the shot. The drivers stop waiting after a while, so a
/// window or a fight that never came would otherwise be saved as the plain world.
/// </summary>
internal static class SceneCheck
{
    /// <summary>Returns what is not on screen, or <see langword="null"/> when the scene is reached.</summary>
    /// <param name="words">The tool's own words.</param>
    /// <param name="options">What the client does by itself.</param>
    /// <param name="state">The HUD state.</param>
    /// <param name="session">The session.</param>
    /// <param name="chatOffer">Whether chat holds an open invitation.</param>
    /// <param name="windowReported">Whether a driver answers for the asked window.</param>
    public static string? Missing(ToolWords words, AutomationOptions options, HudState state, IWorldSession session, bool chatOffer, bool windowReported)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(session);
        if (words.CaptureScene.Length > 0)
        {
            return $"the '{words.CaptureScene}' screen: the client entered the world";
        }

        if (options.UiPreview is { } preview && !PreviewList.Knows(preview))
        {
            return $"unknown CARBON_UI_PREVIEW '{preview}'";
        }

        if (!windowReported && options.CaptureModal.Length > 0 && IsModalOpen(options.CaptureModal, state) is not true)
        {
            return $"the '{options.CaptureModal}' window";
        }

        return (options.OpenTrader, options.OpenFurnace) switch
        {
            (true, _) when session.Trading.ActiveTrader is null => "the trader window",
            (_, true) when session.Smelting.Active is null => "the furnace window",
            _ => MissingFromOthers(options, state, session, chatOffer),
        };
    }

    // The scenes that need the server or another player to answer.
    private static string? MissingFromOthers(AutomationOptions options, HudState state, IWorldSession session, bool chatOffer)
    {
        if (options.OpenRepair != RepairVenue.None && state.Windows.Current is not RepairWindow)
        {
            return "the repair window";
        }

        bool tradeShown = PlayerTradeCaptureAutomation.IsSceneShown(options.PlayerTradeAuto, state, session.PlayerTrade);
        MailWindow? mail = state.Windows.Current as MailWindow;
        bool mailShown = MailAutomation.IsSceneShown(options.MailAuto, mail?.Content, mail?.View ?? new MailViewState());
        bool partyShown = options.PartyCapture switch
        {
            null => true,
            "invite" => chatOffer,
            _ => state.Party is not null,
        };
        RiftView rift = session.Rift.View;
        bool riftShown = options.RiftCapture switch
        {
            null => true,
            "keeper" => rift is { Phase: RiftPhase.None, HasProgress: true } && state.Windows.Current is RiftWindow,
            "offer" => rift.Phase == RiftPhase.Offer,
            "room" => rift.IsRunning && rift.MonstersLeft > 0,
            "boss" => rift.IsRunning && rift.Room >= RiftRules.Rooms && rift.MonstersLeft > 0,
            "farewell" => rift.IsRunning && rift.Room >= RiftRules.Rooms && rift.MonstersLeft == 0,
            _ => rift.Phase == RiftPhase.Ended,
        };
        return !tradeShown ? "the player trade"
            : !mailShown ? "the mail window"
            : !partyShown ? "the party"
            : !riftShown ? "the rift moment"
            : null;
    }

    /// <summary>Gets whether <paramref name="modal"/> is a window this check can tell is open.</summary>
    public static bool KnowsModal(string modal) => IsModalOpen(modal, new HudState()) is not null;

    // sealed_chest is a notice over the world and the arena scenes of the tower a display over it. A window a driver stages is not listed: the driver answers for it.
    private static bool? IsModalOpen(string modal, HudState state) => modal switch
    {
        "settings" or "options" or "controls" or "audio" or "mods" => state.Windows.Current is SettingsWindow,
        "map" => state.Windows.Current is WorldMapWindow,
        "pets" => state.Windows.Current is PetsWindow,
        "quests" or "elder" => state.Windows.Current is QuestWindow,
        "inventory" or "character" or "skills" or "crafting" or "craft_bench" or "craft_cook" or "craft_brew" => state.Windows.Current is PlayerWindow,
        "repair" => state.Windows.Current is RepairWindow,
        "creative" => state.Windows.Current is PlayerWindow && state.IsCreativeMode,
        "vault" or "vault_log" or "vault_donate" => state.Windows.Current is GuildVaultWindow,
        "wheel" => state.Windows.Current is LuckyWheelWindow,
        "codex_compendium" or "codex_bestiary" or "codex_boss" or "codex_recipe" or "codex_new" or "codex_atlas"
            or "codex_balloon" or "codex_mine" or "codex_outpost" or "codex_unseen" or "codex_longest"
            or "codex_shaft" or "codex_underworld" or "codex_ascent"
            or "codex_glowcap" or "codex_shore" or "codex_crystal" or "codex_fire"
            or "codex_poisoned" or "codex_blessing" or "codex_hungry"
            or "codex_deep_atlas" => state.Windows.Current is CodexWindow,
        "scroll_shop" => state.Windows.Current is TradeWindow,
        "bounty" => state.Windows.Current is BountyBoardWindow,
        "inn_board" => state.Windows.Current is InnBoardWindow,
        "tower" or "tower_new" or "tower_high" or "tower_chosen" => state.Windows.Current is TowerWindow,
        "waystone" => state.Windows.Current is WaystoneWindow,
        "map_pins" or "map_far" or "map_panned" or "map_own" => state.Windows.Current is WorldMapWindow,
        "forge" or "gems" or "combine" => state.Windows.Current is ForgeWindow,
        "waystone_near" => state.Windows.Current is WaystoneWindow,
        "map_legend" or "map_ruins" => state.Windows.Current is WorldMapWindow { Map.ShowLegend: true },
        "skill_master" => state.Windows.Current is SkillMasterWindow,
        "build" or "build_station" or "build_furniture" => state.BuildPalette.IsOpen,
        "festival" => state.Windows.Current is FestivalWindow,
        "sealed_chest" or "tower_fight" or "tower_last" or "tower_rest" or "tower_chest" => true,
        _ => null,
    };
}
