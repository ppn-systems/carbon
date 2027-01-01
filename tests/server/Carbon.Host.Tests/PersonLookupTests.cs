// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Social.Vault;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Auctions;
using Carbon.Economy.Vault;
using Carbon.Maps.Farming;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// What each service answers to a connection that is unknown, to a dead player, to one without a place in the world and,
/// beside a person, to one who stands too far away (prompt 199). "here" is the living player at hand: its answer is that
/// of the next check, so it shows that the other rows are the lookup's.
/// </summary>
public sealed class PersonLookupTests
{
    private const ulong Conn = 71UL;

    [Theory]
    [InlineData("here", "None")]
    [InlineData("unknown", "InvalidRequest")]
    [InlineData("dead", "InvalidRequest")]
    [InlineData("placeless", "InvalidRequest")]
    [InlineData("far", "OutOfRange")]
    public void RiftKeeper_Table(string who, string expected)
    {
        Fixture f = new();
        ulong keeper = f.Person(WorldActorCatalog.RiftKeeper);

        f.World.Features.RiftDesk.ValidateRiftKeeper(f.Arrange(who), keeper).ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "None")]
    [InlineData("unknown", "InvalidRequest")]
    [InlineData("dead", "InvalidRequest")]
    [InlineData("placeless", "InvalidRequest")]
    [InlineData("far", "OutOfRange")]
    public void TowerKeeper_Table(string who, string expected)
    {
        Fixture f = new();
        ulong keeper = f.Person(WorldActorCatalog.TowerKeeper);

        f.World.Features.TowerKeeper.ValidateTowerKeeper(f.Arrange(who), keeper, out _).ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "Conflict InsufficientTickets")]
    [InlineData("unknown", "Forbidden InvalidRequest")]
    [InlineData("dead", "Forbidden InvalidRequest")]
    [InlineData("placeless", "Forbidden InvalidRequest")]
    [InlineData("far", "OutOfRange OutOfRange")]
    public async Task FortuneTeller_Table(string who, string expected)
    {
        Fixture f = new();
        ulong teller = f.Person(WorldActorCatalog.FortuneTeller);

        ValueTask<LuckyWheelSpinReceipt> spin = f.World.SubmitLuckyWheelSpinAsync(f.Arrange(who), teller, 1);
        f.World.StepFixedTick();
        LuckyWheelSpinReceipt receipt = await spin.ConfigureAwait(true);

        $"{receipt.Status} {receipt.Error}".Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "Ok")]
    [InlineData("unknown", "Forbidden")]
    [InlineData("dead", "Forbidden")]
    [InlineData("placeless", "Forbidden")]
    [InlineData("far", "OutOfRange")]
    public async Task Trader_Table(string who, string expected)
    {
        Fixture f = new();
        ulong trader = f.Person(WorldActorCatalog.GeneralTrader, traderProfile: "general");
        ulong connection = f.Arrange(who);

        ValueTask<WorldMutationOutcome> open = f.World.Trade.SubmitTraderOpenAsync(connection, trader);
        f.World.StepFixedTick();

        (await open.ConfigureAwait(true)).Status.ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "Conflict")]
    [InlineData("unknown", "Forbidden")]
    [InlineData("dead", "Forbidden")]
    [InlineData("placeless", "Forbidden")]
    [InlineData("far", "Forbidden")]
    public async Task SkillMaster_Table(string who, string expected)
    {
        Fixture f = new();
        ulong master = f.Person(WorldActorCatalog.ScrollMerchant);

        ValueTask<WorldMutationOutcome> train =
            f.World.Features.ProgressionRequests.SubmitStartSkillTrainingAsync(f.Arrange(who), master, 1);
        f.World.StepFixedTick();

        (await train.ConfigureAwait(true)).Status.ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "Conflict")]
    [InlineData("unknown", "Forbidden")]
    [InlineData("dead", "Forbidden")]
    [InlineData("placeless", "OutOfRange")]
    [InlineData("far", "OutOfRange")]
    public void FestivalKeeper_Table(string who, string expected)
    {
        Fixture f = new(town: true);
        f.World.TrySeasonSwitch((ushort)SeasonKind.Christmas).Should().Be(OpStatus.Ok);
        for (int tick = 0; tick < 600 && f.World.Seasons.KeeperNetworkId == 0UL; tick++)
        {
            f.World.StepFixedTick();
        }

        ulong keeper = f.World.Seasons.KeeperNetworkId;
        uint offer = Fixture.Economy.Festivals!.Get(SeasonKind.Christmas)!.Offers[0].ItemId;
        f.World.Simulation.TryGetEntityByNetworkId(keeper, out Entity body).Should().BeTrue();
        f.MoveHero(f.World.Simulation.Entities.GetTransform(body).Position);

        f.World.TrySeasonExchange(f.Arrange(who), keeper, (ushort)offer, 1).ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "Ok")]
    [InlineData("unknown", "Unavailable")]
    [InlineData("dead", "Unavailable")]
    [InlineData("placeless", "Unavailable")]
    public async Task Auction_Table(string who, string expected)
    {
        Fixture f = new();
        AuctionTicket ticket = new() { ConnectionId = f.Arrange(who), Kind = AuctionRequestKind.Query };

        ValueTask asked = f.World.Features.Auction.PrepareAsync(ticket);
        f.World.StepFixedTick();
        await asked.ConfigureAwait(true);

        ticket.Result.ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "OutOfReach")]
    [InlineData("unknown", "Unavailable")]
    [InlineData("dead", "Unavailable")]
    [InlineData("placeless", "Unavailable")]
    public async Task GuildVault_Table(string who, string expected)
    {
        Fixture f = new();
        GuildVaultTicket ticket = new() { ConnectionId = f.Arrange(who), CharacterId = f.HeroId, Action = GuildVaultAction.Open };

        ValueTask asked = f.World.Features.GuildVault.PrepareAsync(ticket);
        f.World.StepFixedTick();
        await asked.ConfigureAwait(true);

        ticket.Result.ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "Ok")]
    [InlineData("unknown", "Forbidden")]
    [InlineData("dead", "Forbidden")]
    [InlineData("placeless", "Forbidden")]
    public void NearbyChests_Table(string who, string expected)
    {
        Fixture f = new();

        f.Locked(() => f.World.Features.ChestQuickStack.RunLocked(f.Arrange(who), 0UL, out _)).ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "NotFound")]
    [InlineData("unknown", "Forbidden")]
    [InlineData("dead", "Forbidden")]
    [InlineData("placeless", "Forbidden")]
    public void Chest_Table(string who, string expected)
    {
        Fixture f = new();

        f.Locked(() => f.World.Features.ChestWindows.Open(f.Arrange(who), f.X, f.Y + 1, open: true)).ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "NotFound")]
    [InlineData("unknown", "Forbidden")]
    [InlineData("dead", "Forbidden")]
    [InlineData("placeless", "Forbidden")]
    public void Furnace_Table(string who, string expected)
    {
        Fixture f = new();

        f.Locked(() => f.World.Features.FurnaceHand.TransferLocked(
            f.Arrange(who),
            f.X,
            f.Y + 1,
            default,
            new SlotTransfer(Take: true, BagSlot: 0, Quantity: 1, ExpectedItemId: 0))).ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "OutOfRange")]
    [InlineData("unknown", "Forbidden")]
    [InlineData("dead", "Forbidden")]
    [InlineData("placeless", "Forbidden")]
    public void Farming_Table(string who, string expected)
    {
        Fixture f = new();

        f.World.TryFarmAction(f.Arrange(who), FarmActionKind.Harvest, f.X + 40, f.Y).ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "OutOfRange")]
    [InlineData("unknown", "Forbidden")]
    [InlineData("dead", "Forbidden")]
    [InlineData("placeless", "Forbidden")]
    public void Enchanting_Table(string who, string expected)
    {
        Fixture f = new();

        f.World.TryEnchantItem(f.Arrange(who), 0, 0, default, 0, 0).Status.ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "OutOfRange")]
    [InlineData("unknown", "Forbidden")]
    [InlineData("dead", "Forbidden")]
    [InlineData("placeless", "Forbidden")]
    public void Sockets_Table(string who, string expected)
    {
        Fixture f = new();

        f.World.TrySocketItem(f.Arrange(who), default, 0, 0, 0).Status.ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "Conflict")]
    [InlineData("unknown", "Forbidden")]
    [InlineData("dead", "Forbidden")]
    [InlineData("placeless", "Forbidden")]
    public void Repair_Table(string who, string expected)
    {
        Fixture f = new();

        f.World.TryRepairItem(f.Arrange(who), 0, 0, 1, default).Status.ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "OutOfRange")]
    [InlineData("unknown", "Forbidden")]
    [InlineData("dead", "Forbidden")]
    [InlineData("placeless", "Forbidden")]
    public void Enhancement_Table(string who, string expected)
    {
        Fixture f = new();

        f.World.TryEnhanceInventoryItem(f.Arrange(who), 0, 0).Status.ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("here", "Conflict")]
    [InlineData("unknown", "Forbidden")]
    [InlineData("dead", "Forbidden")]
    [InlineData("placeless", "Forbidden")]
    public void Crafting_Table(string who, string expected)
    {
        Fixture f = new();
        ushort recipe = (ushort)Fixture.Economy.ItemRules.Recipes.All[0].Id;

        f.World.TryCraftRecipe(f.Arrange(who), recipe, 1).ToString().Should().Be(expected);
    }

    [Fact]
    public void TheLookups_AllocateNothing()
    {
        Fixture f = new();
        ulong keeper = f.Person(WorldActorCatalog.RiftKeeper);
        LivingPlayers living = new(f.World.Players, f.World.Simulation);
        NpcReach people = new(f.World.Simulation, WorldProbe.Actors(f.World), NpcCatalog.LoadEmbedded(), WorldLayers.Npc, f.World.Chunks.Hand);
        bool found = false;
        void Ask() => found = living.TryGet(Conn, out PlayerState? player, out _) &&
            people.TryGetPerson(keeper, NpcCapabilities.Rift, out _) &&
            people.TryGetBody(keeper, out Entity body) &&
            people.IsBeside(player.Entity, body);

        AllocationResult window = AllocationProbe.Measure(1_000, warmupIterations: 200, _ => Ask());

        window.Bytes.Should().Be(0L, "a request is checked on the tick");
        found.Should().BeTrue("the loop measured a lookup that goes all the way");
    }

    private sealed class Fixture
    {
        public Fixture(bool town = false)
        {
            string config = Carbon.Economy.GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
            this.World = TestWorld.Create(new RecordingOutboundSink(), d => d with
            {
                Economy = Economy,
                WorldId = town ? "skyhaven" : d.WorldId,
                WorldKind = town ? WorldKind.TownHub : d.WorldKind,
                GeneratorKind = town ? "skyhaven" : d.GeneratorKind,
                Farming = FarmingRules.LoadFromJson(File.ReadAllText(Path.Combine(config, "farming.json"))),
                FarmingOdds = FarmingRules.LoadOdds(File.ReadAllText(Path.Combine(config, "farming_odds.json"))),
                Entropy = TestGameplayEntropy.Create(199UL),
            });
            this.X = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.X / 32f);
            this.Y = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.Y / 32f);
            CharacterRecord hero = QuestWorldFixture.NewHero(Economy, this.X, this.Y) with { WorldId = town ? "skyhaven" : "overworld" };
            this.HeroId = hero.Id;
            this.World.TryEnterWorld(Conn, hero).Should().NotBeNull();
        }

        public static Carbon.Economy.GameEconomy Economy => TowerWorldFixture.Economy;

        public AuthoritativeWorld World { get; }

        public Guid HeroId { get; }

        public int X { get; }

        public int Y { get; }

        private PlayerState Hero
        {
            get
            {
                this.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
                return state!;
            }
        }

        /// <summary>A person of that kind a few steps from the hero.</summary>
        public ulong Person(ushort archetypeId, string? traderProfile = null)
        {
            Vector2 at = this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position + new Vector2(20f, 0f);
            NpcActorProfile profile = new(
                EntityKind.Npc, archetypeId, "person", 1, at, 100f, 0f, 8f, 0f, 1UL, TraderProfileId: traderProfile, TraderKey: 1UL);
            return WorldProbe.Villagers(this.World).Spawn(profile);
        }

        public void MoveHero(Vector2 position) =>
            this.World.Simulation.Entities.SetTransform(this.Hero.Entity, new Transform2D(position));

        /// <summary>Puts the hero into the state of the row and returns the connection that asks.</summary>
        public ulong Arrange(string who)
        {
            PlayerState hero = this.Hero;
            switch (who)
            {
                case "unknown":
                    return 999_999UL;
                case "dead":
                    hero.IsDead = true;
                    break;
                case "placeless":
                    this.World.Simulation.DespawnEntity(hero.Entity);
                    break;
                case "far":
                    this.MoveHero(this.World.Simulation.Entities.GetTransform(hero.Entity).Position + new Vector2(600f, 0f));
                    break;
                default:
                    break;
            }

            return Conn;
        }

        public T Locked<T>(Func<T> ask)
        {
            lock (this.World.Gate)
            {
                return ask();
            }
        }
    }
}
