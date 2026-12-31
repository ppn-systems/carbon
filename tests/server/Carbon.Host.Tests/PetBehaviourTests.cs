// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Pets;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Data;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>How a following pet moves, fights, hungers and points, through a real world (ADR-104).</summary>
public sealed class PetBehaviourTests
{
    private const ulong Conn = PetWorldFixture.Conn;
    private const int TickRate = PetWorldFixture.TickRate;

    [Fact]
    public void Pet_LeftBehindByMoreThanTheTeleportDistance_ComesToItsOwner()
    {
        PetWorldFixture f = new();
        _ = f.GivePet();
        Vector2 far = f.Position(f.Hero.Entity) + new Vector2(384f, 0f);

        f.MoveHero(far);
        f.Step(3);

        Vector2.Distance(f.Position(f.Hero.Companion.Body.Entity), far).Should().BeLessThan(40f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Pet_DoesNotBiteWhatStandsBehindAWall(bool wall)
    {
        PetWorldFixture f = new();
        PetRecord pet = f.GivePet();
        Entity target = f.SpawnMonster("rock_golem", health: 1f, tiles: 3f, maxHealth: 100_000f);
        Vector2 hero = f.Position(f.Hero.Entity);
        int x = (int)System.MathF.Floor(hero.X / 32f);
        int y = (int)System.MathF.Floor(hero.Y / 32f);
        for (int dy = -4; wall && dy <= 4; dy++)
        {
            f.World.Chunks.Buildings.ForcePlaceStructure(x + 1, y + dy, StructureKind.WoodWall);
        }

        f.Hero.Companion.Aim.NoteStruck(target, ulong.MaxValue);

        // Put the pet beside the monster: only the owner's sight of it decides now, not the pet's way there.
        f.World.Simulation.Entities.SetTransform(f.Hero.Companion.Body.Entity, new Transform2D(f.Position(target) - new Vector2(16f, 0f)));
        f.Step(6 * TickRate);

        f.Sink.CombatHits.Any(h => h.DefenderNetworkId == f.NetworkId(target)).Should().Be(!wall);
        (pet.Health < 1f).Should().Be(!wall, "a pet takes hits only from a monster it goes for");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SlowingPet_SlowsAMonsterButNotTheEventBoss(bool boss)
    {
        WorldBossFixture f = new();
        f.Raise();
        f.Move(1UL, f.BossPosition + new Vector2(48f, 0f));
        PlayerState hero = f.Player(1UL);
        hero.IsGodMode = true;
        hero.Pets.TryAdd(103).Should().BeTrue("the frost wolf slows");
        hero.Pets.TryChoose(0).Should().BeTrue();
        f.Step(1);
        Entity target = boss ? f.World.BossFight.Entity : Golem(f.World, f.World.Simulation.Entities.GetTransform(hero.Entity).Position + new Vector2(32f, 0f));
        hero.Companion.Aim.NoteStruck(target, ulong.MaxValue);
        float before = f.World.Simulation.Entities.GetHealth(target).Current;

        f.Step(3 * TickRate);

        f.World.Simulation.Entities.GetHealth(target).Current.Should().BeLessThan(before, "the pet bit it");
        WorldProbe.HasStatus(f.World, target, "slowed").Should().Be(!boss);
    }

    [Fact]
    public void WarningPet_SendsNoSecondStatusWhileItsHintDriftsWithinATile()
    {
        PetWorldFixture f = new();
        Entity monster = f.SpawnMonster("rock_golem", health: 1f, tiles: 8f, maxHealth: 100_000f);
        _ = f.GivePet(species: 131);
        f.Step(2 * TickRate);
        Vector2 at = f.Position(monster);
        f.LastStatus.HasHint.Should().BeTrue();
        int sent = f.StatusCount;

        f.World.Simulation.Entities.SetTransform(monster, new Transform2D(at + new Vector2(16f, 0f)));
        f.Step(2 * TickRate);

        f.StatusCount.Should().Be(sent);

        f.World.Simulation.Entities.SetTransform(monster, new Transform2D(at + new Vector2(48f, 0f)));
        f.Step(2 * TickRate);

        f.StatusCount.Should().Be(sent + 1);
        f.LastStatus.HintX.Should().Be(at.X + 48f);
    }

    [Fact]
    public void ProspectingPet_PointsAtTheNearestOre()
    {
        PetWorldFixture f = new();
        Vector2 hero = f.Position(f.Hero.Entity);
        int x = (int)System.MathF.Floor(hero.X / 32f);
        int y = (int)System.MathF.Floor(hero.Y / 32f);
        AddOre(f, x - 6, y);
        AddOre(f, x + 1, y);
        AddOre(f, x, y + 4);
        _ = f.GivePet(species: 102);

        f.Step(4 * TickRate);

        f.LastStatus.HasHint.Should().BeTrue();
        new Vector2(f.LastStatus.HintX, f.LastStatus.HintY).Should().Be(new Vector2((x + 1.5f) * 32f, (y + 0.5f) * 32f));
    }

    [Fact]
    public void HungryPet_NeitherFightsNorGrowsButRecovers()
    {
        PetWorldFixture f = new();
        PetRecord pet = f.GivePet();
        WorldProbe.SetPet(pet, fullness: 0f);
        WorldProbe.SetPet(pet, health: 0.5f);

        f.Step(3 * TickRate);

        pet.Health.Should().BeApproximately(0.5f + (3f / 60f), 0.0001f);

        Entity target = f.SpawnMonster("wild_slime", health: 1f, maxHealth: 1f);
        f.Hero.Companion.Aim.NoteStruck(target, ulong.MaxValue);
        f.Step(3 * TickRate);
        f.Sink.CombatHits.Should().BeEmpty();
        f.Attack(1);
        f.Step(TickRate);

        f.World.Simulation.Entities.IsAlive(target).Should().BeFalse("its owner killed it");
        pet.Experience.Should().Be(0U);
    }

    [Fact]
    public void Pets_OfTwoOwnersAtOneMonster_EachCountForTheirOwnOwner()
    {
        WorldBossFixture f = new(players: 2);
        f.Raise();
        PlayerState[] heroes = [f.Player(1UL), f.Player(2UL)];
        float before = f.BossHealth;
        for (int i = 0; i < heroes.Length; i++)
        {
            f.Move((ulong)i + 1UL, f.BossPosition + new Vector2(48f, i * 16f));
            heroes[i].IsGodMode = true;
            heroes[i].Pets.TryAdd(101).Should().BeTrue();
            heroes[i].Pets.TryChoose(0).Should().BeTrue();
        }

        f.Step(1);
        foreach (PlayerState hero in heroes)
        {
            hero.Companion.Aim.NoteStruck(f.World.BossFight.Entity, ulong.MaxValue);
        }

        f.Step(5 * TickRate);

        float[] damage = [.. heroes.Select(hero => f.World.BossFight.ShareOf(hero.SourceCharacter.Id).Damage)];
        damage.Should().OnlyContain(d => d > 0f);
        damage.Sum().Should().BeApproximately(before - f.BossHealth, 0.5f);
    }

    [Fact]
    public void Owner_WhoLeaves_TakesThePetOutOfTheWorldAndFreesItsIdentity()
    {
        PetWorldFixture f = new();
        _ = f.GivePet();
        Entity pet = f.Hero.Companion.Body.Entity;
        ulong id = f.Hero.Companion.Body.NetworkId;
        WorldProbe.PetIdentities(f.World).TryResolve(id, out _).Should().BeTrue();
        WorldProbe.HoldsPetIdentity(f.World, id).Should().BeTrue();

        f.World.LeaveWorld(Conn).Should().BeTrue();
        f.Step(1);

        f.World.Simulation.Entities.IsAlive(pet).Should().BeFalse();
        WorldProbe.PetIdentities(f.World).TryResolve(id, out _).Should().BeFalse();
        WorldProbe.HoldsPetIdentity(f.World, id).Should().BeFalse();
    }

    private static void AddOre(PetWorldFixture f, int x, int y) =>
        f.World.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)).Props.Add(
            MapProp.Create(
                MapPropKind.CopperVein,
                new PropSite((Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y)), new Vector2(x * 32f, y * 32f)),
                12f,
                isSolid: false,
                default));

    // A sturdy monster that stands still, beside the event boss.
    private static Entity Golem(AuthoritativeWorld world, Vector2 at)
    {
        MonsterCatalog catalog = WorldProbe.Creatures(world);
        CreatureContent creatures = TestCreatures.WithoutWanderers();
        ushort index = catalog.GetIndex("rock_golem");
        ScaledMonsterStats stats = new MonsterScaling(creatures.Spawning).Compute(0f, false, catalog.GetDefinition(index));
        Entity monster = MonsterFactory.Spawn(
            world.Simulation, catalog, new MonsterBirth(index, at, stats, creatures.Spawning.MonsterLayer, creatures.Spawning.TargetLayerMask));
        world.StepFixedTick();
        world.Simulation.Entities.SetComponent(
            monster,
            world.Simulation.Entities.GetComponent<AiBrainComponent>(monster) with { AggroRadius = 0f, MoveSpeed = 0f, PatrolRadius = 0f, State = AiState.Idle });
        world.Simulation.Entities.SetHealth(monster, new HealthComponent(100_000f, 100_000f));
        world.Simulation.Entities.SetTransform(monster, new Transform2D(at));
        return monster;
    }
}
