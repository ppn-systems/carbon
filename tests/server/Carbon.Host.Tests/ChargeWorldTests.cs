// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Charges set down and gone off in the authoritative world, each rule of ADR-228 D5 to D9 and ADR-229 by itself.</summary>
public sealed class ChargeWorldTests
{
    // Long enough for every shipped fuse to burn down.
    private const int Burnt = TestWorld.TickRate * 5;
    private const float Tile = 32f;

    [Fact]
    public void SettingOneDown_TakesOneFromTheHand_TellsOfTheTile_AndBreaksTheStoneWhenItsFuseIsDone()
    {
        Fixture f = new("small_charge");
        f.Lay(MapPropKind.Boulder, 3, 0);
        f.Lay(MapPropKind.Boulder, 7, 0);

        f.SetAt(2, 0);

        f.Left().Should().Be(4);
        f.H.Step(TestWorld.TickRate);
        f.Broken(3, 0).Should().BeFalse("the fuse still burns");
        f.H.Step(Burnt);
        f.Broken(3, 0).Should().BeTrue();
        f.Broken(7, 0).Should().BeFalse("it stands out of reach");
        f.H.World.GroundLootItemIds.Should().NotBeEmpty();
        Carbon.Abstractions.World.Snapshots.Combat.ChargeLitSnapshot lit = f.H.Sinks.ChargesLit.Should().ContainSingle().Which.Charge;
        lit.ReachTiles.Should().Be(1.5f);
        new Vector2(lit.X, lit.Y).Should().Be(new Vector2(2.5f * Tile, 0.5f * Tile), "it lies on the centre of the tile aimed at");
    }

    [Fact]
    public void ATileJustOutOfReach_TakesNone_AndTheChargeIsNotMovedNearer()
    {
        Fixture f = new("small_charge");

        f.SetAt(3, 0);
        f.H.Step(1);

        f.Left().Should().Be(5);
        f.H.Sinks.ChargesLit.Should().BeEmpty();
    }

    // The tile two east of the hero is at the very edge of the reach; the hero then steps west before the tick takes the press.
    [Theory]
    [InlineData(0.4f, true)]
    [InlineData(0.6f, false)]
    public void AStepAwayFromATileAtTheEdge_IsForgivenUpToHalfATile(float tiles, bool setDown)
    {
        Fixture f = new("small_charge");
        Transform2D stood = f.H.Simulation.Entities.GetTransform(f.H.Player.Entity);
        f.H.Simulation.Entities.SetTransform(f.H.Player.Entity, stood with { Position = stood.Position - new Vector2(tiles * Tile, 0f) });

        f.SetAt(2, 0);
        f.H.Step(1);

        f.Left().Should().Be(setDown ? 4 : 5);
        f.H.Sinks.ChargesLit.Should().HaveCount(setDown ? 1 : 0);
    }

    [Theory]
    [InlineData("wall")]
    [InlineData("water")]
    [InlineData("rock")]
    [InlineData("built")]
    [InlineData("behind a wall")]
    public void ATileThatTakesNone_KeepsTheChargeInTheBag(string what)
    {
        Fixture f = new("small_charge");
        switch (what)
        {
            case "wall":
                f.SetGround(2, 0, new MapTile(BiomeKind.LushPlains, 0f, 0.5f, 0.5f, IsSolid: true, Variant: 1));
                break;
            case "water":
                f.SetGround(2, 0, new MapTile(BiomeKind.DeepOcean, 0f, 0.5f, 0.5f, IsSolid: false, Variant: 0));
                break;
            case "rock":
                f.Lay(MapPropKind.Boulder, 2, 0);
                break;
            case "built":
                f.H.World.Chunks.Buildings.ForcePlaceStructure(2, 0, StructureKind.WoodChest);
                break;
            default:
                f.H.World.Chunks.Buildings.ForcePlaceStructure(1, 0, StructureKind.StoneWall);
                break;
        }

        f.SetAt(2, 0);
        f.H.Step(1);

        f.Left().Should().Be(5);
        f.H.Sinks.ChargesLit.Should().BeEmpty();
    }

