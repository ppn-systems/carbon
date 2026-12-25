// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Codex;
using Carbon.Abstractions.World;
using Carbon.Application.World.Entropy;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Creatures;
using Carbon.Data.Registry;
using Carbon.Economy;
using Carbon.Maps.Building.Structures;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Survival.Stamina;
using Microsoft.Extensions.Logging;
using Carbon.Abstractions.World.Sinks;
using Carbon.Maps.Props.Growth;
using Carbon.Progression.Skills;
using Carbon.Progression.Actors;
using Carbon.Progression.Config;
using Carbon.Progression.Races;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;

namespace Carbon.Application.World;

/// <summary>
/// Configuration, persistence, and runtime service dependencies required to construct an <see cref="AuthoritativeWorld"/>.
/// </summary>
public sealed record AuthoritativeWorldDependencies
{
    /// <summary>Gets the world zone identifier (e.g. <c>"skyhaven"</c>, <c>"overworld"</c>) (ADR-050).</summary>
    public required string WorldId { get; init; }

    /// <summary>Gets the ruleset classification of this world zone (ADR-050).</summary>
    public required WorldKind WorldKind { get; init; }

    /// <summary>Gets the terrain generator key (<c>"skyhaven"</c> or <c>"procedural"</c>) (ADR-050).</summary>
    public required string GeneratorKind { get; init; }

    /// <summary>Gets the procedural world seed (terrain only, never a gameplay roll).</summary>
    public required ulong WorldSeed { get; init; }

    /// <summary>Gets the tile size in world units.</summary>
    public required float TileSize { get; init; }

    /// <summary>Gets the macro terrain noise frequency.</summary>
    public required float Frequency { get; init; }

    /// <summary>Gets the fixed simulation tick rate in Hz.</summary>
    public required ushort TickRate { get; init; }

    /// <summary>Gets the chunk delta persistence store.</summary>
    public required IChunkDeltaStore ChunkDeltaStore { get; init; }

    /// <summary>Gets the character persistence store.</summary>
    public required ICharacterStore CharacterStore { get; init; }

    /// <summary>Gets the outbound packet sink.</summary>
    public required IWorldOutboundSink OutboundSink { get; init; }

    /// <summary>Gets the words a player-given waystone name may not contain (<c>chat.json</c>, ADR-126 D8).</summary>
    public required Carbon.Application.Chat.ChatProfanityMask? NameMask { get; init; }

    /// <summary>Gets the clock.</summary>
    public required TimeProvider Time { get; init; }

    /// <summary>Gets the survival needs tuning (<c>needs.json</c>).</summary>
    public required NeedsConfig NeedsConfig { get; init; }

    /// <summary>Gets the edible items catalog (<c>food.json</c>).</summary>
    public required FoodCatalog FoodCatalog { get; init; }

    /// <summary>Gets the data-driven economy (items, loot, currencies); without one the world has no trade and no loot.</summary>
    public required GameEconomy? Economy { get; init; }

    /// <summary>Gets the data-driven building catalog.</summary>
    public required StructureCatalog StructureCatalog { get; init; }

    /// <summary>Gets the monster catalog and spawning config.</summary>
    public required CreatureContent Creatures { get; init; }

    /// <summary>Gets the character progression tuning (<c>progression.json</c>).</summary>
    public required ProgressionConfig Progression { get; init; }

    /// <summary>Gets the trader sales store.</summary>
    public required ITraderStockStore TraderStock { get; init; }

    /// <summary>Gets the secret gameplay entropy source.</summary>
    public required GameplayEntropy Entropy { get; init; }

    /// <summary>Gets the status effect definitions (<c>status_effects.json</c>).</summary>
    public required StatusEffectCatalog StatusEffects { get; init; }

    /// <summary>Gets the stamina tuning (<c>stamina.json</c>).</summary>
    public required StaminaConfig Stamina { get; init; }

    /// <summary>Gets the diagnostics logger.</summary>
    public required ILogger Logger { get; init; }

    /// <summary>Gets the natural prop regrowth rules (<c>props.json</c>).</summary>
    public required PropRegrowthRules PropRegrowth { get; init; }

    /// <summary>Gets the playable races (<c>races.json</c>, ADR-042).</summary>
    public required RaceCatalog Races { get; init; }

    /// <summary>Gets the water movement and oxygen rules (<c>water.json</c>, ADR-032).</summary>
    public required WaterRules Water { get; init; }

    /// <summary>Gets what a harvested prop gives (<c>props.json</c> <c>harvest</c>).</summary>
    public required PropHarvestTable PropHarvest { get; init; }

    /// <summary>Gets the optional build/door permission repository.</summary>
    public required IBuildPermissionStore? BuildPermissions { get; init; }

    /// <summary>
    /// Gets whether nobody may build where everybody arrives: the Overworld's spawn, cave mouths and cave ladders. A
    /// server closes this ground; a local world for one player does not.
    /// </summary>
    public required bool ClosedArrivalGround { get; init; }

