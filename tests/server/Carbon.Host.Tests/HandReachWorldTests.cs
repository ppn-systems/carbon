// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Bounties;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Farming;
using Carbon.Economy;
using Carbon.Economy.Config;
using Carbon.Economy.Loot;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// One rule for every use (ADR-174): rock, a wall and a step keep a hand from a thing two tiles off, what only stands
/// about does not. Each case is one request of a player to a world.
/// </summary>
public sealed class HandReachWorldTests
{
    private const ulong Conn = 41UL;
    private const float Tile = 32f;

    public enum Between
    {
        Nothing,
        Table,
        Wall,
        Rock,
        Step,
    }

    public enum Use
    {
        Chest,
        Furnace,
        Anvil,
        Person,
        BountyBoard,
        Plot,
        Door,
        Drop,
        Arrival,
    }

    public static TheoryData<Use, Between> Cases()
    {
        TheoryData<Use, Between> cases = [];
        foreach (Use use in Enum.GetValues<Use>())
        {
            foreach (Between between in Enum.GetValues<Between>())
            {
                cases.Add(use, between);
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task AUse_TwoTilesAway_IsGrantedUnlessRockAWallOrAStepStandsBetween(Use use, Between between)
    {
        Scene scene = new(between);

        bool reached = await scene.TryAsync(use).ConfigureAwait(true);

        reached.Should().Be(between is Between.Nothing or Between.Table);
    }

    [Fact]
    public void TheArrivalBesideAWaystoneOnALedge_IsOnTheLedge()
    {
        ChunkWorld2D world = OpenGround.World();
        for (int y = 0; y <= 6; y++)
        {
            for (int x = 0; x <= 6; x++)
            {
                world.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0, 1));
            }
        }

        // The waystone stands in the north-west corner of the ledge: the nearest tiles before it lie below.
        world.Buildings.ForcePlaceStructure(0, 0, StructureKind.Waystone);

        new Carbon.Application.World.FastTravel.ArrivalSpot(world, Tile).TryFind(0, 0, out Vector2 position).Should().BeTrue();

        world.Chunks.LoadTile((int)MathF.Floor(position.X / Tile), (int)MathF.Floor(position.Y / Tile)).HeightLevel.Should().Be(1);
    }

    private sealed class Scene
    {
        private readonly RecordingOutboundSink _sink = new();
        private readonly AuthoritativeWorld _world;
        private readonly GameEconomy _economy;
        private readonly int _x;
        private readonly int _y;

        public Scene(Between between)
        {
            string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
            _economy = GameEconomy.LoadFromDirectory(config);
            GameplayEntropy entropy = new(GameplayKey.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]), bootSalt: 1UL, tickRate: 30);
            _world = TestWorld.Create(_sink, d => (d with
            {
                Economy = _economy,
                FarmPlots = new MemoryFarmPlotStore(),
                Farming = FarmingRules.LoadFromJson(File.ReadAllText(Path.Combine(config, "farming.json"))),
                FarmingOdds = FarmingRules.LoadOdds(File.ReadAllText(Path.Combine(config, "farming_odds.json"))),
                Entropy = TestGameplayEntropy.Create(1337UL),
            }).WithBounties(new InMemoryBountyStore(), entropy, BountyBoardPolicy.Default));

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
        }

        private PlayerState Hero
        {
            get
            {
                _world.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
                return state!;
            }
        }