    [Fact]
    public void AMonsterOnTheTile_DoesNotTakeIt()
    {
        Fixture f = new("small_charge");
        Entity mob = f.H.SpawnMonster(500f);
        f.H.Simulation.Entities.SetTransform(mob, f.H.Simulation.Entities.GetTransform(mob) with { Position = new Vector2(2.5f * Tile, 0.5f * Tile) });

        f.SetAt(2, 0);

        f.Left().Should().Be(4);
    }

    [Theory]
    [InlineData("small_charge", false)]
    [InlineData("iron_charge", true)]
    [InlineData("ember_charge", true)]
    public void ACrackedWall_IsBroughtDownByAChargeOfTierThreeOrMore_BothItsTiles_AndStaysDown(string charge, bool opens)
    {
        Fixture f = new(charge);
        f.Lay(MapPropKind.CrackedWall, 3, 0);
        f.Lay(MapPropKind.CrackedWall, 3, 1);

        f.ThrowAt(2, 0);
        f.H.Step(Burnt);

        f.Broken(3, 0).Should().Be(opens);
        f.Broken(3, 1).Should().Be(opens);
        if (opens)
        {
            f.H.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(3), Chunk2D.ToChunkCoord(0), out ChunkDelta? delta).Should().BeTrue();
            delta!.Props.TryGetRespawnTick(Chunk2D.ToLocalCoord(3), Chunk2D.ToLocalCoord(0), out _).Should().BeFalse("it does not close again");
        }
    }

    [Fact]
    public void Trees_AndVeinsAboveItsTier_Stand()
    {
        Fixture f = new("small_charge");
        f.Lay(MapPropKind.OakTree, 3, 1);
        f.Lay(MapPropKind.IronVein, 3, 0);
        f.Lay(MapPropKind.StalagmiteSpire, 3, -1);

        f.SetAt(2, 0);
        f.H.Step(Burnt);

        f.Untouched(3, 1).Should().BeTrue("a blast does nothing to trees");
        f.Untouched(3, 0).Should().BeTrue("the small charge has not the tier of iron");
        f.Broken(3, -1).Should().BeTrue();
    }

    [Fact]
    public void AStarfallVein_IsNeverBroken()
    {
        Fixture f = new("ember_charge");
        f.Lay(MapPropKind.StarfallVein, 3, 0);

        f.SetAt(2, 0);
        f.H.Step(Burnt);

        f.Untouched(3, 0).Should().BeTrue();
    }

    [Theory]
    [InlineData(StructureKind.WoodWall)]
    [InlineData(StructureKind.StoneWall)]
    [InlineData(StructureKind.WoodChest)]
    [InlineData(StructureKind.FarmPlot)]
    public void WhatSomeoneBuilt_Stands(StructureKind built)
    {
        Fixture f = new("ember_charge");
        f.H.World.Chunks.Buildings.ForcePlaceStructure(3, 0, built);
        f.H.World.Chunks.Buildings.TryGetStructure(3, 0, out StructureTile before).Should().BeTrue();

        f.SetAt(2, 0);
        f.H.Step(Burnt);

        f.H.World.Chunks.Buildings.TryGetStructure(3, 0, out StructureTile after).Should().BeTrue();
        after.Should().Be(before);
    }

    [Theory]
    [InlineData(MapPropKind.Bush)]
    [InlineData(MapPropKind.DryBush)]
    [InlineData(MapPropKind.MushroomCluster)]
    public void WhatGrows_Stands(MapPropKind plant)
    {
        Fixture f = new("ember_charge");
        f.Lay(plant, 3, 0);

        f.SetAt(2, 0);
        f.H.Step(Burnt);

        f.Untouched(3, 0).Should().BeTrue();
    }

    [Fact]
    public void TheGround_AndBedrockInIt_StayAsTheyAre()
    {
        Fixture f = new("ember_charge");
        f.SetGround(4, 0, new MapTile(BiomeKind.LushPlains, 0f, 0.5f, 0.5f, IsSolid: true, Variant: 1));
        MapTile[] before = f.GroundAround(3, 0);

        f.SetAt(2, 0);
        f.H.Step(Burnt);

        f.GroundAround(3, 0).Should().Equal(before);
    }

    [Fact]
    public void ACharge_DoesNotLightAnotherThatLiesInItsReach()
    {
        Fixture f = new("small_charge");
        PlayerState other = f.Join(new Vector2(3.5f * Tile, 1.5f * Tile));
        f.Lay(MapPropKind.Boulder, 4, 0);

        f.SetAt(2, 0);
        f.H.Step(TestWorld.TickRate);
        f.SetAt(other, 3, 0);
        f.H.Step((TestWorld.TickRate * 2) + 5);

        f.Broken(4, 0).Should().BeFalse("the first has gone off and the second, beside it, still burns");
        f.H.Step(TestWorld.TickRate);
        f.Broken(4, 0).Should().BeTrue();
    }

    [Fact]
    public async Task ALitCharge_IsGoneAfterARestart()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        uint item = ItemRules.LoadShippedDefaults().ItemCatalog.ResolveId("small_charge");
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        ItemSlot stack = new((ushort)item, 2);
        bag.SetSlot(0, in stack);
        Guid account = Guid.NewGuid();
        CharacterRecord hero = new(Guid.NewGuid(), account, "Sapper", 1, default, 16f, 16f, 100f, 100f, 0, InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch);
        _ = await db.Accounts.TryCreateAsync(new AccountRecord(account, "sapper", "SAPPER", new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false));
        _ = await db.Characters.TryCreateAsync(hero);
        (AuthoritativeWorld World, RecordingSink Sink) Open()
        {
            RecordingSink sink = new();
            AuthoritativeWorld world = TestWorld.Create(sink, d => d with { ChunkDeltaStore = db.ChunkDeltas, CharacterStore = db.Characters, WorldRows = db.WorldRows });
            world.TryEnterWorld(1UL, hero).Status.Should().Be(OpStatus.Ok);
            return (world, sink);
        }

        (AuthoritativeWorld first, RecordingSink heard) = Open();
        first.EnqueueAttackInput(1UL, 0UL, new Vector2(80f, 16f), 0);
        first.StepFixedTick();
        heard.ChargesLit.Should().ContainSingle();
        await first.FlushDirtyPersistenceAsync();

        (AuthoritativeWorld second, RecordingSink after) = Open();
        second.Chunks.Chunks.GetOrCreate(0, 0).Props.Add(
            MapProp.Create(MapPropKind.Boulder, new PropSite((3, 0), new Vector2(112f, 16f)), 10f, isSolid: false, default));
        for (int i = 0; i < Burnt; i++)
        {
            second.StepFixedTick();
        }

        after.ChargesLit.Should().BeEmpty();
        second.Chunks.Props.TryGetPropAt(3, 0, out MapProp boulder).Should().BeTrue();
        boulder.Destructibility.IsDestroyed.Should().BeFalse();
    }

    [Fact]
    public void OneCharge_BreaksAtMostTwelveRocks()
    {
        Fixture f = new("ember_charge");
        // The row from the hero to the tile stays free.
        for (int x = 0; x <= 4; x++)
        {
            for (int y = -2; y <= 2; y++)
            {
                if (y != 0 || x > 2)
                {
                    f.Lay(MapPropKind.Boulder, x, y);
                }
            }
        }

        f.SetAt(2, 0);
        f.H.Step(Burnt);

        int broken = 0;
        for (int x = 0; x <= 4; x++)
        {
            for (int y = -2; y <= 2; y++)
            {
                broken += f.Broken(x, y) ? 1 : 0;
            }
        }

        broken.Should().Be(12);
        f.Broken(3, 0).Should().BeTrue("the nearest go first");
    }

    [Fact]
    public void AMotherlode_LosesNoMoreThanHalfAStage()
    {
        Fixture f = new("ember_charge");
        f.Lay(MapPropKind.Motherlode, 4, 0);
        f.TryProp(4, 0, out MapProp whole).Should().BeTrue();

        f.SetAt(2, 0);
        f.H.Step(Burnt);

        f.TryProp(4, 0, out MapProp after).Should().BeTrue();
        float lost = whole.Destructibility.CurrentDurability - after.Destructibility.CurrentDurability;
        lost.Should().BeGreaterThan(0f).And.BeLessThanOrEqualTo(whole.Destructibility.MaxDurability / 8f);
    }

    [Fact]
    public void ARockStruckByTwoBlastsInOneTick_GivesItsYieldOnce()
    {
        int once = YieldOf(second: false);

        YieldOf(second: true).Should().Be(once);

        static int YieldOf(bool second)
        {
            Fixture f = new("iron_charge");
            PlayerState other = f.Join(new Vector2(2.5f * Tile, 1.5f * Tile));
            f.Lay(MapPropKind.Boulder, 3, 0);
            f.SetAt(2, 0);
            if (second)
            {
                f.SetAt(other, 2, 0);
            }

            f.H.Step(Burnt);
            f.Broken(3, 0).Should().BeTrue();
            return f.H.World.GroundLootItemIds.Count();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGreatRock_PaysOnce_AndWhatItHoldsComes(bool twoCharges)
    {
        Fixture f = new("iron_charge", WithOneThingInEveryGreatRock);
        f.Lay(MapPropKind.GreatRock, 3, 0);
        PlayerState other = f.Join(new Vector2(2.5f * Tile, 1.5f * Tile));

        f.SetAt(2, 0);
        if (twoCharges)
        {
            f.SetAt(other, 2, 0);
        }

        f.H.Step(Burnt);

        f.Broken(3, 0).Should().BeTrue();
        f.Lying(f.H.Rules.ItemCatalog.ResolveId("mana_crystal")).Should().Be(9);
    }

    [Fact]
    public void AGreatRockAboveItsTier_Stands()
    {
        Fixture f = new("small_charge", WithOneThingInEveryGreatRock);
        f.Lay(MapPropKind.GreatRock, 3, 0);

        f.SetAt(2, 0);
        f.H.Step(Burnt);

        f.Untouched(3, 0).Should().BeTrue();
        f.Lying(f.H.Rules.ItemCatalog.ResolveId("mana_crystal")).Should().Be(0);
    }

    [Fact]
    public void AtOnesOwnFeet_ItTakesAShareOfFullHealth()
    {
        Fixture f = new("iron_charge");

        f.SetAt(0, 0);
        f.H.Step(TestWorld.TickRate * 3);
        f.H.Step(1);

        f.Health(f.H.Player).Should().BeInRange(65f, 70f, "35 of 100, and what heals in a tick or so");
    }

    [Fact]
    public void ItCanKill_AndTheDeathIsToldAsAnExplosion()
    {
        Fixture f = new("ember_charge");
        f.H.Simulation.Entities.SetHealth(f.H.Player.Entity, new HealthComponent(20f, 100f));

        f.SetAt(0, 0);
        f.H.Step(Burnt);

        f.H.Sinks.PlayerDeaths.Should().ContainSingle().Which.Death.Cause.Should().Be(DeathCause.Explosion);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheCreativeAndTheProtected_AreNotHurt(bool creative)
    {
        Fixture f = new("ember_charge");
        f.SetAt(0, 0);
        if (creative)
        {
            f.H.Player.SourceCharacter = f.H.Player.SourceCharacter with { Flags = f.H.Player.SourceCharacter.Flags | CharacterTraits.CreativeMode };
        }
        else
        {
            f.H.Player.ProtectedUntilTick = ulong.MaxValue;
        }

        f.H.Step(Burnt);

        f.Health(f.H.Player).Should().Be(100f);
    }

    [Fact]
    public void SettingOneDown_EndsProtection_AsAnyBlowDoes()
    {
        Fixture f = new("small_charge");
        f.H.Player.ProtectedUntilTick = ulong.MaxValue;

        f.SetAt(2, 0);

        f.H.IsProtected.Should().BeFalse();
    }

    [Fact]
    public void AnotherPlayerBesideIt_IsNotHurt()
    {
        Fixture f = new("ember_charge");
        PlayerState other = f.Join(new Vector2(3f * Tile, 0f));

        f.SetAt(2, 0);
        f.H.Step(Burnt);

        f.Health(other).Should().Be(100f);
    }

    [Fact]
    public void AVillagerBesideIt_IsNotHurt()
    {
        Fixture f = new("ember_charge");
        ulong villager = WorldProbe.Villagers(f.H.World).Spawn(new NpcActorProfile(
            EntityKind.Npc, WorldActorCatalog.GeneralTrader, "trader", 1, new Vector2(3f * Tile, 0f), 100f, 0f, 8f, 0f, 1UL));
        f.H.Simulation.TryGetEntityByNetworkId(villager, out Entity body).Should().BeTrue();

        f.SetAt(2, 0);
        f.H.Step(Burnt);

        f.H.Simulation.Entities.GetHealth(body).Current.Should().Be(100f);
        f.H.Sinks.CombatHits.Should().OnlyContain(h => h.DefenderNetworkId == f.H.Player.Session.PlayerNetworkId, "only the owner stands in reach to be hurt");
    }

    [Fact]
    public void AMonsterInReach_IsHurtByTheOneWhoSetIt()
    {
        Fixture f = new("small_charge");
        Entity mob = f.H.SpawnMonster(500f);

        f.SetAt(1, 0);
        f.H.Step(Burnt);

        f.H.Simulation.Entities.GetHealth(mob).Current.Should().BeLessThan(500f);
        f.H.Sinks.CombatHits.Should().Contain(h => h.AttackerNetworkId == f.H.Player.Session.PlayerNetworkId);
    }

    [Fact]
    public void AKillByIt_IsItsOwners()
    {
        Fixture f = new("small_charge");
        Entity mob = f.H.SpawnMonster(10f);

        f.SetAt(1, 0);
        f.H.Step(Burnt);

        f.H.Sinks.CombatHits.Should().Contain(h => h.IsKilled && h.AttackerNetworkId == f.H.Player.Session.PlayerNetworkId);
    }

    [Fact]
    public void ATamedPet_IsNotHurt()
    {
        PetWorldFixture f = new();
        _ = f.GivePet();
        Entity pet = f.Hero.Companion.Body.Entity;
        f.Hero.ProtectedUntilTick = ulong.MaxValue;
        float before = f.World.Simulation.Entities.GetHealth(pet).Current;
        f.Hero.Inventory.SetSlot(0, new ItemSlot((ushort)f.Economy.ItemRules.ItemCatalog.ResolveId("ember_charge"), 1));
        Vector2 at = f.World.Simulation.Entities.GetTransform(pet).Position;

        f.World.EnqueueAttackInput(PetWorldFixture.Conn, 0UL, at, 0);
        f.Step(1);
        f.Hero.Inventory.GetSlot(0).IsEmpty.Should().BeTrue("the charge left the hand");
        f.Step(Burnt);

        f.World.Simulation.Entities.IsAlive(pet).Should().BeTrue();
        f.World.Simulation.Entities.GetHealth(pet).Current.Should().Be(before);
    }

    [Fact]
    public void AnOwnerWhoHasLeft_BreaksTheRock_AndHurtsNobody()
    {
        Fixture f = new("iron_charge");
        Entity mob = f.H.SpawnMonster(500f);
        f.Lay(MapPropKind.Boulder, 2, 0);

        f.SetAt(1, 0);
        f.H.World.LeaveWorld(f.H.Player.Session.ConnectionId).Should().BeTrue();
        f.H.Step(Burnt);

        f.Broken(2, 0).Should().BeTrue();
        f.H.World.GroundLootItemIds.Should().NotBeEmpty();
        f.H.Simulation.Entities.GetHealth(mob).Current.Should().Be(500f);
        f.H.Sinks.CombatHits.Should().BeEmpty();
    }

    [Fact]
    public void AnOwnerWhoIsDeadWhenItGoesOff_BreaksTheRock_AndIsCreditedWithNothing()
    {
        Fixture f = new("iron_charge");
        Entity mob = f.H.SpawnMonster(10f);
        f.Lay(MapPropKind.Boulder, 2, 0);
        f.Lay(MapPropKind.Motherlode, 0, 2);

        f.SetAt(1, 1);
        f.H.Player.IsDead = true;
        f.H.Step(Burnt);

        f.Broken(2, 0).Should().BeTrue();
        f.Untouched(0, 2).Should().BeTrue();
        f.H.Simulation.Entities.GetHealth(mob).Current.Should().Be(10f);
        f.H.Sinks.CombatHits.Should().BeEmpty();
    }

    [Fact]
    public void AnOwnerWhomTheBlastKills_KeepsTheCreditForAllOfIt()
    {
        Fixture f = new("ember_charge");
        f.H.Simulation.Entities.SetHealth(f.H.Player.Entity, new HealthComponent(10f, 100f));
        _ = f.H.SpawnMonster(10f);
        f.Lay(MapPropKind.Motherlode, 2, 0);

        f.SetAt(1, 0);
        f.H.Step(Burnt);

        f.H.Player.IsDead.Should().BeTrue();
        f.H.Sinks.CombatHits.Should().Contain(h => h.IsKilled && h.AttackerNetworkId == f.H.Player.Session.PlayerNetworkId);
        f.Untouched(2, 0).Should().BeFalse("only an owner who is counted strikes a motherlode");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AWall_ShieldsAMonster_ButNotTheRockBehindIt(bool walled)
    {
        Fixture f = new("ember_charge");
        Entity mob = f.H.SpawnMonster(500f);
        f.H.Simulation.Entities.SetTransform(mob, f.H.Simulation.Entities.GetTransform(mob) with { Position = new Vector2(72f, 16f) });
        f.Lay(MapPropKind.Boulder, 1, 1);
        if (walled)
        {
            f.H.World.Chunks.Buildings.ForcePlaceStructure(1, 0, StructureKind.StoneWall);
        }

        f.SetAt(0, 0); // At the hero's own feet, this side of the wall.
        f.H.Step(Burnt);

        f.Broken(1, 1).Should().BeTrue();
        (f.H.Simulation.Entities.GetHealth(mob).Current < 500f).Should().Be(!walled);
    }

    [Fact]
    public void ASecondCharge_StaysInTheHand_WhileTheFirstBurns()
    {
        Fixture f = new("small_charge");

        f.SetAt(2, 0);
        f.H.Step(TestWorld.TickRate);
        f.SetAt(2, 0);

        f.Left().Should().Be(4);
        f.H.Step(Burnt);
        f.SetAt(2, 0);
        f.Left().Should().Be(3);
    }

    [Fact]
    public void InATown_NoChargeLeavesTheHand()
    {
        Fixture f = new("small_charge", d => d with { WorldKind = WorldKind.TownHub });

        f.SetAt(2, 0);

        f.Left().Should().Be(5);
    }

    [Theory]
    [InlineData(WorldGeneratorKinds.Tower)]
    [InlineData(WorldGeneratorKinds.Rift)]
    [InlineData(WorldGeneratorKinds.Warfield)]
    public void InTheTower_ARift_AndAGuildWar_NoChargeLeavesTheHand(string generator)
    {
        Fixture f = new("small_charge", d => d with { GeneratorKind = generator });

        f.SetAt(2, 0);

        f.Left().Should().Be(5);
    }

    [Fact]
    public void InADuel_NoChargeLeavesTheHand()
    {
        Fixture f = new("small_charge");
        PlayerState hero = f.H.Player;
        hero.Bout = new DuelFighter(new ActiveDuel(1U, hero.Session.ConnectionId, hero.Session.ConnectionId + 1UL, 0UL, TestWorld.TickRate), hero, hero);

        f.SetAt(2, 0);

        f.Left().Should().Be(5);
    }

    private static AuthoritativeWorldDependencies WithOneThingInEveryGreatRock(AuthoritativeWorldDependencies dependencies)
    {
        JsonNode treasure = JsonNode.Parse(
            ShippedDocuments.Read("treasure.json"), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })!;
        foreach (JsonNode? band in treasure["greatRocks"]!["bands"]!.AsArray())
        {
            band!["contents"] = JsonNode.Parse("""[{ "weight": 100, "item": "mana_crystal", "quantity": 9 }]""");
        }

        return dependencies with { Economy = GameEconomy.Load(ShippedDocuments.With(("treasure.json", treasure.ToJsonString()))) };
    }

    private sealed class Fixture
    {
        private readonly ushort _item;

        public Fixture(string charge, Func<AuthoritativeWorldDependencies, AuthoritativeWorldDependencies>? world = null)
        {
            this.H = new ActionHarness(world: world);
            this.H.Player.ProtectedUntilTick = 0UL;
            for (int x = -10; x <= 10; x++)
            {
                for (int y = -10; y <= 10; y++)
                {
                    _ = this.ChunkAt(x, y).Props.RemoveAll(static _ => true);
                }
            }

            // In the middle of tile (0, 0), so that the tile two along the row is just within reach.
            this.H.Simulation.Entities.SetTransform(this.H.Player.Entity, new Transform2D(new Vector2(Tile / 2f)));
            _item = (ushort)this.H.Rules.ItemCatalog.ResolveId(charge);
            this.H.Hold(new ItemSlot(_item, 5));
        }

        public ActionHarness H { get; }

        public int Left() => this.H.Player.Inventory.GetSlot(0).Quantity;

        public float Health(PlayerState player) => this.H.Simulation.Entities.GetHealth(player.Entity).Current;

        public PlayerState Join(Vector2 at)
        {
            PlayerState other = this.H.Join(at);
            this.H.Simulation.Entities.SetHealth(other.Entity, new HealthComponent(100f, 100f));
            other.ProtectedUntilTick = 0UL;
            other.Inventory.SetSlot(0, new ItemSlot(_item, 5));
            return other;
        }

        public void SetGround(int x, int y, in MapTile tile) =>
            this.ChunkAt(x, y).SetTile(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), tile);

        public MapTile[] GroundAround(int x, int y) =>
        [
            .. Enumerable.Range(-3, 7).SelectMany(dx => Enumerable.Range(-3, 7).Select(dy =>
                this.ChunkAt(x + dx, y + dy).GetTile(Chunk2D.ToLocalCoord(x + dx), Chunk2D.ToLocalCoord(y + dy)))),
        ];

        public int Lying(uint item) => this.H.World.LyingLoot.Entries.Where(e => e.Item.ItemId == item).Sum(e => e.Item.Quantity);

        public void SetAt(int tileX, int tileY) => this.SetAt(this.H.Player, tileX, tileY);

        public void SetAt(PlayerState player, int tileX, int tileY)
        {
            player.PendingAttackAbility = 0;
            player.PendingAttackAim = new Vector2((tileX + 0.5f) * Tile, (tileY + 0.5f) * Tile);
            player.HasPendingAttack = true;
            _ = this.H.Attack();
        }

        public void Lay(MapPropKind kind, int x, int y) =>
            this.ChunkAt(x, y).Props.Add(MapProp.Create(
                kind,
                new PropSite((Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y)), new Vector2((x + 0.5f) * Tile, (y + 0.5f) * Tile)),
                10f,
                isSolid: true,
                default));

        public bool TryProp(int x, int y, out MapProp prop) => this.H.World.Chunks.Props.TryGetPropAt(x, y, out prop);

        public bool Broken(int x, int y) => this.TryProp(x, y, out MapProp prop) && prop.Destructibility.IsDestroyed;

        public bool Untouched(int x, int y) =>
            this.TryProp(x, y, out MapProp prop) && prop.Destructibility.CurrentDurability == prop.Destructibility.MaxDurability;

        private Chunk2D ChunkAt(int x, int y) => this.H.World.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));
    }
}
