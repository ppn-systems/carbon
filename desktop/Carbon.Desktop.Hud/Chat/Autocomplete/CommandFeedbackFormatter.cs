// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Commands;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Activities.Festivals;

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>
/// Formats server <see cref="CommandFeedbackCode"/> notifications into localized EN/VI chat text (ADR-065).
/// Every key is written as a literal string so static localization coverage checks verify 100% key usage.
/// </summary>
internal static class CommandFeedbackFormatter
{
    /// <summary>Formats a command feedback code and argument list using <see cref="GameText"/>.</summary>
    /// <param name="code">Feedback result code.</param>
    /// <param name="args">Positional language-neutral arguments.</param>
    /// <returns>Localized message for display in the chat log.</returns>
    internal static string Format(CommandFeedbackCode code, string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        string a0 = Arg(args, 0);
        string a1 = Arg(args, 1);
        string a2 = Arg(args, 2);
        string a3 = Arg(args, 3);

        return code switch
        {
            CommandFeedbackCode.UnknownCommand => GameText.Format("cmd.error.unknown_command", new TextArg("cmd", a0)),
            CommandFeedbackCode.PermissionDenied => GameText.Format("cmd.error.permission_denied", new TextArg("cmd", a0)),
            CommandFeedbackCode.InvalidSyntax => GameText.Format("cmd.error.invalid_syntax", new TextArg("usage", a0)),
            CommandFeedbackCode.InvalidArgument => GameText.Format("cmd.error.invalid_argument", new TextArg("value", a0), new TextArg("expected", LocalizeExpected(a1))),
            CommandFeedbackCode.PlayerNotFound => GameText.Format("cmd.error.player_not_found", new TextArg("name", a0)),
            CommandFeedbackCode.WorldNotFound => GameText.Format("cmd.error.world_not_found", new TextArg("world", a0)),
            CommandFeedbackCode.ItemNotFound => GameText.Format("cmd.error.item_not_found", new TextArg("item", a0)),
            CommandFeedbackCode.MonsterNotFound => GameText.Format("cmd.error.monster_not_found", new TextArg("monster", a0)),
            CommandFeedbackCode.EffectNotFound => GameText.Format("cmd.error.effect_not_found", new TextArg("effect", a0)),
            CommandFeedbackCode.EnchantNotFound => GameText.Format("cmd.error.enchant_not_found", new TextArg("enchant", a0)),
            CommandFeedbackCode.RoleNotFound => GameText.Format("cmd.error.role_not_found", new TextArg("role", a0)),
            CommandFeedbackCode.TargetHigherPriority => GameText.Format("cmd.error.target_higher_priority", new TextArg("target", a0)),
            CommandFeedbackCode.TradeFrozen => GameText.Get("cmd.error.trade_frozen"),
            CommandFeedbackCode.NotAvailableInZone => GameText.Format("cmd.error.not_available_in_zone", new TextArg("target", a0)),
            CommandFeedbackCode.LocateNotFound => GameText.Format("cmd.error.locate_not_found", new TextArg("target", a0)),
            CommandFeedbackCode.RateLimited => GameText.Get("cmd.error.rate_limited"),
            CommandFeedbackCode.TargetUnavailable => GameText.Format("cmd.error.target_unavailable", new TextArg("target", a0)),
            CommandFeedbackCode.EmptyActiveSlot => GameText.Get("cmd.error.empty_active_slot"),
            CommandFeedbackCode.ConsoleRequiresPlayer => GameText.Format("cmd.error.console_requires_player", new TextArg("usage", a0)),

            CommandFeedbackCode.Failed => GameText.Format("cmd.error.failed", new TextArg("cmd", a0)),
            CommandFeedbackCode.BanStepFailed => GameText.Format("cmd.error.ban_step_failed", new TextArg("account", a0), new TextArg("step", LocalizeBanStep(a1))),
            CommandFeedbackCode.AccountAmbiguous => GameText.Format("cmd.error.account_ambiguous", new TextArg("name", a0), new TextArg("account", a1)),
            CommandFeedbackCode.JourneyRefused => GameText.Format("cmd.error.journey_refused", new TextArg("player", a0), new TextArg("reason", LocalizeJourney(a1))),
            CommandFeedbackCode.CommandStarted => GameText.Format("cmd.started", new TextArg("cmd", a0)),

            CommandFeedbackCode.HelpHeader => GameText.Format("cmd.help.header", TextArg.Digits("page", a0), TextArg.Digits("total", a1), TextArg.Digits("count", a2)),
            CommandFeedbackCode.HelpEntry => GameText.Format("cmd.help.entry", new TextArg("usage", a0)),
            CommandFeedbackCode.Pos => GameText.Format("cmd.pos", new TextArg("player", a3), new TextArg("world", a0), new TextArg("x", a1), new TextArg("y", a2)),
            CommandFeedbackCode.Seed => GameText.Format("cmd.seed", new TextArg("seed", a0)),
            CommandFeedbackCode.List => GameText.Format("cmd.list", TextArg.Digits("count", a0), new TextArg("names", a1)),
            CommandFeedbackCode.TimeQuery => GameText.Format("cmd.time.query", new TextArg("time", a0), new TextArg("state", LocalizeState(a2))),
            CommandFeedbackCode.TimeSet => GameText.Format("cmd.time.set", new TextArg("time", a0)),
            CommandFeedbackCode.TimeFrozen => GameText.Format("cmd.time.frozen", new TextArg("state", LocalizeState(a0))),
            CommandFeedbackCode.WeatherSet => GameText.Format("cmd.weather.set", new TextArg("weather", LocalizeWeather(a0))),
            CommandFeedbackCode.Teleported => GameText.Format("cmd.teleported", new TextArg("player", a0), new TextArg("world", a1), new TextArg("x", a2), new TextArg("y", a3)),
            CommandFeedbackCode.Spawned => GameText.Format("cmd.spawned", new TextArg("player", a0), new TextArg("world", a1), new TextArg("x", a2), new TextArg("y", a3)),
            CommandFeedbackCode.ZoneTransferred => GameText.Format("cmd.zone_transferred", new TextArg("player", a0), new TextArg("world", a1)),
            CommandFeedbackCode.Located => GameText.Format("cmd.located", new TextArg("target", a0), new TextArg("x", a1), new TextArg("y", a2), TextArg.Digits("distance", a3)),
            CommandFeedbackCode.ItemGiven => GameText.Format("cmd.item_given", new TextArg("player", a0), new TextArg("item", GameText.ItemName(a1, a1)), TextArg.Digits("count", a2)),
            CommandFeedbackCode.InventoryCleared => GameText.Format("cmd.inventory_cleared", new TextArg("player", a0), TextArg.Digits("count", a1)),
            CommandFeedbackCode.CurrencyUpdated => GameText.Format("cmd.currency_updated", new TextArg("player", a0), new TextArg("currency", LocalizeCurrency(a1)), TextArg.Digits("amount", a2), TextArg.Digits("balance", a3)),
            CommandFeedbackCode.EquipmentRepaired => GameText.Format("cmd.equipment_repaired", new TextArg("player", a0), TextArg.Digits("count", a1)),
            CommandFeedbackCode.ItemEnchanted => GameText.Format("cmd.item_enchanted", new TextArg("player", a0), new TextArg("enchant", a1), new TextArg("rank", a2)),
            CommandFeedbackCode.MonsterSummoned => GameText.Format("cmd.monster_summoned", new TextArg("monster", GameText.MonsterName(a0, a0)), TextArg.Digits("count", a1)),
            CommandFeedbackCode.PlayerKilled => GameText.Format("cmd.player_killed", new TextArg("player", a0)),
            CommandFeedbackCode.MonstersCleared => GameText.Format("cmd.monsters_cleared", TextArg.Digits("count", a0)),
            CommandFeedbackCode.Healed => GameText.Format("cmd.healed", new TextArg("player", a0)),
            CommandFeedbackCode.Fed => GameText.Format("cmd.fed", new TextArg("player", a0)),
            CommandFeedbackCode.EffectApplied => GameText.Format("cmd.effect_applied", new TextArg("player", a0), new TextArg("effect", a1), TextArg.Digits("seconds", a2), TextArg.Digits("level", a3)),
            CommandFeedbackCode.EffectCleared => GameText.Format("cmd.effect_cleared", new TextArg("player", a0)),
            CommandFeedbackCode.XpGranted => GameText.Format("cmd.xp_granted", new TextArg("player", a0), TextArg.Digits("amount", a1), TextArg.Digits("level", a2)),
            CommandFeedbackCode.LevelSet => GameText.Format("cmd.level_set", new TextArg("player", a0), TextArg.Digits("level", a1)),
            CommandFeedbackCode.GodModeToggled => GameText.Format("cmd.god_mode_toggled", new TextArg("player", a0), new TextArg("state", LocalizeState(a1))),
            CommandFeedbackCode.PlayerMuted => GameText.Format("cmd.player_muted", new TextArg("player", a0), TextArg.Digits("seconds", a1)),
            CommandFeedbackCode.PlayerUnmuted => GameText.Format("cmd.player_unmuted", new TextArg("player", a0)),
            CommandFeedbackCode.PlayerKicked => string.IsNullOrWhiteSpace(a1)
                ? GameText.Format("cmd.player_kicked_no_reason", new TextArg("player", a0))
                : GameText.Format("cmd.player_kicked", new TextArg("player", a0), new TextArg("reason", a1)),
            CommandFeedbackCode.PlayerBanned => string.IsNullOrWhiteSpace(a1)
                ? GameText.Format("cmd.player_banned_no_reason", new TextArg("player", a0))
                : GameText.Format("cmd.player_banned", new TextArg("player", a0), new TextArg("reason", a1)),
            CommandFeedbackCode.PlayerUnbanned => GameText.Format("cmd.player_unbanned", new TextArg("account", a0)),
            CommandFeedbackCode.RoleUpdated => GameText.Format("cmd.role_updated", new TextArg("account", a0), new TextArg("role", a1)),
            CommandFeedbackCode.ConfigReloaded => GameText.Format("cmd.config_reloaded", new TextArg("version", a0)),
            CommandFeedbackCode.WorldSaved => GameText.Get("cmd.world_saved"),
            CommandFeedbackCode.ServerStopping => GameText.Get("cmd.server_stopping"),
            CommandFeedbackCode.MoonQuery => GameText.Format(
                "cmd.moon.query",
                TextArg.Digits("day", a0),
                new TextArg("moon", LocalizeMoon(a1)),
                new TextArg("mode", LocalizeMoonMode(a2))),
            CommandFeedbackCode.MoonSet => GameText.Format(
                "cmd.moon.set",
                new TextArg("moon", LocalizeMoon(a0)),
                new TextArg("mode", LocalizeMoonMode(a1))),
            CommandFeedbackCode.NightEventUpdated => GameText.Format(
                "cmd.event.set",
                new TextArg("event", LocalizeNightEvent(a0)),
                new TextArg("phase", LocalizeNightEventPhase(a1))),
            CommandFeedbackCode.ModList => a0 == "0"
                ? GameText.Get("cmd.mods.none")
                : GameText.Format("cmd.mods.list", TextArg.Digits("count", a0), new TextArg("mods", a1)),
            CommandFeedbackCode.ModScriptMessage => a0,
            CommandFeedbackCode.BountySummary => GameText.Get("cmd.bounty_summary"),
            CommandFeedbackCode.GameModeUpdated => GameText.Format("cmd.gamemode_updated", new TextArg("player", a0), new TextArg("mode", LocalizeGameMode(a1))),
            CommandFeedbackCode.SeasonSet => GameText.Format("cmd.season.set", new TextArg("season", SeasonNames.Of(a0))),
            CommandFeedbackCode.ReportSent => GameText.Format("cmd.report_sent", new TextArg("player", a0)),
            CommandFeedbackCode.ReportSelf => GameText.Get("cmd.report_self"),
            CommandFeedbackCode.ReportLimit => GameText.Format("cmd.report_limit", TextArg.Digits("limit", a0), TextArg.Digits("minutes", a1)),
            CommandFeedbackCode.None => string.Empty,
            _ => string.Empty,
        };
    }

