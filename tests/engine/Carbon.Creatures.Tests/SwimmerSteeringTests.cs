// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Combat.Cooldowns;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Maps.Hydrology;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>A water creature finds its way in its own water: it circles, backs off and flees, and stops at the shore.</summary>
public sealed class SwimmerSteeringTests
{
    private const float Tile = LakeArena.Tile;

    [Fact]
    public void Tick_JellyOnADeepTileWithASwimmerInItsBand_CirclesInsideItsTiers()
    {
        LakeArena arena = new();
        Entity jelly = arena.SpawnMonster("drift_jelly", LakeArena.At(9, 6));
        Entity swimmer = SpawnSwimmer(arena, arena.Position(jelly) + new Vector2(0f, 110f));
        Cool(arena.World, arena.Catalog, jelly);
        Vector2 start = arena.Position(jelly);
        float farthest = 0f;

        Run(arena, jelly, "drift_jelly", 150, () => farthest = MathF.Max(farthest, Vector2.Distance(start, arena.Position(jelly))));

        arena.World.Entities.GetComponent<AiBrainComponent>(jelly).TargetEntity.Should().Be(swimmer);
        farthest.Should().BeGreaterThan(12f, "it circles the swimmer instead of hanging still");
    }

    [Fact]
    public void Tick_JellyWithASwimmerTooNear_BacksOff()
    {
        LakeArena arena = new();
        Entity jelly = arena.SpawnMonster("drift_jelly", LakeArena.At(9, 8));
        Entity swimmer = SpawnSwimmer(arena, LakeArena.At(9, 9));
        float start = arena.Distance(jelly, swimmer);

        Run(arena, jelly, "drift_jelly", 60, static () => { });

        arena.Distance(jelly, swimmer).Should().BeGreaterThan(start + Tile);
    }

    [Fact]
    public void Tick_WoundedPiranha_LeavesInItsWater()
    {
        LakeArena arena = new();
        Entity piranha = arena.SpawnMonster("piranha_slime", LakeArena.At(9, 7));
        Entity swimmer = SpawnSwimmer(arena, LakeArena.At(9, 8));
        arena.StepTick();
        HealthComponent health = arena.World.Entities.GetHealth(piranha);
        arena.World.Entities.SetHealth(piranha, new HealthComponent(health.Max * 0.1f, health.Max));
        float start = arena.Distance(piranha, swimmer);

        Run(arena, piranha, "piranha_slime", 30, static () => { });

        arena.Distance(piranha, swimmer).Should().BeGreaterThan(start + (2f * Tile), "a fleeing piranha gets away");
    }

    [Theory]
    [InlineData(70f, 85f)]
    [InlineData(70f, -85f)]
    public void Tick_JellyAtTheShore_CirclesAlongItWithoutPushingAgainstIt(float eastward, float southward)
    {
        LakeArena arena = new();
        float westShore = 8f * Tile; // Medium, its water, starts here; Shallow to the west is not its own
        Entity jelly = arena.SpawnMonster("drift_jelly", new Vector2(westShore + 10f, LakeArena.Centre(8).Y));
        _ = SpawnSwimmer(arena, arena.Position(jelly) + new Vector2(eastward, southward));
        Cool(arena.World, arena.Catalog, jelly);
        Vector2 start = arena.Position(jelly);
        float farthest = 0f;

        for (int t = 0; t < 150; t++)
        {
            Vector2 before = arena.Position(jelly);
            arena.StepTick();
            Vector2 expected = before + (arena.World.Entities.GetVelocity(jelly).Linear * (float)LakeArena.TickSeconds);
            Vector2.Distance(arena.Position(jelly), expected).Should().BeLessThan(0.01f, $"the shore stopped it at tick {t}");
            farthest = MathF.Max(farthest, Vector2.Distance(start, arena.Position(jelly)));
        }

        farthest.Should().BeGreaterThan(12f, "it moves along the shore");
    }

