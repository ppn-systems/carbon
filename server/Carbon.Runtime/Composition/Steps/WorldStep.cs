// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.Data;
using Carbon.Application.Identity.Guests;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Core.Text;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Economy.Rules;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Configuration;
using Carbon.Runtime.Launch;
using Carbon.Runtime.Launch.Settings;
using Carbon.Runtime.Lifecycle.Singleplayer;
using Carbon.Simulation.Clock;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>Builds the worlds of the catalogue with what they are born with.</summary>
internal static class WorldStep
{
    /// <summary>Creates the worlds; their stored state is loaded later, by <see cref="WorldBootStep"/>.</summary>
    public static ServerWorlds Create(
        ServerSettings settings, ServerContent content, ServerStores stores, GameplayEntropy entropy, ServerWire wire, ILogger logger)
    {
        ServerLaunch launch = settings.Launch;
        SingleplayerSettings? singleplayer = launch.Singleplayer;
        CarbonDatabase database = stores.Database;
        ServerGameConfig game = content.Game;

        ChatProfanityMask nameMask = new(content.ChatRules.MaskedWords);
        ShutdownDoors doors = new();
        WorldDoor door = new(singleplayer is not null);

        // What the worlds share is made before the first of them.
        WorldRules rules = singleplayer?.Rules ?? WorldRules.Standard;
        SharedWorldState shared = new(database.Tower, new SharedBounties(database.Bounties, entropy, game.Creatures, game.Economy.Items));

        // ADR-202 D5: the festival of the world's rules holds from its start, until a command says otherwise.
        shared.SeasonSwitch.Force(rules.Festival);

        // Built before the worlds, which are born with the Creative Mode policy (ADR-078).
        ConnectionRoleTracker roles = new(
            content.Roles,
            singleplayerAllowCheats: singleplayer?.AllowCheats == true,
            ownerAccountsCsv: launch.Accounts.Owners,
            onLevelChanged: (connectionId, level) =>
            {
                if (wire.Transports.ResolveHub()?.GetConnection(connectionId) is { } connection)
                {
                    connection.Level = level;
                }
            },
            door: door);

        OwnerLifeEndTracker ownerEnd = new(
            database.Accounts, database.Characters, singleplayer?.EndFile, game.Progression.PowerRealms, logger);

        WorldDirectory directory = new(content.Worlds, template => new AuthoritativeWorldDependencies
        {
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.SeedOn(launch.WorldSeed),
            TileSize = template.TileSize,
            Frequency = template.Frequency,
            TickRate = FixedTickClock.WorldTickRate,
            ChunkDeltaStore = database.ChunkDeltas,
            CharacterStore = database.Characters,
            Lives = database.Characters,
            AfterLifeEnded = ownerEnd.TakeAsync,
            Sinks = wire.Sinks,
            NeedsConfig = game.Needs,
            FoodCatalog = game.Food,
            Economy = game.Economy,
            StructureCatalog = content.Structures,
            Creatures = game.Creatures,
            Progression = game.Progression,
            TraderStock = database.TraderStocks,
            Entropy = entropy,
            StatusEffects = game.StatusEffects,
            Stamina = game.Stamina,
            Water = game.Water,
            Races = game.Races,
            PropHarvest = game.Harvest,
            Logger = logger,
            BuildPermissions = database.BuildPermissions,
            NameMask = nameMask,
            ClosedArrivalGround = () => door.AdmitsGuests,
            Shared = shared,
            SingleplayerMode = singleplayer is not null,
            Rules = rules,
            SingleplayerDefaultGameMode = singleplayer?.GameMode ?? GameMode.Survival,
            SingleplayerCheatsOverride = roles,
            RoleTracker = roles,
            CodexStore = database.Codex,
            TreasureStore = database.TreasureHunts,
            FarmPlots = database.FarmPlots,
            WorldRows = database.WorldRows,
            WorldClocks = database.WorldClocks,
            Farming = game.Farming,
            FarmingOdds = game.FarmingOdds,
            Outposts = game.Outposts,
            RiftStore = database.Rift,
            Skills = game.Skills,
            Npcs = game.Npcs,
            Weather = game.Weather,
            Quests = game.Quests,
            Doors = doors,
            Time = TimeProvider.System,
            PropRegrowth = game.Props,
        });

        ServerGameConfig.BindHotReload(content.Config, directory);
        return new ServerWorlds
        {
            Directory = directory,
            OwnerEnd = ownerEnd,
            Shared = shared,
            Doors = doors,
            Door = door,
            Seats = new GuestSeats(door),
            NameMask = nameMask,
            Roles = roles,
            Wire = wire,
            Entropy = entropy,
            Config = content.Config,
        };
    }
}
