// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Commands.S2C;

namespace Carbon.Contracts.Social.Commands;

/// <summary>
/// Language-neutral result codes returned in <see cref="CommandFeedbackEvent"/> (ADR-065).
/// The client formats each code and its arguments into localized text.
/// </summary>
public enum CommandFeedbackCode : byte
{
    /// <summary>Unset placeholder; ignored.</summary>
    None = 0,

    // ── Errors (1–39) ────────────────────────────────────────────────────────

    /// <summary>Command name did not match any registered command. Args: <c>[name]</c>.</summary>
    UnknownCommand = 1,

    /// <summary>Caller lacks the required permission node. Args: <c>[command]</c>.</summary>
    PermissionDenied = 2,

    /// <summary>Invalid argument count or syntax. Args: <c>[usage]</c>.</summary>
    InvalidSyntax = 3,

    /// <summary>One argument failed validation. Args: <c>[value, expected]</c>.</summary>
    InvalidArgument = 4,

    /// <summary>Target player or account was not found. Args: <c>[name]</c>.</summary>
    PlayerNotFound = 5,

    /// <summary>Target world identifier does not exist. Args: <c>[worldId]</c>.</summary>
    WorldNotFound = 6,

    /// <summary>Item code or id does not exist. Args: <c>[item]</c>.</summary>
    ItemNotFound = 7,

    /// <summary>Monster identifier does not exist. Args: <c>[monster]</c>.</summary>
    MonsterNotFound = 8,

    /// <summary>Status effect key does not exist. Args: <c>[effect]</c>.</summary>
    EffectNotFound = 9,

    /// <summary>Enchantment key or id does not exist. Args: <c>[enchant]</c>.</summary>
    EnchantNotFound = 10,

    /// <summary>Role identifier does not exist in <c>roles.json</c>. Args: <c>[role]</c>.</summary>
    RoleNotFound = 11,

    /// <summary>Target outranks or equals caller priority. Args: <c>[target]</c>.</summary>
    TargetHigherPriority = 12,

    /// <summary>Inventory is locked while a player trade is active. Args: none.</summary>
    TradeFrozen = 13,

    /// <summary>Command or target feature is unavailable in this world zone. Args: <c>[target]</c>.</summary>
    NotAvailableInZone = 14,

    /// <summary>No matching biome/POI/boss lair was found within search range. Args: <c>[target]</c>.</summary>
    LocateNotFound = 15,

    /// <summary>Caller exceeded command execution rate limit. Args: none.</summary>
    RateLimited = 16,

    /// <summary>Target player cannot receive the requested action in their current state. Args: <c>[target]</c>.</summary>
    TargetUnavailable = 17,

    /// <summary>No held/selected item exists in the active slot. Args: none.</summary>
    EmptyActiveSlot = 18,

    /// <summary>No console target was given where a player is required. Args: <c>[usage]</c>.</summary>
    ConsoleRequiresPlayer = 19,

    /// <summary>The command could not be carried out; the server's log has the reason (ADR-137). Args: <c>[command]</c>.</summary>
    Failed = 20,

    /// <summary>A step of <c>/ban</c> failed, the others ran (ADR-137). Args: <c>[account, stepToken]</c>.</summary>
    BanStepFailed = 21,

    /// <summary>
    /// The name is an account and also the hero of another account, so nothing was changed (ADR-137).
    /// Args: <c>[name, otherAccount]</c>.
    /// </summary>
    AccountAmbiguous = 22,

    /// <summary>A journey an operator ordered was refused (ADR-137). Args: <c>[player, reasonToken]</c>.</summary>
    JourneyRefused = 23,

    // ── Info & Confirmations (40–120) ────────────────────────────────────────

    /// <summary>Header line for <c>/help</c> command listing. Args: <c>[page, totalPages, count]</c>.</summary>
    HelpHeader = 40,

    /// <summary>Single command entry for <c>/help</c>. Args: <c>[usage]</c>.</summary>
    HelpEntry = 41,

    /// <summary>Player coordinates readout. Args: <c>[worldId, tileX, tileY, player]</c>.</summary>
    Pos = 42,

    /// <summary>World seed readout. Args: <c>[seed]</c>.</summary>
    Seed = 43,

    /// <summary>Online player roster summary. Args: <c>[count, names]</c>.</summary>
    List = 44,

    /// <summary>Current day time readout. Args: <c>[hhMm, hourNumeric, frozenState]</c>.</summary>
    TimeQuery = 45,

    /// <summary>World time updated. Args: <c>[hhMm]</c>.</summary>
    TimeSet = 46,

    /// <summary>Time freeze toggled. Args: <c>[state]</c> (<c>frozen</c> or <c>running</c>).</summary>
    TimeFrozen = 47,

    /// <summary>World weather updated. Args: <c>[weather, seconds]</c>.</summary>
    WeatherSet = 48,

    /// <summary>Player teleported to coordinates. Args: <c>[player, worldId, x, y]</c>.</summary>
    Teleported = 49,

    /// <summary>Player moved to world spawn. Args: <c>[player, worldId, x, y]</c>.</summary>
    Spawned = 50,