    [Fact]
    public void Decide_LandCasterWhoseCircleLeadsIntoDeepWater_TakesTheNextOpenWay()
    {
        // Water that walls no ray, so only the ground tells the caster that way is closed.
        foreach (int side in new[] { -1, 1 })
        {
            // Off the middle of its tile, towards the water.
            Vector2 caster = FightArena.At(20, 20) + new Vector2(8f * side, 0f);
            FightArena arena = new();
            arena.Ground.Water(side < 0 ? 0 : 21, 0, side < 0 ? 19 : 63, 63, 4);
            Entity wraith = arena.SpawnMonster("ash_wraith", caster);
            // Airborne in a jump it has a mask that asks the ground, which the mask of a standing walker does not.
            Collider2D collider = arena.World.Entities.GetCollider(wraith);
            arena.World.Entities.SetCollider(wraith, collider with { Mask = uint.MaxValue & ~TerrainMask.Grounded });
            Entity player = arena.SpawnPlayer(caster + new Vector2(0f, arena.Catalog.GetPreferredRange(arena.Catalog.GetIndex("ash_wraith"))));
            Cool(arena.World, arena.Catalog, wraith);
            arena.Engage(wraith, player);

            arena.Decide();

            Vector2 velocity = arena.World.Entities.GetVelocity(wraith).Linear;
            velocity.Should().NotBe(Vector2.Zero, $"water lies {(side < 0 ? "west" : "east")}, the other ways are open");
            arena.Ground.GetMoveSpeedMultiplier(caster + (Vector2.Normalize(velocity) * 16f), arena.World.Entities.GetCollider(wraith).Mask)
                .Should().BeGreaterThan(0f);
        }
    }

    [Theory]
    [InlineData(10UL)]
    [InlineData(60UL)]
    public void Tick_LandCasterAtALake_CirclesOnDryLandOrItsWadingDepth(ulong startTick)
    {
        LakeArena arena = new();
        Entity wraith = arena.SpawnMonster("ash_wraith", new Vector2((9f * Tile) - 9f, LakeArena.Centre(8).Y)); // deep starts at tile 9
        _ = arena.SpawnPlayer(arena.Position(wraith) + new Vector2(0f, 150f));
        arena.SkipTo(startTick);
        Cool(arena.World, arena.Catalog, wraith);
        Vector2 start = arena.Position(wraith);

        for (int t = 0; t < 40; t++)
        {
            arena.StepTick();
            arena.Map.Water.GetWaterTierAt(arena.Position(wraith)).Should().BeOneOf(
                WaterDepthTier.Dry, WaterDepthTier.Shore, WaterDepthTier.Shallow, WaterDepthTier.Medium);
        }

        Vector2.Distance(start, arena.Position(wraith)).Should().BeGreaterThan(12f);
    }

    // Between two shots: nothing is ready, so only its place is left to decide.
    private static void Cool(WorldSimulation world, MonsterCatalog catalog, Entity monster)
    {
        CooldownTracker cooldowns = world.Entities.GetAttachmentStore<CooldownTracker>()
            .GetOrAdd(monster, static () => new CooldownTracker());
        catalog.GetAttackProfileRange(world.Entities.GetComponent<MonsterComponent>(monster).MonsterIndex, out ushort first, out int count);
        for (int p = 0; p < count; p++)
        {
            cooldowns.StartCooldown((ushort)(first + p), 0UL, 100_000U);
        }
    }

    private static Entity SpawnSwimmer(LakeArena arena, Vector2 position)
    {
        Entity swimmer = arena.SpawnPlayer(position);
        Collider2D collider = arena.World.Entities.GetCollider(swimmer);
        arena.World.Entities.SetCollider(swimmer, collider with { Mask = uint.MaxValue & ~TerrainMask.DeepWater });
        return swimmer;
    }

    private static void Run(LakeArena arena, Entity creature, string id, int ticks, Action afterTick)
    {
        WaterHabitat habitat = arena.Catalog.GetDefinition(arena.Catalog.GetIndex(id)).Habitat!.Value;
        for (int t = 0; t < ticks; t++)
        {
            arena.StepTick();
            WaterDepthTier under = arena.Map.Water.GetWaterTierAt(arena.Position(creature));
            habitat.Contains(under).Should().BeTrue($"'{id}' left its water for {under} at tick {t}");
            afterTick();
        }
    }
}