    private static string LocalizeBanStep(string raw) => raw switch
    {
        CommandFeedbackTokens.BanFlag => GameText.Get("cmd.ban_step.flag"),
        CommandFeedbackTokens.BanConnections => GameText.Get("cmd.ban_step.connections"),
        CommandFeedbackTokens.BanSignIns => GameText.Get("cmd.ban_step.sign_ins"),
        _ => raw,
    };

    private static string LocalizeJourney(string raw) => raw switch
    {
        CommandFeedbackTokens.JourneyTower => GameText.Get("cmd.journey.tower"),
        CommandFeedbackTokens.JourneyRift => GameText.Get("cmd.journey.rift"),
        CommandFeedbackTokens.JourneyWar => GameText.Get("cmd.journey.war"),
        _ => raw,
    };

    private static string LocalizeGameMode(string raw) => raw switch
    {
        CommandFeedbackTokens.Creative => GameText.Get("gamemode.creative"),
        CommandFeedbackTokens.Survival => GameText.Get("gamemode.survival"),
        _ => raw,
    };

    private static string LocalizeMoon(string raw) => raw switch
    {
        "full" => GameText.Get("clock.moon.full"),
        "waning_gibbous" => GameText.Get("clock.moon.waning_gibbous"),
        "last_quarter" => GameText.Get("clock.moon.last_quarter"),
        "waning_crescent" => GameText.Get("clock.moon.waning_crescent"),
        "new" => GameText.Get("clock.moon.new"),
        "waxing_crescent" => GameText.Get("clock.moon.waxing_crescent"),
        "first_quarter" => GameText.Get("clock.moon.first_quarter"),
        "waxing_gibbous" => GameText.Get("clock.moon.waxing_gibbous"),
        _ => raw,
    };