    /// <summary>Player transferred to another world zone. Args: <c>[player, worldId]</c>.</summary>
    ZoneTransferred = 51,

    /// <summary>Nearest feature located. Args: <c>[target, x, y, distanceTiles]</c>.</summary>
    Located = 52,

    /// <summary>Items added to player inventory. Args: <c>[player, itemCode, count]</c>.</summary>
    ItemGiven = 53,

    /// <summary>Player inventory items cleared. Args: <c>[player, clearedSlots]</c>.</summary>
    InventoryCleared = 54,

    /// <summary>Player currency balance changed. Args: <c>[player, currency, amount, newBalance]</c>.</summary>
    CurrencyUpdated = 55,

    /// <summary>Equipment durability restored. Args: <c>[player, repairedSlots]</c>.</summary>
    EquipmentRepaired = 56,

    /// <summary>Item enchanted. Args: <c>[player, enchantKey, rank]</c>.</summary>
    ItemEnchanted = 57,

    /// <summary>Monsters spawned. Args: <c>[monsterId, count, level]</c>.</summary>
    MonsterSummoned = 58,

    /// <summary>Player eliminated via command. Args: <c>[player]</c>.</summary>
    PlayerKilled = 59,

    /// <summary>Nearby/world monsters cleared. Args: <c>[removedCount]</c>.</summary>
    MonstersCleared = 60,

    /// <summary>Player vitals restored. Args: <c>[player]</c>.</summary>
    Healed = 61,

    /// <summary>Player hunger/rest restored. Args: <c>[player]</c>.</summary>
    Fed = 62,

    /// <summary>Status effect applied. Args: <c>[player, effectKey, seconds, level]</c>.</summary>
    EffectApplied = 63,

    /// <summary>Status effect(s) cleared. Args: <c>[player, effectKey]</c>.</summary>
    EffectCleared = 64,

    /// <summary>Experience points granted. Args: <c>[player, amount, newLevel]</c>.</summary>
    XpGranted = 65,

    /// <summary>Player level explicitly set. Args: <c>[player, level]</c>.</summary>
    LevelSet = 66,

    /// <summary>God mode invulnerability toggled. Args: <c>[player, enabled]</c>.</summary>
    GodModeToggled = 67,

    /// <summary>Player chat muted. Args: <c>[player, seconds]</c>.</summary>
    PlayerMuted = 68,

    /// <summary>Player chat unmuted. Args: <c>[player]</c>.</summary>
    PlayerUnmuted = 69,

    /// <summary>Player disconnected from server. Args: <c>[player, reason]</c>.</summary>
    PlayerKicked = 70,

    /// <summary>Account banned and disconnected if online. Args: <c>[player, reason]</c>.</summary>
    PlayerBanned = 71,

    /// <summary>Account unbanned. Args: <c>[account]</c>.</summary>
    PlayerUnbanned = 72,

    /// <summary>Account RBAC role updated. Args: <c>[account, roleId]</c>.</summary>
    RoleUpdated = 73,

    /// <summary>Server configuration and RBAC roles reloaded. Args: <c>[manifestVersion]</c>.</summary>
    ConfigReloaded = 74,

    /// <summary>Dirty world state saved to persistence. Args: none.</summary>
    WorldSaved = 75,

    /// <summary>Graceful server shutdown initiated. Args: none.</summary>
    ServerStopping = 76,

    /// <summary>Current lunar day and moon phase readout. Args: <c>[dayNumber, moonToken, modeToken]</c>.</summary>
    MoonQuery = 77,

    /// <summary>Lunar phase override updated. Args: <c>[moonToken, modeToken]</c>.</summary>
    MoonSet = 78,

    /// <summary>Active or upcoming night event updated. Args: <c>[eventToken, phaseToken]</c>.</summary>
    NightEventUpdated = 79,

    /// <summary>Installed and active community mod pack list (ADR-069). Args: <c>[count, modsCsv]</c>.</summary>
    ModList = 80,

    /// <summary>Custom output line emitted by a sandboxed community mod script command (ADR-069). Args: <c>[message]</c>.</summary>
    ModScriptMessage = 81,

    /// <summary>Daily bounty board summary readout. Args: <c>[dayNumber, summaryToken]</c>.</summary>
    BountySummary = 82,

    /// <summary>Player gameplay mode updated (<c>/gamemode</c>). Args: <c>[player, modeToken]</c>.</summary>
    GameModeUpdated = 83,

    /// <summary>A long command has begun; its answer follows (ADR-137). Args: <c>[command]</c>.</summary>
    CommandStarted = 84,

    /// <summary>The seasonal event was switched (ADR-109 D6). Args: the season code, <c>off</c> or <c>auto</c>.</summary>
    SeasonSet = 96,

    /// <summary>A report was written for the moderators (<c>/report</c>). Args: <c>[player]</c>.</summary>
    ReportSent = 97,

    /// <summary>A player cannot report themselves. Args: none.</summary>
    ReportSelf = 98,

    /// <summary>The reporter has used the reports of the last ten minutes. Args: <c>[limit, minutes]</c>.</summary>
    ReportLimit = 99,
}
