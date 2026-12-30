// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Application.Data.Stores.World;
using Carbon.Application.World.Core.Text;
using Carbon.Application.World.Entropy;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Contracts.Common.Worlds;
using Carbon.Creatures;
using Carbon.Data.Registry;
using Carbon.Economy;
using Carbon.Economy.Rules;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Travel;
using Carbon.Progression.Actors;
using Carbon.Progression.Config;
using Carbon.Progression.Races;
using Carbon.Progression.Skills;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Survival.Stamina;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Hosting;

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

    private readonly JourneyTimings? _journeys;

    /// <summary>Gets the times of the journeys by hand, from the world's template (ADR-187).</summary>
    public JourneyTimings Journeys
    {
        get => _journeys ?? throw new InvalidOperationException("The world was given no times for its journeys.");
        init => _journeys = value;
    }

    /// <summary>Gets the chunk delta persistence store.</summary>
    public required ChunkDeltaStore ChunkDeltaStore { get; init; }

    /// <summary>Gets the character persistence store.</summary>
    public required CharacterStore CharacterStore { get; init; }

    /// <summary>Gets the outbound sinks.</summary>
    public required WorldSinks Sinks { get; init; }

    /// <summary>Gets the words a player-given waystone name may not contain (<c>chat.json</c>, ADR-126 D8).</summary>
    public required ChatProfanityMask? NameMask { get; init; }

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
    public required TraderStockStore TraderStock { get; init; }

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

    /// <summary>Gets what the worlds of one server share; a world alone has one of its own.</summary>
    public required SharedWorldState Shared { get; init; }

    /// <summary>Gets the optional build/door permission repository.</summary>
    public required BuildPermissionStore? BuildPermissions { get; init; }

    /// <summary>
    /// Gets whether, at this moment, nobody may build where everybody arrives: the Overworld's spawn, cave mouths and cave
    /// ladders. A server always closes this ground; a local world while others may come (ADR-203 D4).
    /// </summary>
    public required Func<bool> ClosedArrivalGround { get; init; }

    /// <summary>Gets the optional Codex &amp; Cosmetic Wardrobe store (ADR-079).</summary>
    public required CodexStore? CodexStore { get; init; }

    /// <summary>Gets the optional treasure hunt store (ADR-088); without one hunts live only in this process.</summary>
    public required TreasureHuntStore? TreasureStore { get; init; }

    /// <summary>Gets the rules of <c>farming.json</c> (ADR-103); without them there is no farming.</summary>
    public required Carbon.Maps.Farming.FarmingRules? Farming { get; init; }

    /// <summary>Gets the harvest odds of <c>farming_odds.json</c>.</summary>
    public required Carbon.Maps.Farming.FarmingOddsDocument? FarmingOdds { get; init; }

    /// <summary>Gets the garrisons of <c>outposts.json</c> (ADR-205); without them the outposts stand empty.</summary>
    public Carbon.Maps.Landmarks.Outposts.OutpostDocument? Outposts { get; init; }

    /// <summary>Gets the farm plot store.</summary>
    public required FarmPlotStore? FarmPlots { get; init; }

    /// <summary>Gets where the clock of the world is kept (ADR-200).</summary>
    public required WorldClockStore WorldClocks { get; init; }

    /// <summary>Where the end of a one-life character is written (ADR-202); a world of one life needs it.</summary>
    public CharacterStore? Lives { get; init; }

    /// <summary>Optional callback invoked after a one-life death is stored.</summary>
    public Func<LifeEnd, Task>? AfterLifeEnded { get; init; }

    /// <summary>Writes the rows of a save that belong together.</summary>
    public required WorldRowsStore WorldRows { get; init; }

    /// <summary>Where rift progress is kept (ADR-106): the best tier of a character and the rewards of the day.</summary>
    public required RiftStore RiftStore { get; init; }

    /// <summary>Gets the skill registry of <c>skills.json</c>.</summary>
    public required DefinitionRegistry<ushort, SkillDefinition> Skills { get; init; }

    /// <summary>Gets the friendly NPC catalog of <c>npcs.json</c>.</summary>
    public required NpcCatalog Npcs { get; init; }

    /// <summary>Gets the quest chain of <c>quests.json</c> (ADR-107).</summary>
    public required Carbon.Progression.Quests.QuestCatalog Quests { get; init; }

    /// <summary>Gets the weather rules of <c>weather.json</c> (ADR-091); without them the weather only changes on command.</summary>
    public required Carbon.Maps.Weather.WeatherRules? Weather { get; init; }

    /// <summary>Gets whether this host runs in singleplayer mode (ADR-078).</summary>
    public required bool SingleplayerMode { get; init; }

    /// <summary>
    /// Gets the rules of a singleplayer world (ADR-202); what is a number of a document is already in the documents.
    /// </summary>
    public WorldRules Rules { get; init; } = WorldRules.Standard;

    /// <summary>Gets the default game mode configured for singleplayer worlds (ADR-078).</summary>
    public required GameMode SingleplayerDefaultGameMode { get; init; }

    /// <summary>Gets the singleplayer cheats override that locks cheats on entry (ADR-078), or null for no cheats.</summary>
    public required Carbon.Abstractions.Permissions.ISingleplayerCheatsOverride? SingleplayerCheatsOverride { get; init; }

    /// <summary>Gets the role tracker that strips an unallowed Creative Mode (ADR-078), or null for no role check.</summary>
    public required Carbon.Abstractions.Permissions.IConnectionRoleTracker? RoleTracker { get; init; }

    /// <summary>Gets the doors a stopping server closes to newcomers.</summary>
    public required ShutdownDoors Doors { get; init; }
}