    /// <summary>Gets the build and door rights the worlds of one server share; a world alone makes its own.</summary>
    internal Construction.BuildRights SharedBuildRights { get; init; } = new();

    /// <summary>Gets the cooldowns of characters between worlds, shared by the worlds of one server.</summary>
    internal Combat.CooldownLedger SharedCooldowns { get; init; } = new();

    /// <summary>Gets the rift gold owed to members who were away, shared by the worlds of one server.</summary>
    internal Rift.RiftPayouts SharedRiftPayouts { get; init; } = new();

    /// <summary>Gets the optional daily bounty progress store (ADR-077).</summary>
    public required IBountyStore? BountyStore { get; init; }

    /// <summary>Gets the optional Codex &amp; Cosmetic Wardrobe store (ADR-079).</summary>
    public required ICodexStore? CodexStore { get; init; }

    /// <summary>Gets the optional treasure hunt store (ADR-088); without one hunts live only in this process.</summary>
    public required ITreasureHuntStore? TreasureStore { get; init; }

    /// <summary>Gets the rules of <c>farming.json</c> (ADR-103); without them there is no farming.</summary>
    public required Carbon.Maps.Farming.FarmingRules? Farming { get; init; }

    /// <summary>Gets the harvest odds of <c>farming_odds.json</c>.</summary>
    public required Carbon.Maps.Farming.FarmingOddsDocument? FarmingOdds { get; init; }

    /// <summary>Gets the farm plot store.</summary>
    public required IFarmPlotStore? FarmPlots { get; init; }

    /// <summary>Gets the challenge tower progress store (ADR-095); without one the tower is closed.</summary>
    public required ITowerStore? TowerStore { get; init; }

    /// <summary>Rift progress (ADR-106); <see langword="null"/> disables party rifts.</summary>
    public required IRiftStore? RiftStore { get; init; }

    /// <summary>Gets the optional shared cross-world Codex cache so zone transfers preserve state immediately (ADR-079).</summary>
    public CodexTransferCache? SharedCodexCache { get; init; }

    /// <summary>Gets the event switch the worlds of one server share (ADR-109); a world alone makes its own.</summary>
    public Seasons.SeasonSwitch SharedSeasonSwitch { get; init; } = new();

    /// <summary>Gets the count of character saves in flight, shared across worlds (the guild vault waits on it, ADR-085).</summary>
    internal Persistence.CharacterWriteLedger CharacterWrites { get; init; } = new();

    /// <summary>Gets the skill registry of <c>skills.json</c>.</summary>
    public required DefinitionRegistry<ushort, SkillDefinition> Skills { get; init; }

    /// <summary>Gets the friendly NPC catalog of <c>npcs.json</c>.</summary>
    public required NpcCatalog Npcs { get; init; }

    /// <summary>Gets the quest chain of <c>quests.json</c> (ADR-107).</summary>
    public required Carbon.Progression.Quests.QuestCatalog Quests { get; init; }

    /// <summary>Gets the weather rules of <c>weather.json</c> (ADR-091); without them the weather only changes on command.</summary>
    public required Carbon.Maps.Weather.WeatherRules? Weather { get; init; }

    /// <summary>Gets optional domain lifecycle observer invoked outside the world lock (ADR-069).</summary>
    public IWorldLifecycleObserver? LifecycleObserver { get; init; }

    /// <summary>Gets the optional shared cave entrance resolver (shared between overworld and matching cavern worlds).</summary>
    public Carbon.Maps.Caverns.CaveEntranceResolver? SharedCaveResolver { get; init; }

    /// <summary>Gets the optional shared daily bounty service (ADR-077).</summary>
    public Carbon.Application.Bounties.BountyService? SharedBountyService { get; init; }

    /// <summary>The bounty progress in memory, shared by the worlds that share <see cref="SharedBountyService"/>.</summary>
    internal Bounties.BountyProgressBook? SharedBountyProgress { get; init; }

    /// <summary>Gets whether this host runs in singleplayer mode (ADR-078).</summary>
    public required bool SingleplayerMode { get; init; }

    /// <summary>Gets the default game mode configured for singleplayer worlds (ADR-078).</summary>
    public required GameMode SingleplayerDefaultGameMode { get; init; }

    /// <summary>Gets the singleplayer cheats override that locks cheats on entry (ADR-078), or null for no cheats.</summary>
    public required Carbon.Abstractions.Permissions.ISingleplayerCheatsOverride? SingleplayerCheatsOverride { get; init; }

    /// <summary>Gets the role tracker that strips an unallowed Creative Mode (ADR-078), or null for no role check.</summary>
    public required Carbon.Abstractions.Permissions.IConnectionRoleTracker? RoleTracker { get; init; }

    /// <summary>Gets the doors a stopping server closes to newcomers.</summary>
    public required ShutdownDoors Doors { get; init; }
}