        public async Task<bool> TryAsync(Use use)
        {
            int thing = _x + 2;
            switch (use)
            {
                case Use.Chest:
                    this.Build(StructureKind.WoodChest);
                    return await this.AnswerAsync(_world.Storage.SubmitChestOpenAsync(Conn, thing, _y, true)).ConfigureAwait(true) != OpStatus.OutOfRange;
                case Use.Furnace:
                    this.Build(StructureKind.Furnace);
                    return await this.AnswerAsync(_world.Smelting.SubmitFurnaceOpenAsync(Conn, thing, _y, true)).ConfigureAwait(true) != OpStatus.OutOfRange;
                case Use.Anvil:
                    this.Build(StructureKind.ForgeAnvil);
                    return _world.TryCraftRecipe(Conn, this.ForgeRecipe(), 1) != OpStatus.OutOfRange;
                case Use.Person:
                    ulong trader = WorldProbe.Villagers(_world).Spawn(new NpcActorProfile(
                        EntityKind.Npc, WorldActorCatalog.GeneralTrader, "person", 1, this.Centre(thing), 100f, 0f, 8f, 0f, 1UL,
                        TraderProfileId: "general", TraderKey: 1UL));
                    return await this.AnswerAsync(_world.Trade.SubmitTraderOpenAsync(Conn, trader)).ConfigureAwait(true) != OpStatus.OutOfRange;
                case Use.BountyBoard:
                    this.Build(StructureKind.BountyBoard);
                    WorldBountyOutcome board = await BountyRequests.AnswerAsync(
                        _world, _world.Bounties.SubmitBountyActionAsync(Conn, BountyActionKind.Accept, 0, thing, _y)).ConfigureAwait(true);
                    return board.Status == OpStatus.Ok;
                case Use.Plot:
                    // Built by the world's own path, which gives the plot its record.
                    _world.PlaceOwnedStructure(
                        this.Hero.SourceCharacter.Id, thing, _y, StructureKind.FarmPlot, StructureRotation.North)
                        .Should().Be(BuildOutcomeCode.Ok);
                    return _world.TryFarmAction(Conn, FarmActionKind.Harvest, thing, _y) != OpStatus.OutOfRange;
                case Use.Door:
                    this.Build(StructureKind.WoodDoor);
                    return _world.TryToggleDoor(Conn, thing, _y).Status != OpStatus.OutOfRange;
                case Use.Drop:
                    ItemSlot stack = new((ushort)_economy.Items.ResolveId("wood_log"), 1);
                    LootClaim mine = LootClaim.ForKill(
                        new GroundLootConfig(), this.Hero.SourceCharacter.Id, this.Hero.Session.PlayerNetworkId, _world.CurrentTick, 30);
                    _world.GroundLoot.SpawnClaimed(this.Centre(thing), in stack, in mine);
                    this.Step(2);
                    ulong loot = _sink.Spawns.Last(s => s.Snapshot.Kind == EntityKind.LootDrop).Snapshot.NetworkId;
                    _ = _world.EnqueuePickupLoot(Conn, loot);
                    this.Step(3);
                    return _world.LyingLoot.Count == 0;
                case Use.Arrival:
                    // The bed or waystone is where the hero stands here: may the traveller be put two tiles from it?
                    return new Carbon.Application.World.FastTravel.ArrivalSpot(_world.Chunks, Tile).TryStandOn(_x, _y, thing, _y, out _);
                default:
                    throw new ArgumentOutOfRangeException(nameof(use), use, null);
            }
        }

        private ushort ForgeRecipe()
        {
            foreach (CraftingRecipe recipe in _world.ItemRules.Recipes.All)
            {
                if (recipe.Station == CraftingStation.Forge)
                {
                    return (ushort)recipe.Id;
                }
            }

            throw new InvalidOperationException("No recipe is made at a forge.");
        }

        private Vector2 Centre(int tileX) => new((tileX + 0.5f) * Tile, (_y + 0.5f) * Tile);

        private void Build(StructureKind kind) => _world.Chunks.Buildings.ForcePlaceStructure(_x + 2, _y, kind);

        private void Lay(Between between)
        {
            for (int y = _y - 3; y <= _y + 3; y++)
            {
                for (int x = _x - 3; x <= _x + 6; x++)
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

        private async Task<OpStatus> AnswerAsync(ValueTask<WorldMutationOutcome> pending)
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
