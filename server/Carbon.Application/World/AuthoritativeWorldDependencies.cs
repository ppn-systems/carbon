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

namespace Carbon.Application.World;

/// <summary>
/// Configuration, persistence, and runtime service dependencies required to construct an <see cref="AuthoritativeWorld"/>.
/// </summary>
public sealed record AuthoritativeWorldDependencies
{
    /// <summary>Gets the world zone identifier (e.g. <c>"skyhaven"</c>, <c>"overworld"</c>) (ADR-050).</summary>
    public string WorldId { get; init; } = "overworld";

    /// <summary>Gets the ruleset classification of this world zone (ADR-050).</summary>
    public WorldKind WorldKind { get; init; } = WorldKind.Overworld;

    /// <summary>Gets the terrain generator key (<c>"skyhaven"</c> or <c>"procedural"</c>) (ADR-050).</summary>
    public string GeneratorKind { get; init; } = "procedural";

    /// <summary>Gets the procedural world seed (terrain only, never a gameplay roll).</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Gets the tile size in world units.</summary>
    public float TileSize { get; init; } = 32f;

    /// <summary>Gets the macro terrain noise frequency.</summary>
    public float Frequency { get; init; } = 0.0008f;

    /// <summary>Gets the fixed simulation tick rate in Hz.</summary>
    public ushort TickRate { get; init; } = 30;

    /// <summary>Gets the chunk delta persistence store.</summary>
    public required IChunkDeltaStore ChunkDeltaStore { get; init; }

    /// <summary>Gets the character persistence store.</summary>
    public required ICharacterStore CharacterStore { get; init; }

    /// <summary>Gets the outbound packet sink.</summary>
    public required IWorldOutboundSink OutboundSink { get; init; }

    /// <summary>Gets the words a player-given waystone name may not contain (<c>chat.json</c>, ADR-126 D8).</summary>
    public Carbon.Application.Chat.ChatProfanityMask? NameMask { get; init; }

    /// <summary>Gets the optional time provider.</summary>
    public TimeProvider? Time { get; init; }

    /// <summary>Gets the optional survival needs tuning (<c>needs.json</c>).</summary>
    public NeedsConfig? NeedsConfig { get; init; }

    /// <summary>Gets the optional edible items catalog (<c>food.json</c>).</summary>
    public FoodCatalog? FoodCatalog { get; init; }

    /// <summary>Gets the optional data-driven economy (items, loot, currencies).</summary>
    public GameEconomy? Economy { get; init; }

    /// <summary>Gets the optional data-driven building catalog.</summary>
    public StructureCatalog? StructureCatalog { get; init; }

    /// <summary>Gets the optional monster catalog and spawning config.</summary>
    public CreatureContent? Creatures { get; init; }

    /// <summary>Gets the optional character progression tuning (<c>progression.json</c>).</summary>
    public ProgressionConfig? Progression { get; init; }

    /// <summary>Gets the optional trader sales store.</summary>
    public ITraderStockStore? TraderStock { get; init; }

    /// <summary>Gets the optional secret gameplay entropy source.</summary>
    public GameplayEntropy? Entropy { get; init; }

    /// <summary>Gets the optional status effect definitions (<c>status_effects.json</c>).</summary>
    public StatusEffectCatalog? StatusEffects { get; init; }

    /// <summary>Gets the optional stamina tuning (<c>stamina.json</c>).</summary>
    public StaminaConfig? Stamina { get; init; }

    /// <summary>Gets the optional diagnostics logger.</summary>
    public ILogger? Logger { get; init; }

    /// <summary>Gets the optional natural prop regrowth rules (<c>props.json</c>).</summary>
    public PropRegrowthRules? PropRegrowth { get; init; }

    /// <summary>Gets the optional build/door permission repository.</summary>
    public IBuildPermissionStore? BuildPermissions { get; init; }

    /// <summary>
    /// Gets whether nobody may build where everybody arrives: the Overworld's spawn, cave mouths and cave ladders. A
    /// server closes this ground; a local world for one player does not.
    /// </summary>
    public bool ClosedArrivalGround { get; init; }

    /// <summary>Gets the build and door rights the worlds of one server share; a world alone makes its own.</summary>
    internal Construction.BuildRights? SharedBuildRights { get; init; }

    /// <summary>Gets the cooldowns of characters between worlds, shared by the worlds of one server.</summary>
    internal Combat.CooldownLedger? SharedCooldowns { get; init; }

