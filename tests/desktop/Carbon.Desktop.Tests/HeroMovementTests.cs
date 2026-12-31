// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Characters;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Tests.RecordedRun;
using Carbon.Simulation.ECS.Systems;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the local hero's water and stamina meter show, through what a scene reads.</summary>
public sealed class HeroMovementTests
{
    [Fact]
    public async Task LocalWater_AboardOrFlying_IsDry()
    {
        HeroActsRun run = new();
        await using (run.ConfigureAwait(true))
        {
            await run.ConnectAsync().ConfigureAwait(true);
            run.Enter(new Vector2(16f, 16f));
            run.Numbers();
            run.Step(1);
            run.MoveTo(OpenWater(run));
            run.Session.LocalWater.Depth.Should().BeGreaterThan(0f, "the hero is in the water");

            run.Hold("wood_boat");
            run.Session.LocalWater.Should().Be(default(WaterView), "a boat keeps the hero dry");

            run.Hold(null);
            run.Numbers(traits: CharacterTraits.CreativeMode);
            run.Session.TrySetCreativeFlight(true).Should().BeTrue();
            run.Session.LocalWater.Should().Be(default(WaterView), "a flyer is over the water");

            run.Session.TrySetCreativeFlight(false).Should().BeTrue();
            run.Session.LocalWater.Depth.Should().BeGreaterThan(0f);
        }
    }

    [Fact]
    public async Task SignOut_SpentAndExhaustedMeter_IsFullForTheNextCharacter()
    {
        HeroActsRun run = new();
        await using (run.ConfigureAwait(true))
        {
            await run.ConnectAsync().ConfigureAwait(true);
            run.Enter(new Vector2(16f, 16f));
            run.Numbers(stamina: 10f);
            run.Exhausted();
            run.Session.LocalPlayerStamina.Should().Be(10f);
            run.Session.LocalPlayerStaminaExhausted.Should().BeTrue();

            await run.Session.LogoutAsync().ConfigureAwait(true);

            run.Session.LocalPlayerStamina.Should().Be(100f);
            run.Session.LocalPlayerStaminaExhausted.Should().BeFalse();
        }
    }

    // The first stretch of water the seed has, wide enough to stand in.
    private static Vector2 OpenWater(HeroActsRun run)
    {
        float size = run.TileSize;
        for (int y = 8; y < 600; y++)
        {
            for (int x = 8; x < 600; x++)
            {
                bool open = true;
                for (int dy = -2; open && dy <= 2; dy++)
                {
                    for (int dx = -2; open && dx <= 2; dx++)
                    {
                        Vector2 at = new((x + dx + 0.5f) * size, (y + dy + 0.5f) * size);
                        open = MovementSystem.IsAfloat(100f, at, run.Session.ChunkWorld.Physics);
                    }
                }

                if (open)
                {
                    return new Vector2((x + 0.5f) * size, (y + 0.5f) * size);
                }
            }
        }

        throw new InvalidOperationException("The seed has no open water.");
    }
}
