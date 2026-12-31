// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Pets.Combat;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures.Pets;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Systems;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class PetDashWorldTests
{
    private const float WalkSpeed = MovementSystem.BaseWalkSpeed;

    [Fact]
    public void A_pet_runs_ahead_only_while_its_owner_walks_and_never_past_64_px()
    {
        PetWorldFixture world = new();
        world.GivePet();
        Entity pet = world.Hero.Companion.Body.Entity;
        world.Step(PetWorldFixture.TickRate * 2);

        (float standing, _) = Run(world, pet, speed: 0f, seconds: 30);
        (float walking, int wellAhead) = Run(world, pet, WalkSpeed, seconds: 120);
        _ = Run(world, pet, speed: 0f, seconds: 3); // the run under way ends and the pet comes back
        (float resting, _) = Run(world, pet, speed: 0f, seconds: 10);

        standing.Should().BeLessThan(0f, "behind a standing owner it stays at the heel");
        walking.Should().BeInRange(40f, PetHabits.DashPixels, "it runs ahead of a walking owner");
        wellAhead.Should().BeGreaterThan(PetWorldFixture.TickRate * 3, "a run is long enough to be seen ahead");
        resting.Should().BeLessThan(0f, "standing still ends it");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Following_AWallJustAhead_KeepsThePetAtTheHeel(bool walled)
    {
        PetWorldFixture world = new();
        world.GivePet();
        Entity pet = world.Hero.Companion.Body.Entity;
        Vector2 spot = world.Position(world.Hero.Entity);
        float tile = world.World.Chunks.TileSize;
        (int x, int y) = ((int)MathF.Floor(spot.X / tile), (int)MathF.Floor(spot.Y / tile));
        for (int dy = -3; walled && dy <= 3; dy++)
        {
            world.World.Chunks.Buildings.ForcePlaceStructure(x + 1, y + dy, StructureKind.StoneWall);
        }

        world.Step(PetWorldFixture.TickRate * 2);
        float most = float.NegativeInfinity;

        // The hero walks without getting anywhere: held on the same spot, a tile west of the wall.
        for (int tick = 0; tick < PetWorldFixture.TickRate * 60; tick++)
        {
            world.World.Simulation.Entities.GetTransform(world.Hero.Entity).Position = spot;
            world.World.Simulation.Entities.GetVelocity(world.Hero.Entity).Linear = new Vector2(WalkSpeed, 0f);
            world.Step(1);
            most = MathF.Max(most, world.Position(pet).X - spot.X);
        }

        if (walled)
        {
            most.Should().BeLessThan(0f);
        }
        else
        {
            most.Should().BeGreaterThan(10f);
        }
    }

    [Fact]
    public void MoveLocked_APetRunningAheadAndBack_AllocatesNothing()
    {
        PetWorldFixture world = new();
        world.GivePet();
        world.Step(PetWorldFixture.TickRate * 2);
        PetMovement movement = new(world.World.Simulation, world.World.Chunks, PetWorldFixture.TickRate);
        PlayerState hero = world.Hero;
        world.World.Simulation.Entities.GetVelocity(hero.Entity).Linear = new Vector2(WalkSpeed, 0f);

        ulong tick = 0;
        AllocationResult window = AllocationProbe.Measure(1800, warmupIterations: 1800, _ =>
            movement.MoveLocked(hero.Companion, hero.Entity, Entity.Null, ++tick));

        window.Bytes.Should().Be(0, window.ToString());
    }

    // Walks the hero east, or lets them stand, and gives the farthest the pet was east of them (the heel is west) and on how many ticks it was well ahead. After
    // every tick both are set back by the way the hero went, so that the walk is as long as wanted over the same ground.
    private static (float Most, int WellAhead) Run(PetWorldFixture world, Entity pet, float speed, int seconds)
    {
        Entity hero = world.Hero.Entity;
        Vector2 spot = world.Position(hero);
        float most = float.NegativeInfinity;
        int wellAhead = 0;
        for (int tick = 0; tick < PetWorldFixture.TickRate * seconds; tick++)
        {
            world.World.Simulation.Entities.GetVelocity(hero).Linear = new Vector2(speed, 0f);
            world.Step(1);
            Vector2 went = world.Position(hero) - spot;
            world.World.Simulation.Entities.GetTransform(hero).Position -= went;
            world.World.Simulation.Entities.GetTransform(pet).Position -= went;

            // The first second of standing still is the run under way coming back.
            if (speed > 0f || tick > PetWorldFixture.TickRate)
            {
                float ahead = world.Position(pet).X - world.Position(hero).X;
                most = MathF.Max(most, ahead);
                wellAhead += ahead >= PetHabits.DashShortestPixels - PetHabits.HeelSlackPixels ? 1 : 0;
            }
        }

        return (most, wellAhead);
    }
}
