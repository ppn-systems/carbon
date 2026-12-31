// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Application.Bounties;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.World;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Economy;
using Carbon.Economy.Config;
using Carbon.Economy.Loot;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Every row of "may I use this from here" (ADR-174) on one world: what the key offers, what a click and an open window
/// allow and what the server answers, two tiles off the thing with a table, a wall, rock or a step between.
/// </summary>
public sealed class HandReachTableTests
{
    private const ulong Conn = 77UL;
    private const float Tile = 32f;

    public enum Between
    {
        Nothing,
        Table,
        Wall,
        Rock,
        Step,
    }

    public enum Row
    {
        Chest,
        Furnace,
        Anvil,
        Workbench,
        Stove,
        Mailbox,
        Person,
        BountyBoard,
        Waystone,
        CaveEntrance,
        CaveExit,
        Balloon,
        Shrine,
        Door,
        Drop,
        Plot,
    }

    public static TheoryData<Row, Between> Cases()
    {
        TheoryData<Row, Between> cases = [];
        foreach (Row row in Enum.GetValues<Row>())
        {
            foreach (Between between in Enum.GetValues<Between>())
            {
                cases.Add(row, between);
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task HintClickWindowAndServer_SayTheSame(Row row, Between between)
    {
        using Scene scene = new(between);

        List<(string Asked, bool Yes)> answers = await scene.AskAsync(row).ConfigureAwait(true);

        bool expected = between is Between.Nothing or Between.Table;
        answers.Where(a => a.Yes != expected).Select(static a => a.Asked).Should().BeEmpty("each answer is {0}", expected);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void RepairAtAnAnvil_BehindAWall_IsNotOfferedByTheWindow(bool wall, bool offered)
    {
        using Scene scene = new(wall ? Between.Wall : Between.Nothing);
        scene.Build(StructureKind.ForgeAnvil);

        (scene.Stations.GetRepairStationTier(RepairVenue.Station) > 0).Should().Be(offered);
    }

    [Theory]
    [InlineData(CraftingStation.Forge, WorldActorCatalog.MasterBlacksmith, NpcCapabilities.ForgeArtisan, 170f, true)]
    [InlineData(CraftingStation.Forge, WorldActorCatalog.MasterBlacksmith, NpcCapabilities.ForgeArtisan, 180f, false)]
    [InlineData(CraftingStation.Alchemy, WorldActorCatalog.ShrineKeeper, NpcCapabilities.Shrine, 170f, true)]
    [InlineData(CraftingStation.Alchemy, WorldActorCatalog.ShrineKeeper, NpcCapabilities.Shrine, 180f, false)]
    public void StationPerson_InAndOutOfTalkReach_RecipeListAndServerAgree(
        CraftingStation station, ushort archetype, NpcCapabilities capability, float pixels, bool expected)
    {
        using Scene scene = new(Between.Nothing);

        List<(string Asked, bool Yes)> answers = scene.AskOfPerson(station, archetype, capability, pixels);

        answers.Where(a => a.Yes != expected).Select(static a => a.Asked).Should().BeEmpty("each answer is {0}", expected);
    }

    [Theory]
    [InlineData(170f, InteractionReach.TalkPx, true)]
    [InlineData(180f, InteractionReach.TalkPx, false)]
    [InlineData(180f, InteractionReach.TalkPx + StationNpcReach.SlackPx, true)]
    public void SmithBeforeTheForge_IsFoundAsFarAsAsked(float pixels, float maxDistance, bool expected)
    {
        using Scene scene = new(Between.Nothing);
        scene.Replicate(WorldActorCatalog.MasterBlacksmith, pixels);

        scene.Stations.IsNearForgeStation(maxDistance).Should().Be(expected);
    }

    [Theory]
    [InlineData(170f, true)]
    [InlineData(180f, false)]
    public void SmithAtTheRepairWindow_IsFoundUpToTheSmithsReach(float pixels, bool offered)
    {
        using Scene scene = new(Between.Nothing);
        scene.Replicate(WorldActorCatalog.MasterBlacksmith, pixels);

        (scene.Stations.GetRepairStationTier(RepairVenue.Blacksmith) > 0).Should().Be(offered);
    }

    // The only thing a client needs of what the world sends here: which entity a drop is.
    private sealed class Drops : TestSinks
    {
        public ulong LootId { get; private set; }

        public override void SendEntityEnteredViewEvent(ulong connectionId, in EntitySpawnSnapshot spawn)
        {
            if (spawn.Kind == EntityKind.LootDrop)
            {
                this.LootId = spawn.NetworkId;
            }
        }
    }

    private sealed class Scene : IDisposable
    {
        private readonly AuthoritativeWorld _world;
        private readonly GameEconomy _economy;
        private readonly FarmingRules _rules;
        private readonly Drops _sinks = new();
        private readonly RecordingWorldSession _session;
        private readonly int _x;
        private readonly int _y;
        private readonly ReplicatedWorld _replicated;
        private readonly CarbonDatabase _db;

        public Scene(Between between)
        {
            string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
            _economy = GameEconomy.LoadFromDirectory(config);
            _rules = FarmingRules.LoadFromJson(File.ReadAllText(Path.Combine(config, "farming.json")));
            GameplayEntropy entropy = new(GameplayKey.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]), bootSalt: 1UL, tickRate: 30);
            _db = CarbonDatabase.CreateInMemory();
            _world = TestWorld.Create(_sinks, d => (d with
            {
                Economy = _economy,
                FarmPlots = _db.FarmPlots,
                Farming = _rules,
                FarmingOdds = FarmingRules.LoadOdds(File.ReadAllText(Path.Combine(config, "farming_odds.json"))),
            }).WithBounties(_db.Bounties, entropy, BountyBoardPolicy.Default));

            Vector2 spawn = _world.DefaultSpawnWorldPosition;
            CharacterRecord hero = new(
                Guid.NewGuid(), Guid.NewGuid(), "Reacher", 1, default, spawn.X, spawn.Y, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch,
                Flags: CharacterTraits.StarterLoadoutGranted | CharacterTraits.CreativeMode);
            _world.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);

            // Far from the village of the spawn, on ground laid by hand: the hero on _x, the thing two tiles east.
            _x = (int)MathF.Floor(spawn.X / Tile) + 300;
            _y = (int)MathF.Floor(spawn.Y / Tile);
            this.Lay(between);
            this.Hero.IsGodMode = true;
            _world.Simulation.Entities.SetTransform(this.Hero.Entity, new Transform2D(this.Centre(_x)));
            this.Step(1);
            _session = new RecordingWorldSession { World = _world.Chunks, PlayerPosition = this.Centre(_x) };
            _replicated = new() { ChunkWorld = _world.Chunks, Simulation = new WorldSimulation(tickRate: 30, Tile) };
            LocalAvatar avatar = new(_replicated) { Entity = _replicated.Simulation!.SpawnNetworkEntity(1UL, this.Centre(_x), 7f) };
            this.Stations = new StationSession(_replicated, avatar, _session.Items, new SyncedNpcCatalog());
        }

        public StationSession Stations { get; }

        public void Dispose()
        {
            _session.DisposeAsync().AsTask().GetAwaiter().GetResult();
            _db.Dispose();
        }

        private PlayerState Hero
        {
            get
            {
                _world.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
                return state!;
            }
        }

        private int Thing => _x + 2;

        public void Build(StructureKind kind) => _world.Chunks.Buildings.ForcePlaceStructure(this.Thing, _y, kind);

        // Puts the person into the client's replicated world, so far east of the hero.
        public void Replicate(ushort archetype, float pixels)
        {
            Vector2 at = this.Centre(_x) + new Vector2(pixels, 0f);
            using EntityEnteredViewEvent spawn = new()
            {
                NetworkId = 9UL,
                Kind = EntityKind.Npc,
                ArchetypeId = archetype,
                PositionX = at.X,
                PositionY = at.Y,
                MaxHealth = 100f,
                CurrentHealth = 100f,
            };
            _replicated.Entities.Came(RemoteEntityState.FromSpawn(spawn, nameKey: null), serverTime: 0.0, player: this.Centre(_x));
        }

        public List<(string Asked, bool Yes)> AskOfPerson(CraftingStation station, ushort archetype, NpcCapabilities capability, float pixels)
        {
            Vector2 at = this.Centre(_x) + new Vector2(pixels, 0f);
            ulong person = _world.Features.VillagerSpawner.Spawn(new NpcActorProfile(
                EntityKind.Npc, archetype, "person", 1, at, 100f, 0f, 8f, 0f, 1UL));
            _session.Remotes.Add(new RemoteEntityView(person, EntityKind.Npc, "person", at, Vector2.Zero, 8f, 100f, 100f, archetype));
            _session.NpcRoles[archetype] = capability;
            return
            [
                ("recipe list", new CraftingStationProbe(_session, _session).IsInReach(station)),
                ("server craft", this.Craft(station) != OpStatus.OutOfRange),
            ];
        }

        public async Task<List<(string Asked, bool Yes)>> AskAsync(Row row)
        {
            List<(string, bool)> answers = [];
            switch (row)
            {
                case Row.Chest:
                    this.Build(StructureKind.WoodChest);
                    answers.Add(("key", this.Hint() == InteractionKind.Chest));
                    answers.Add(("window", StationWindowReach.CanStillReach(_session, this.Thing, _y)));
                    answers.Add(("server", await this.StatusOfAsync(_world.Features.Chests.SubmitChestOpenAsync(Conn, this.Thing, _y, true)).ConfigureAwait(true) != OpStatus.OutOfRange));
                    break;
                case Row.Furnace:
                    this.Build(StructureKind.Furnace);
                    answers.Add(("key", this.Hint() == InteractionKind.Furnace));
                    answers.Add(("window", StationWindowReach.CanStillReach(_session, this.Thing, _y)));
                    answers.Add(("server", await this.StatusOfAsync(_world.Features.Furnaces.SubmitFurnaceOpenAsync(Conn, this.Thing, _y, true)).ConfigureAwait(true) != OpStatus.OutOfRange));
                    break;
                case Row.Anvil:
                    this.Build(StructureKind.ForgeAnvil);
                    answers.Add(("key", this.Hint() == InteractionKind.Forge));
                    answers.Add(("window", this.Stations.IsNearForgeStation(InteractionReach.TalkPx + StationNpcReach.SlackPx)));
                    answers.Add(("recipe list", new CraftingStationProbe(_session, _session).IsInReach(CraftingStation.Forge)));
                    answers.Add(("repair window", this.Stations.GetRepairStationTier(RepairVenue.Station) > 0));
                    answers.Add(("server craft", this.Craft(CraftingStation.Forge) != OpStatus.OutOfRange));
                    break;
                case Row.Workbench:
                    this.Build(StructureKind.Workbench);
                    answers.Add(("recipe list", new CraftingStationProbe(_session, _session).IsInReach(CraftingStation.Workbench)));
                    answers.Add(("repair window", this.Stations.GetRepairStationTier(RepairVenue.Station) > 0));
                    answers.Add(("server craft", this.Craft(CraftingStation.Workbench) != OpStatus.OutOfRange));
                    break;
                case Row.Mailbox:
                    this.Build(StructureKind.Mailbox);
                    answers.Add(("key", this.Hint() == InteractionKind.Mailbox));
                    break;
                case Row.Person:
                    ulong trader = _world.Features.VillagerSpawner.Spawn(new NpcActorProfile(
                        EntityKind.Npc, WorldActorCatalog.GeneralTrader, "person", 1, this.Centre(this.Thing), 100f, 0f, 8f, 0f, 1UL,
                        TraderProfileId: "general", TraderKey: 1UL));
                    _session.Remotes.Add(new RemoteEntityView(
                        trader, EntityKind.Npc, "person", this.Centre(this.Thing), Vector2.Zero, 8f, 100f, 100f, WorldActorCatalog.GeneralTrader));
                    _session.NpcRoles[WorldActorCatalog.GeneralTrader] = NpcCapabilities.Trader;
                    answers.Add(("key", this.Hint() == InteractionKind.Trade));
                    answers.Add(("click", WindowOpener.IsInClickReach(_world.Chunks.Hand, this.Centre(_x), this.Centre(this.Thing))));
                    answers.Add(("window", StationNpcReach.IsWithin(_session, trader)));
                    answers.Add(("server", await this.StatusOfAsync(_world.Features.Trade.SubmitTraderOpenAsync(Conn, trader)).ConfigureAwait(true) != OpStatus.OutOfRange));
                    break;
                case Row.BountyBoard:
                    this.Build(StructureKind.BountyBoard);
                    answers.Add(("key", this.Hint() == InteractionKind.BountyBoard));
                    answers.Add(("window", StationWindowReach.CanStillReach(_session, this.Thing, _y, InteractionReach.Of(StructureKind.BountyBoard))));
                    ValueTask<WorldBountyOutcome> accept = _world.Features.WorldBounties.AcceptBountyAsync(Conn, 0, this.Thing, _y);
                    Task<WorldBountyOutcome> accepted = accept.AsTask();
                    while (!accepted.IsCompleted)
                    {
                        this.Step(1);
                        await Task.Yield();
                    }

                    answers.Add(("server", (await accepted.ConfigureAwait(true)).Status == OpStatus.Ok));
                    break;
                case Row.Waystone:
                    this.Build(StructureKind.Waystone);
                    answers.Add(("key", this.Hint() == InteractionKind.Waystone));
                    answers.Add(("window", StationWindowReach.CanStillReach(_session, this.Thing, _y, InteractionReach.Of(StructureKind.Waystone))));
                    break;
                case Row.CaveEntrance:
                    this.Build(StructureKind.CaveEntrance);
                    answers.Add(("key", this.Hint() == InteractionKind.EnterCave));
                    answers.Add(("server", _world.IsNearPortalTile(Conn, this.Thing, _y)));
                    break;
                case Row.Stove:
                    this.Build(StructureKind.CookingPot);
                    answers.Add(("recipe list", new CraftingStationProbe(_session, _session).IsInReach(CraftingStation.Stove)));
                    answers.Add(("server craft", this.Craft(CraftingStation.Stove) != OpStatus.OutOfRange));
                    break;
                case Row.CaveExit:
                    this.Build(StructureKind.CaveExit);
                    answers.Add(("key", this.Hint() == InteractionKind.ExitCave));
                    answers.Add(("server", _world.IsNearPortalTile(Conn, this.Thing, _y)));
                    break;
                case Row.Balloon:
                    this.Build(StructureKind.AirshipBalloon);
                    answers.Add(("key", this.Hint() == InteractionKind.Portal));
                    break;
                case Row.Shrine:
                    Vector2 at = this.Centre(this.Thing);
                    _world.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(this.Thing), Chunk2D.ToChunkCoord(_y)).Props.Add(
                        MapProp.Create(
                            MapPropKind.AncientShrine,
                            new PropSite((Chunk2D.ToLocalCoord(this.Thing), Chunk2D.ToLocalCoord(_y)), at),
                            24f,
                            isSolid: false,
                            new PropColors(Primary: 0x818CF8FFu, Secondary: 0x4338CAFFu),
                            1f));
                    answers.Add(("key", this.Hint() == InteractionKind.Shrine));
                    answers.Add(("server", _world.Features.ShrineRequests.TryPray(Conn, this.Thing, _y) != OpStatus.OutOfRange));
                    break;
                case Row.Door:
                    this.Build(StructureKind.WoodDoor);
                    answers.Add(("key", this.Hint() == InteractionKind.OpenDoor));
                    answers.Add(("server", _world.Features.DoorRequests.TryToggle(Conn, this.Thing, _y).Status != OpStatus.OutOfRange));
                    break;
                case Row.Drop:
                    ItemSlot stack = new((ushort)_economy.Items.ResolveId("wood_log"), 1);
                    LootClaim mine = LootClaim.ForKill(
                        new GroundLootConfig(), this.Hero.SourceCharacter.Id, this.Hero.Session.PlayerNetworkId, _world.CurrentTick, 30);
                    _world.Features.GroundLoot.SpawnClaimed(this.Centre(this.Thing), in stack, in mine);
                    this.Step(2);
                    ulong loot = _sinks.LootId;
                    _session.Remotes.Add(new RemoteEntityView(loot, EntityKind.LootDrop, "drop", this.Centre(this.Thing), Vector2.Zero, 8f, 0f, 0f, (ushort)stack.ItemId));
                    answers.Add(("key", this.Hint() == InteractionKind.PickUp));
                    _ = _world.Features.InventoryRequests.EnqueuePickupLoot(Conn, loot);
                    this.Step(3);
                    answers.Add(("server", _world.Features.LyingLoot.Count == 0));
                    break;
                case Row.Plot:
                    lock (_world.Gate)
                    {
                        BuildActor owner = new(StructureOwners.OwnerIdOf(this.Hero.SourceCharacter.Id), this.Thing, _y, byte.MaxValue);
                        _ = _world.Features.CreativeBuilding.Place(in owner, this.Thing, _y, StructureKind.FarmPlot, StructureRotation.North);
                    }

                    this.ShowPlot();
                    answers.Add(("key", this.Hint() == InteractionKind.FarmPlant));
                    answers.Add(("server", _world.Features.FarmRequests.TryFarmAction(Conn, FarmActionKind.Harvest, this.Thing, _y) != OpStatus.OutOfRange));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(row), row, null);
            }

            return answers;
        }

