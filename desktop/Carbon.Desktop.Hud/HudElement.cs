// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud;

/// <summary>A screen-space element that <see cref="HudOverlayRenderer"/> draws through a <see cref="HudComposition"/> list.</summary>
internal enum HudElement : byte
{
    /// <summary>Locked or aimed monster target frame (top centre).</summary>
    TargetFrame,

    /// <summary>Day/night clock (server world time) at the top of the right-hand column.</summary>
    Clock,

    /// <summary>Radar minimap (when enabled in the settings).</summary>
    Minimap,

    /// <summary>Vitals and the nine-slot hotbar (bottom centre).</summary>
    Hotbar,

    /// <summary>Class skill bar (right edge).</summary>
    SkillBar,

    /// <summary>Fading notification toasts.</summary>
    Toasts,

    /// <summary>The top-right status effect strip and its details panel (ADR-029).</summary>
    StatusEffects,

    /// <summary>Dark veil over the world while the player is dead (ADR-031).</summary>
    DeathVeil,

    /// <summary>The death screen panel: title, killer, gold lost and the Respawn button (ADR-031).</summary>
    DeathScreen,

    /// <summary>The interact-key prompt over its one target (doors, traders, forges, ground drops).</summary>
    InteractPrompt,

    /// <summary>The underwater post-filter over the world, under the rest of the HUD (ADR-032).</summary>
    UnderwaterVeil,

    /// <summary>The oxygen bar above the vitals while diving (ADR-032).</summary>
    OxygenBar,

    /// <summary>Architect Build Palette bar above the hotbar (<c>[B]</c>, ADR-046).</summary>
    BuildPalette,

    /// <summary>The player target frame at the top left (ADR-059).</summary>
    PlayerTargetFrame,

    /// <summary>The invitation cards above the minimap: trade (ADR-059), duel (ADR-084) and party (ADR-101).</summary>
    Invitations,

    /// <summary>The banner of a running duel at the top centre, its calls and its ending (ADR-084).</summary>
    DuelBanner,

    /// <summary>The active pet's frame at the top left (ADR-104).</summary>
    PetFrame,

    /// <summary>The guild war panel at the top centre (ADR-097).</summary>
    GuildWar,

    /// <summary>The party frame on the left (ADR-101).</summary>
    Party,

    /// <summary>The chat panel at the bottom-left (ADR-058).</summary>
    Chat,

    /// <summary>The level-up banner at the top centre with the points to spend.</summary>
    LevelUpBanner,

    /// <summary>Top-centre banner announcing nocturnal world events such as Blood Moon (ADR-068).</summary>
    WorldEventBanner,

    /// <summary>The server link banner at the top centre while reconnecting, offline or signed out.</summary>
    ConnectionBanner,

    /// <summary>Top-centre banner showing active server resource-pack download progress (ADR-071).</summary>
    ModAssetSyncBanner,

    /// <summary>Compact tracker below the right-hand column showing active daily bounties (ADR-077).</summary>
    BountyTracker,

    /// <summary>The current quest of the chain (ADR-107).</summary>
    QuestTracker,

    /// <summary>The pinned recipes, under the quest card.</summary>
    PinnedRecipes,

    /// <summary>The running treasure hunt (ADR-088).</summary>
    TreasureTracker,

    /// <summary>The challenge tower run display at the top centre (ADR-095).</summary>
    TowerRun,

    /// <summary>The run display of a party rift (ADR-106).</summary>
    RiftRun,

    /// <summary>Top-centre display of a base defence battle and its result (ADR-096).</summary>
    DefenceBanner,

    /// <summary>The scheduled world boss card in the right-hand column (ADR-102).</summary>
    WorldBoss,

    /// <summary>The envelope beside the clock while unopened letters wait (ADR-110).</summary>
    Mail,

    /// <summary>The banner of an achievement just earned (ADR-108).</summary>
    AchievementBanner,

    /// <summary>The arrows at the screen edge to the quest mark (ADR-122).</summary>
    WayArrows,

    /// <summary>The local player's frame at the head of the left column.</summary>
    PlayerFrame,
}