    /// <summary>Gets the rift gold owed to members who were away, shared by the worlds of one server.</summary>
    internal Rift.RiftPayouts? SharedRiftPayouts { get; init; }

    /// <summary>Gets the optional daily bounty progress store (ADR-077).</summary>
    public IBountyStore? BountyStore { get; init; }

    /// <summary>Gets the optional Codex &amp; Cosmetic Wardrobe store (ADR-079).</summary>
    public ICodexStore? CodexStore { get; init; }

    /// <summary>Gets the optional treasure hunt store (ADR-088); without one hunts live only in this process.</summary>
    public ITreasureHuntStore? TreasureStore { get; init; }

    /// <summary>Gets the rules of <c>farming.json</c> (ADR-103); without them there is no farming.</summary>
    public Carbon.Maps.Farming.FarmingRules? Farming { get; init; }

    /// <summary>Gets the harvest odds of <c>farming_odds.json</c>.</summary>
    public Carbon.Maps.Farming.FarmingOddsDocument? FarmingOdds { get; init; }

    /// <summary>Gets the farm plot store.</summary>
    public IFarmPlotStore? FarmPlots { get; init; }

    /// <summary>Gets the challenge tower progress store (ADR-095); without one the tower is closed.</summary>
    public ITowerStore? TowerStore { get; init; }

    /// <summary>Rift progress (ADR-106); <see langword="null"/> disables party rifts.</summary>
    public IRiftStore? RiftStore { get; init; }

    /// <summary>Gets the optional shared cross-world Codex cache so zone transfers preserve state immediately (ADR-079).</summary>
    public CodexTransferCache? SharedCodexCache { get; init; }

    /// <summary>Gets the event switch the worlds of one server share (ADR-109); a world alone makes its own.</summary>
    public Seasons.SeasonSwitch? SharedSeasonSwitch { get; init; }

    /// <summary>Gets the count of character saves in flight, shared across worlds (the guild vault waits on it, ADR-085).</summary>
    internal Persistence.CharacterWriteLedger? CharacterWrites { get; init; }

    /// <summary>Gets the optional skill registry loaded from <c>skills.json</c> (defaults to embedded).</summary>
    public DefinitionRegistry<ushort, SkillDefinition>? Skills { get; init; }

    /// <summary>Gets the optional friendly NPC catalog loaded from <c>npcs.json</c> (defaults to embedded).</summary>
    public NpcCatalog? Npcs { get; init; }

    /// <summary>Gets the optional quest chain loaded from <c>quests.json</c> (defaults to embedded, ADR-107).</summary>
    public Carbon.Progression.Quests.QuestCatalog? Quests { get; init; }

    /// <summary>Gets the weather rules of <c>weather.json</c> (ADR-091); without them the weather only changes on command.</summary>
    public Carbon.Maps.Weather.WeatherRules? Weather { get; init; }

    /// <summary>Gets optional domain lifecycle observer invoked outside the world lock (ADR-069).</summary>
    public IWorldLifecycleObserver? LifecycleObserver { get; init; }

    /// <summary>Gets the optional shared cave entrance resolver (shared between overworld and matching cavern worlds).</summary>
    public Carbon.Maps.Caverns.CaveEntranceResolver? SharedCaveResolver { get; init; }

    /// <summary>Gets the optional shared daily bounty service (ADR-077).</summary>
    public Carbon.Application.Bounties.BountyService? SharedBountyService { get; init; }

    /// <summary>The bounty progress in memory, shared by the worlds that share <see cref="SharedBountyService"/>.</summary>
    internal Bounties.BountyProgressBook? SharedBountyProgress { get; init; }

    /// <summary>Gets whether this host runs in singleplayer mode (ADR-078).</summary>
    public bool SingleplayerMode { get; init; }

    /// <summary>Gets the default game mode configured for singleplayer worlds (ADR-078).</summary>
    public GameMode SingleplayerDefaultGameMode { get; init; } = GameMode.Survival;

    /// <summary>Gets the optional singleplayer cheats override used to enforce cheat-lock on entry (ADR-078).</summary>
    public Carbon.Abstractions.Permissions.ISingleplayerCheatsOverride? SingleplayerCheatsOverride { get; init; }

    /// <summary>Gets the optional RBAC connection role tracker used to strip unauthorized Creative traits (ADR-078).</summary>
    public Carbon.Abstractions.Permissions.IConnectionRoleTracker? RoleTracker { get; init; }

    /// <summary>Gets the doors a stopping server closes to newcomers.</summary>
    public ShutdownDoors Doors { get; init; } = new();
}
