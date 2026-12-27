// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Application.World.Players;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Creatures.Definitions;
using Carbon.Maps.Building.Structures;
using Carbon.Simulation.ECS;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-144: what hides a target and what stops a body are two questions.</summary>
public sealed class SightAndWayWorldTests
{
    [Theory]
    [InlineData(SightGround.Sword, 1)]
    [InlineData(SightGround.Bow, 4)]
    public void Hero_InDeepWater_HurtsAWaterMonster(uint weapon, int tilesAway)
    {
        SightGround ground = SightGround.Sea();
        _ = ground.Enter(0, 0, weapon);
        Entity eel = ground.Summon("abyss_eel", tilesAway, 0);
        float before = ground.Health(eel);

        ground.Attack(ground.Position(eel));

        ground.Health(eel).Should().BeLessThan(before);
    }

    [Theory]
    [InlineData(SightGround.Sword, 1)]
    [InlineData(SightGround.Bow, 4)]
    public void Hero_OnTheShore_HurtsAMonsterInDeepWater(uint weapon, int tilesAway)
    {
        SightGround ground = SightGround.Sea();
        ground.Land(-4, -3, 0, 3);
        _ = ground.Enter(0, 0, weapon);
        Entity eel = ground.Summon("abyss_eel", tilesAway, 0);
        float before = ground.Health(eel);

        ground.Attack(ground.Position(eel));

        ground.Health(eel).Should().BeLessThan(before);
    }

    [Fact]
    public void Hero_OnABridgeOverDeepWater_ShootsAWaterMonster()
    {
        SightGround ground = SightGround.Sea();
        for (int x = -3; x <= 3; x++)
        {
            ground.Build(x, 0, StructureKind.WoodBridge);
        }

        _ = ground.Enter(0, 0, SightGround.Bow);
        Entity eel = ground.Summon("abyss_eel", 0, 4);
        float before = ground.Health(eel);

        ground.Attack(ground.Position(eel));

        ground.Health(eel).Should().BeLessThan(before);
    }

    [Theory]
    [InlineData(SightGround.Sword, 2)]
    [InlineData(SightGround.Bow, 4)]
    public void Hero_DoesNotStrikeThroughAWallInTheWater(uint weapon, int tilesAway)
    {
        SightGround ground = SightGround.Sea();
        for (int y = -8; y <= 8; y++)
        {
            ground.Build(1, y, StructureKind.StoneWall);
        }

        _ = ground.Enter(0, 0, weapon);
        Entity eel = ground.Summon("abyss_eel", tilesAway, 0);
        float before = ground.Health(eel);

        ground.Attack(ground.Position(eel));

        ground.Health(eel).Should().Be(before);
    }

    [Fact]
    public void Dash_FromDeepWater_CarriesTheHeroForward()
    {
        SightGround ground = SightGround.Sea();
        PlayerState hero = ground.Enter(0, 0);
        LearnDash(hero);
        float before = ground.HeroPosition.X;

        ground.Attack(ground.HeroPosition + new Vector2(200f, 0f), AbilityInputEncoding.EncodeSkill(TestSkillIds.ShadowDashId), ticks: 1);

        ground.HeroPosition.X.Should().BeGreaterThan(before + 40f);
    }

    [Fact]
    public void Dash_TowardsAWall_EndsBeforeIt()
    {
        SightGround ground = SightGround.Sea();
        ground.Land(-3, -3, 6, 3);
        ground.Build(2, 0, StructureKind.StoneWall);
        PlayerState hero = ground.Enter(0, 0);
        LearnDash(hero);

        ground.Attack(ground.HeroPosition + new Vector2(200f, 0f), AbilityInputEncoding.EncodeSkill(TestSkillIds.ShadowDashId), ticks: 1);

        ground.HeroPosition.X.Should().BeInRange(SightGround.Centre(0, 0).X + 16f, SightGround.Corner(2, 0).X - 7f);
    }

    [Fact]
    public void Shot_BornPastTheCornerOfTwoWalls_GoesNoFurther()
    {
        SightGround ground = SightGround.Sea();
        ground.Land(-3, -3, 6, 6);
        ground.Build(1, 0, StructureKind.StoneWall);
        ground.Build(0, 1, StructureKind.StoneWall);
        _ = ground.Enter(0, 0, SightGround.Bow);
        ground.MoveHero(SightGround.Corner(1, 1) - new Vector2(7f, 7f));
        Entity slime = ground.Summon("wild_slime", 3, 3);
        float before = ground.Health(slime);

        ground.Attack(ground.Position(slime));

        ground.Health(slime).Should().Be(before);
    }