    private static string LocalizeMoonMode(string raw) => raw switch
    {
        CommandFeedbackTokens.Manual => GameText.Get("cmd.moon.manual"),
        CommandFeedbackTokens.Auto => GameText.Get("cmd.moon.auto"),
        _ => raw,
    };

    private static string LocalizeNightEvent(string raw) => raw switch
    {
        CommandFeedbackTokens.BloodMoon => GameText.Get("cmd.event.blood_moon"),
        CommandFeedbackTokens.None => GameText.Get("cmd.event.none"),
        _ => raw,
    };

    private static string LocalizeNightEventPhase(string raw) => raw switch
    {
        CommandFeedbackTokens.Warning => GameText.Get("cmd.event.phase_warning"),
        CommandFeedbackTokens.Active => GameText.Get("cmd.event.phase_active"),
        CommandFeedbackTokens.None => GameText.Get("cmd.event.phase_none"),
        _ => raw,
    };

    private static string LocalizeState(string raw) => raw switch
    {
        CommandFeedbackTokens.On => GameText.Get("cmd.state.on"),
        CommandFeedbackTokens.Off => GameText.Get("cmd.state.off"),
        CommandFeedbackTokens.Frozen => GameText.Get("cmd.state.frozen"),
        CommandFeedbackTokens.Running => GameText.Get("cmd.state.running"),
        _ => raw,
    };

    private static string LocalizeWeather(string raw) => raw switch
    {
        CommandFeedbackTokens.Clear => GameText.Get("cmd.weather.clear"),
        CommandFeedbackTokens.Rain => GameText.Get("cmd.weather.rain"),
        CommandFeedbackTokens.Thunder => GameText.Get("cmd.weather.thunder"),
        _ => raw,
    };

    private static string LocalizeCurrency(string raw) => raw switch
    {
        CommandFeedbackTokens.Gold => GameText.Get("cmd.currency.gold"),
        CommandFeedbackTokens.Diamond => GameText.Get("cmd.currency.diamond"),
        _ => raw,
    };

    private static string LocalizeExpected(string raw) => raw switch
    {
        CommandFeedbackTokens.WholeNumber => GameText.Get("cmd.expected.integer"),
        CommandFeedbackTokens.Valid => GameText.Get("cmd.expected.valid"),
        CommandFeedbackTokens.LocateTarget => GameText.Get("cmd.expected.locate_target"),
        _ => raw,
    };

    private static string Arg(string[] args, int index) =>
        (uint)index < (uint)args.Length ? args[index] : string.Empty;
}
