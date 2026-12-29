// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.SeaPlaces;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Growth;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Maps.Landmarks.Places;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Progression.Serialization;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// A whole fight for a wreck as a player of its stage has it (ADR-211 D3): a bow, iron armour and a sailing boat, no potion
/// and no skill, taking the guards one by one and coming up for breath.
/// </summary>
public sealed class SeaPlaceFightTests(ITestOutputHelper output)
{
    private const ulong Conn = JourneyWorlds.Conn;
    private const int Second = 30;
    private const float Tile = 32f;
    private const int Stage = 29;
    private const byte Forge = 5;
    private const ushort CrystalBow = 26;
    private const float Standoff = 150f;
    private const float Shot = 270f;
    private const ushort SailingBoat = 404;

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(390UL)]
    public async Task HeroOfTheStage_ClearsAWreck_ComingUpForBreathNoMoreThanTwice(ulong entropy)
    {
        GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
        JourneyWorlds worlds = await JourneyWorlds.StartAsync(
            enters: static (hero, _) => Grown(hero, Stage), configure: d => d with { Economy = economy, Entropy = TestGameplayEntropy.Create(entropy) }).ConfigureAwait(true);
        SeaSites sites = ((IPlaceWorld)worlds.World.Chunks.Generator).Places.OfType<SeaSites>().First();
        sites.TryFindNearest(0, 0, 3, out PlaceSite site).Should().BeTrue();
        worlds.StandOn(site.TileX - 30, site.TileY);
        InventoryContainer bag = worlds.Hero.Inventory;
        bag.SetSlot(0, new ItemSlot(CrystalBow, 1, Durability: 2000f, UpgradeLevel: Forge));
        bag.SetSlot(1, new ItemSlot(SailingBoat, 1, InstanceId: 5, Durability: 300f));
        for (int i = 0; i < 4; i++)
        {
            bag.SetSlot(36 + i, new ItemSlot((uint)(17 + i), 1, InstanceId: (ulong)(10 + i), Durability: 2000f, UpgradeLevel: Forge));
        }

        worlds.World.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);
        for (int i = 0; i < 3 * Second; i++)
        {
            worlds.Directory.StepFixedTick();
        }

        worlds.World.SeaWatches!.TryGet(site.TileX, site.TileY, out SeaPlace? place).Should().BeTrue();
        Run run = Fight(worlds, place!);
        output.WriteLine(
            $"{place!.Left} guards left after {run.Ticks / Second} s, surfaced {run.Surfaced} times, " +
            $"least life {run.LeastLife:0}, least breath {run.LeastBreath:0} s");

        place.Left.Should().Be(0, "every guard fell");
        run.Died.Should().BeFalse();
        run.LeastBreath.Should().BeGreaterThan(0f, "the hero never drowns");
        run.Surfaced.Should().BeLessThanOrEqualTo(2);
    }

    // Swims within bowshot of the nearest guard and shoots; comes up when breath, strength or life run low.
    private static Run Fight(JourneyWorlds worlds, SeaPlace place)
    {
        EntityRegistry entities = worlds.World.Simulation.Entities;
        ref HealthComponent health = ref entities.GetHealth(worlds.Hero.Entity);
        health = health with { Current = health.Max };
        float full = health.Max;
        bool aboard = true;
        Entity focus = Entity.Null;
        Run run = new(0, -1, full, worlds.World.WaterRules.MaxOxygenSeconds, false);
        for (; run.Ticks < 600 * Second && place.Left > 0; run = run with { Ticks = run.Ticks + 1 })
        {
            float breath = float.IsNaN(worlds.Hero.OxygenSeconds) ? worlds.World.WaterRules.MaxOxygenSeconds : worlds.Hero.OxygenSeconds;
            float life = entities.GetHealth(worlds.Hero.Entity).Current;
            float stamina = worlds.Hero.CurrentStamina;
            Entity[] foes = [.. place.Guards.Append(place.Champion).Where(e => e != Entity.Null && entities.IsAlive(e))];
            if (foes.Length == 0)
            {
                worlds.Directory.StepFixedTick();
                continue;
            }

            Vector2 me = worlds.Position;
            if (!foes.Contains(focus) || Vector2.Distance(me, entities.GetTransform(focus).Position) > 11 * Tile)
            {
                focus = foes.MinBy(e => Vector2.Distance(me, entities.GetTransform(e).Position));
            }

            Vector2 at = entities.GetTransform(focus).Position;
            float gap = Vector2.Distance(me, at);
            if (aboard && breath > 25 && stamina > 90 && (run.Surfaced < 0 || life > full * 0.7f))
            {
                _ = worlds.World.TrySelectHotbarSlot(Conn, 0);
                aboard = false;
                run = run with { Surfaced = run.Surfaced + 1 };
            }
            else if (!aboard && (breath < 4 || stamina < 7 || life < full * 0.3f))
            {
                _ = worlds.World.TrySelectHotbarSlot(Conn, 1);
                aboard = true;
            }

            Vector2 way = Vector2.Zero;
            if (aboard)
            {
                way = life < full * 0.6f && gap < 5 * Tile ? me - at : way;
            }
            else
            {
                way = gap > Standoff ? at - me : way;
                if (gap < Shot && run.Ticks % 3 == 0)
                {
                    _ = worlds.Directory.EnqueueAttackInput(Conn, 0UL, at, 0);
                }
            }

            worlds.World.EnqueueMoveInput(Conn, worlds.Hero.LastClientTick + 1U, way == Vector2.Zero ? way : Vector2.Normalize(way), sprint: false);
            worlds.Directory.StepFixedTick();
            run = run with
            {
                LeastLife = MathF.Min(run.LeastLife, entities.GetHealth(worlds.Hero.Entity).Current),
                LeastBreath = MathF.Min(run.LeastBreath, worlds.Hero.OxygenSeconds),
                Died = worlds.Hero.IsDead,
            };
            if (run.Died)
            {
                break;
            }
        }

        return run;
    }

    // The power of the stage, spent on attributes as the balance simulation spends it.
    private static CharacterRecord Grown(CharacterRecord hero, int stage)
    {
        ProgressionConfig config = ProgressionConfig.LoadShippedDefaults();
        ulong power = config.StagePower.GetStagePowerThreshold(stage);
        double[] split = [0.24d, 0.03d, 0.36d, 0.0d, 0.14d, 0.03d, 0.04d, 0.08d, 0.08d];
        double[] spent = new double[split.Length];
        CharacterProgressionState state = new();
        ulong left = power - 100UL;
        while (true)
        {
            int best = -1;
            ulong cost = 0UL;
            double ratio = double.MaxValue;
            for (int i = 0; i < split.Length; i++)
            {
                PrimaryAttributeId attribute = (PrimaryAttributeId)i;
                uint steps = state.GetAttribute(attribute);
                if (split[i] <= 0d || config.AttributeSteps.GetRemainingSteps(attribute, steps, power) == 0U)
                {
                    continue;
                }

                ulong step = config.AttributeSteps.GetAttributeCost(attribute).ComputeStepCost(steps);
                if (step == 0UL || step > left || (spent[i] + step) / split[i] >= ratio)
                {
                    continue;
                }

                ratio = (spent[i] + step) / split[i];
                best = i;
                cost = step;
            }

            if (best < 0)
            {
                break;
            }

            left -= cost;
            spent[best] += cost;
            state.AddAttribute((PrimaryAttributeId)best, 1U);
        }

        return hero with
        {
            Power = power,
            Potential = left,
            ProgressionBlob = CharacterProgressionBinaryCodec.Serialize(state),
            CurrentHealth = 100_000f,
            MaxHealth = 100_000f,
        };
    }

    private sealed record Run(int Ticks, int Surfaced, float LeastLife, float LeastBreath, bool Died);
}
