// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Hud;

/// <summary>The full-screen HUD modal that is drawn, in the dispatch's draw priority order.</summary>
public enum HudModalKind
{
    /// <summary>No modal.</summary>
    None = 0,

    /// <summary>Settings window.</summary>
    Settings,

    /// <summary>Unified player window (Inventory, Character, Crafting, Skills).</summary>
    Player,

    /// <summary>Trader window.</summary>
    Trade,

    /// <summary>Repair window.</summary>
    Repair,

    /// <summary>Forge (anvil) window.</summary>
    Forge,

    /// <summary>Expanded world map.</summary>
    WorldMap,

    /// <summary>The furnace window (ADR-053).</summary>
    Furnace,

    /// <summary>The storage chest window (ADR-072).</summary>
    Chest,

    /// <summary>The player-to-player trade window (ADR-059).</summary>
    PlayerTrade,

    /// <summary>The Social hub modal: friends, guild, directory, invites, blocked (ADR-060, ADR-066).</summary>
    Social,

    /// <summary>The Daily Bounty Board modal (ADR-077).</summary>
    BountyBoard,

    /// <summary>The Codex &amp; Cosmetic Wardrobe modal (ADR-079).</summary>
    Codex,

    /// <summary>The Skill Master NPC timed training modal (ADR-080).</summary>
    SkillMaster,

    /// <summary>The Fortune Teller's Lucky Wheel prize spinner modal (ADR-082).</summary>
    LuckyWheel,

    /// <summary>The guild vault window (ADR-085).</summary>
    GuildVault,

    /// <summary>The Tower Keeper's challenge tower window (ADR-095).</summary>
    Tower,

    /// <summary>The quest book, also the elder's dialogue (ADR-107).</summary>
    Quests,

    /// <summary>The party rift window: the offer and the result (ADR-106).</summary>
    Rift,

    /// <summary>The auction house window (ADR-086).</summary>
    Auction,

    /// <summary>The pet window (ADR-104).</summary>
    Pets,

    /// <summary>The mail window (ADR-110).</summary>
    Mail,

    /// <summary>The festival keeper's shop (ADR-109).</summary>
    Festival,

    /// <summary>The destinations of a waystone (ADR-126).</summary>
    Waystones,
}