        private InteractionKind Hint() => Interactions.Controller(_session).Refresh().Kind;

        private void ShowPlot()
        {
            FarmPlotStore store = new() { Rules = _rules };
            using FarmPlotsChangedEvent packet = new();
            packet.Plots = [new FarmPlotWire { TileX = this.Thing, TileY = _y }];
            store.Apply(packet, 0);
            _session.FarmPlots = store;
            _session[0] = new ItemSlot((ushort)_economy.Items.ResolveId("wheat_seed"), 4);
        }

        private OpStatus Craft(CraftingStation station) => _world.Features.CraftWork.Run(new WorldCommand(
            WorldCommandKind.CraftRecipe, Conn, 0, 0, default, default, this.RecipeAt(station), 1, 0, 0)).Status;

        private ushort RecipeAt(CraftingStation station)
        {
            foreach (CraftingRecipe recipe in _world.ItemRules.Recipes.All)
            {
                if (recipe.Station == station)
                {
                    return (ushort)recipe.Id;
                }
            }

            throw new InvalidOperationException("No recipe is made at " + station);
        }

        private Vector2 Centre(int tileX) => new((tileX + 0.5f) * Tile, (_y + 0.5f) * Tile);

        private void Lay(Between between)
        {
            for (int y = _y - 8; y <= _y + 8; y++)
            {
                for (int x = _x - 8; x <= _x + 10; x++)
                {
                    _ = _world.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)).Props.RemoveAll(static _ => true);
                    byte height = (byte)(between == Between.Step && x >= _x + 2 ? 1 : 0);
                    bool rock = between == Between.Rock && x == _x + 1;
                    _world.Chunks.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, rock, 0, height));
                }
            }

            if (between is Between.Wall or Between.Table)
            {
                _world.Chunks.Buildings.ForcePlaceStructure(_x + 1, _y, between == Between.Wall ? StructureKind.StoneWall : StructureKind.WoodTable);
            }
        }

        private async Task<OpStatus> StatusOfAsync(ValueTask<WorldMutationOutcome> pending)
        {
            this.Step(1);
            return (await pending.ConfigureAwait(true)).Status;
        }

        private void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                _world.StepFixedTick();
            }
        }
    }
}
