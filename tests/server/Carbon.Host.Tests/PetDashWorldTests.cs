// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Creatures.Pets;
using Carbon.Maps.Building.Structures;
using Carbon.Simulation.ECS;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class PetDashWorldTests
{
    private const float WalkSpeed = 120f;

    [Fact]
    public void A_pet_runs_ahead_only_while_its_owner_walks_and_never_past_64_px()
    {
        PetWorldFixture world = new();
        world.GivePet();
        Entity pet = world.Hero.Companion.Body.Entity;
        world.Step(PetWorldFixture.TickRate * 2);

        float standing = Run(world, pet, speed: 0f, seconds: 30);
        float walking = Run(world, pet, WalkSpeed, seconds: 120);
        _ = Run(world, pet, speed: 0f, seconds: 3); // the run under way ends and the pet comes back
        float resting = Run(world, pet, speed: 0f, seconds: 10);

        standing.Should().BeLessThan(0f, "behind a standing owner it stays at the heel");
        walking.Should().BeInRange(40f, PetHabits.DashPixels, "it runs ahead of a walking owner");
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

    // Walks the hero to and fro, or lets them stand: the farthest the pet was east of them while they walked east, where
    // the heel is behind.
    private static float Run(PetWorldFixture world, Entity pet, float speed, int seconds)
    {
        const int Leg = PetWorldFixture.TickRate * 4;
        PlayerState hero = world.Hero;
        float most = float.NegativeInfinity;
        for (int tick = 0; tick < PetWorldFixture.TickRate * seconds; tick++)
        {
            float way = tick / Leg % 2 == 0 ? 1f : -1f;
            world.World.Simulation.Entities.GetVelocity(hero.Entity).Linear = new Vector2(way * speed, 0f);
            world.Step(1);

            // Once the turn at the end of a leg is behind the pet.
            if (speed == 0f || (way > 0f && tick % Leg > PetWorldFixture.TickRate * 3 / 2))
            {
                most = MathF.Max(most, world.Position(pet).X - world.Position(hero.Entity).X);
            }
        }

        return most;
    }
}