    [Fact]
    public void Shot_FromTheFootOfACliff_DoesNotClimbIt()
    {
        SightGround ground = SightGround.Sea();
        ground.Land(-3, 0, 3, 3);
        ground.Land(-3, -6, 3, -1, height: 1);
        _ = ground.Enter(0, 0, SightGround.Bow);
        ground.MoveHero(SightGround.Corner(0, 0) + new Vector2(16f, 7.5f));
        Entity slime = ground.Summon("wild_slime", 0, -4);
        float before = ground.Health(slime);

        ground.Attack(ground.Position(slime));

        ground.Health(slime).Should().Be(before);
    }

    [Fact]
    public void Summon_BesideAClosedWall_StandsOnTheCallersSide()
    {
        SightGround ground = SightGround.Sea();
        ground.Land(-6, -6, 6, 6);
        for (int y = -6; y <= 6; y++)
        {
            ground.Build(1, y, StructureKind.StoneWall);
        }

        PlayerState hero = ground.Enter(-5, 0);
        hero.IsGodMode = true;
        Entity caller = ground.Summon("wild_slime", 0, 0);
        ground.World.Simulation.Entities.SetTransform(caller, new Simulation.ECS.Components.Transform2D(SightGround.Corner(1, 0) - new Vector2(9f, -16f)));

        ground.World.Simulation.Events.Publish(new AttackUtilityEvent(caller, SummoningProfile("wild_slime"), 0f, 2));
        ground.World.StepFixedTick();

        ReadOnlySpan<int> slots = ground.World.Simulation.Entities.GetPool<AiBrainComponent>().EntitySlots;
        slots.Length.Should().Be(3);
        foreach (int slot in slots)
        {
            ground.Position(ground.World.Simulation.Entities.GetEntity(slot)).X.Should().BeLessThan(SightGround.Corner(1, 0).X);
        }
    }

    [Fact]
    public void ShooterOnLand_StruckByASwimmer_ShootsBack()
    {
        SightGround ground = SightGround.Sea();
        ground.Land(3, -4, 9, 4);
        PlayerState hero = ground.Enter(-1, 0, SightGround.Bow);
        Entity archer = ground.Summon("skeleton_archer", 4, 0);
        float before = ground.Health(archer);

        ground.Attack(ground.Position(archer));
        ground.Health(archer).Should().BeLessThan(before, "the shot landed");
        float heroAfterShot = ground.Health(hero.Entity);
        ground.Pass(150);

        ground.Health(hero.Entity).Should().BeLessThan(heroAfterShot);
    }

    [Fact]
    public void ShooterOnLand_NotStruck_LeavesASwimmerAlone()
    {
        SightGround ground = SightGround.Sea();
        ground.Land(3, -4, 9, 4);
        PlayerState hero = ground.Enter(-1, 0, SightGround.Bow);
        Entity archer = ground.Summon("skeleton_archer", 4, 0);
        float before = ground.Health(hero.Entity);

        ground.Pass(150);

        ground.World.Simulation.Entities.GetComponent<AiBrainComponent>(archer).TargetEntity.Should().Be(Entity.Null);
        ground.Health(hero.Entity).Should().Be(before);
    }

    private static void LearnDash(PlayerState hero)
    {
        hero.Progression.SetSkillRank(TestSkillIds.ShadowDashId, 1);
        _ = hero.Progression.TryAutoAssignSkill(TestSkillIds.ShadowDashId);
    }

    private static ushort SummoningProfile(string summoned)
    {
        Creatures.CreatureContent creatures = TestCreatures.WithoutWanderers();
        for (ushort id = 0; id < creatures.Catalog.AttackProfiles.Length; id++)
        {
            if (creatures.Catalog.TryGetAttackProfileDefinition(id, out AttackProfileDefinition? profile) &&
                profile!.SummonMonsterId == summoned)
            {
                return id;
            }
        }

        throw new InvalidOperationException($"no attack calls {summoned}");
    }
}
