// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Reflection;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

// ADR-105: mounts held on the hotbar, judged by the server from its own slot, the ground and the status effects.
public sealed class MountWorldTests
{
    private const ulong Conn = 1UL;
    private const ushort TickRate = 30;
    private const float Tile = 32f;
    private const uint Horse = 440;
    private const uint Wolf = 441;
    private const uint Stag = 442;
    private const uint Sword = 3;

    // Open sea of seed 42, overwritten with a field.
    private const int FieldX = 1200;
    private const int FieldY = -6000;

    private static readonly Vector2 s_east = new(1f, 0f);

    public enum Ground
    {
        Grass,
        Road,
        Swamp,
    }

    [Theory]
    [InlineData(Horse, 1.85f, Ground.Grass)]
    [InlineData(Horse, 1.85f, Ground.Road)]
    [InlineData(Horse, 1.85f, Ground.Swamp)]
    [InlineData(Wolf, 2.0f, Ground.Grass)]
    [InlineData(Wolf, 2.0f, Ground.Road)]
    [InlineData(Wolf, 2.0f, Ground.Swamp)]
    [InlineData(Stag, 2.15f, Ground.Grass)]
    [InlineData(Stag, 2.15f, Ground.Road)]
    [InlineData(Stag, 2.15f, Ground.Swamp)]
    public void Riding_MovesAtTheMountsMultipleOfWalkingOnThatGround(uint mount, float multiple, Ground ground)
    {
        float walked = DistancePerTick(Sword, ground);

        DistancePerTick(mount, ground).Should().BeApproximately(walked * multiple, 0.05f);
    }

    [Fact]
    public void TheGroundsDiffer_SoTheRidingSpeedsDo() =>
        new[] { DistancePerTick(Stag, Ground.Swamp), DistancePerTick(Stag, Ground.Grass), DistancePerTick(Stag, Ground.Road) }
            .Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();

    [Fact]
    public void AClientThatAsksForMore_IsStillHeldToTheMountsSpeed()
    {
        (AuthoritativeWorld world, PlayerState state) = Enter(Stag);
        float top = MovementSystem.BaseWalkSpeed * 2.15f / TickRate;

        // A longer direction, sprint held, and many inputs in one tick: the server still steps once at the mount's speed.
        ClearCreatures(world, state);
        Vector2 from = Position(world, state);
        for (uint i = 0; i < 5; i++)
        {
            world.EnqueueMoveInput(Conn, state.LastClientTick + 1U + i, s_east * 50f, sprint: true);
        }

        world.StepFixedTick();

        Vector2.Distance(from, Position(world, state)).Should().BeApproximately(top, 0.05f);
    }

    [Fact]
    public void Riding_RefusesSprintAttacksSkillsAndHarvest_ButNotTheJump()
    {
        (AuthoritativeWorld world, PlayerState state) = Enter(Horse);
        float stamina = state.CurrentStamina;
        float ridden = Ride(world, state, 1);
        Ride(world, state, 1, sprint: true).Should().BeApproximately(ridden, 0.01f, "no sprint in the saddle");
        state.CurrentStamina.Should().BeGreaterThanOrEqualTo(stamina);

        world.EnqueueMoveInput(Conn, state.LastClientTick + 1U, s_east, sprint: false, jump: true);
        world.StepFixedTick();
        world.Simulation.Entities.TryGetComponent(state.Entity, out JumpComponent jump).Should().BeTrue();
        jump.IsAirborne.Should().BeTrue();

        _ = world.EnqueueAttackInput(Conn, 0UL, Position(world, state) + new Vector2(40f, 0f), 0);
        world.StepFixedTick();
        _ = world.EnqueueAttackInput(Conn, 0UL, Position(world, state) + new Vector2(40f, 0f), AbilityInputEncoding.EncodeSkill(0));
        world.StepFixedTick();
        world.Simulation.Entities.GetAttachmentStore<Carbon.Combat.Cooldowns.CooldownTracker>().TryGet(state.Entity, out _)
            .Should().BeFalse("a refused swing or skill starts no cooldown");

        Vector2 at = Position(world, state);
        world.TryHarvestProp(Conn, (int)MathF.Floor(at.X / Tile) + 1, (int)MathF.Floor(at.Y / Tile)).Status
            .Should().Be(OpStatus.Forbidden);
    }

    [Fact]
    public void AHit_ThrowsTheRiderForSixSeconds()
    {
        (AuthoritativeWorld world, PlayerState state) = Enter(Stag);
        float ridden = Ride(world, state, 1);
        state.IsGodMode = false;

        Hit(world, state);
        state.IsGodMode = true;

        float walked = DistancePerTick(Sword, Ground.Grass);
        Ride(world, state, 1).Should().BeApproximately(walked, 0.05f);
        Ride(world, state, (TickRate * 6) - 10).Should().BeApproximately(walked, 0.05f, "still thrown just under 6 s later");
        Ride(world, state, 20).Should().BeApproximately(ridden, 0.05f, "back in the saddle after 6 s");
    }

    [Fact]
    public void AHitOnFoot_KeepsTheOwnerOfAMountOutOfTheSaddle()
    {
        (AuthoritativeWorld world, PlayerState state) = Enter(Sword, bagged: Horse);
        state.IsGodMode = false;
        Hit(world, state);
        state.IsGodMode = true;

        world.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);

        Ride(world, state, 1).Should().BeApproximately(DistancePerTick(Sword, Ground.Grass), 0.05f);
    }

    [Fact]
    public void SwitchingToAWeaponForAHit_DoesNotDodgeTheSixSeconds()
    {
        (AuthoritativeWorld world, PlayerState state) = Enter(Horse, bagged: Sword);
        world.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);
        state.IsGodMode = false;
        Hit(world, state);
        state.IsGodMode = true;

        world.TrySelectHotbarSlot(Conn, 0).Should().Be(OpStatus.Ok);

        Ride(world, state, 1).Should().BeApproximately(DistancePerTick(Sword, Ground.Grass), 0.05f);
    }

    [Fact]
    public void AHit_GivesNoStatusToAPlayerWithoutAMount()
    {
        (AuthoritativeWorld world, PlayerState state) = Enter(Sword);
        state.IsGodMode = false;

        Hit(world, state);

        world.StatusService.HasActiveKey(state.Entity, MountRules.UnsaddledEffectKey).Should().BeFalse();
    }

    [Theory]
    [InlineData(WaterDepthTier.Shore)]
    [InlineData(WaterDepthTier.Shallow)]
    [InlineData(WaterDepthTier.Deep)]
    public void InWater_NoMountIsRidden(WaterDepthTier tier)
    {
        ChunkWorldFor(out Carbon.Maps.Streaming.ChunkWorld2D map);
        Vector2 at = new(FieldX * Tile, FieldY * Tile);
        map.SetTileAtWorld(FieldX, FieldY, new MapTile(WaterDepth.BiomeFor(tier), 0.1f, 0.5f, 0.5f, false, 0));

        MountRules.AllowsRiding(map, WorldKind.Overworld, "procedural", at).Should().BeFalse();
    }

    [Theory]
    [InlineData(WorldKind.Overworld, "procedural", true)]
    [InlineData(WorldKind.TownHub, "skyhaven", true)]
    [InlineData(WorldKind.Dungeon, "cavern", false)]
    [InlineData(WorldKind.Dungeon, "tower", false)]
    [InlineData(WorldKind.TownHub, "warfield", false)]
    public void CavernsDungeonsTheTowerAndTheWarField_AllowNoMount(WorldKind kind, string generator, bool allowed)
    {
        ChunkWorldFor(out Carbon.Maps.Streaming.ChunkWorld2D map);
        map.SetTileAtWorld(FieldX, FieldY, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));

        MountRules.AllowsRiding(map, kind, generator, new Vector2(FieldX * Tile, FieldY * Tile)).Should().Be(allowed);
    }

    [Fact]
    public void Riding_WearsTheMountByOnePerMinuteUnderWay_AndBreaksItAtZero()
    {
        (AuthoritativeWorld world, PlayerState state) = Enter(Horse, durability: 2f);
        _ = Ride(world, state, TickRate * 70, direction: Vector2.Zero);
        state.Inventory.GetSlot(0).Durability.Should().Be(2f, "standing wears nothing");

        for (int i = 0; i < TickRate * 61; i++)
        {
            _ = Ride(world, state, 1, direction: i / TickRate % 2 == 0 ? s_east : -s_east);
        }

        state.Inventory.GetSlot(0).Durability.Should().Be(1f);

        for (int i = 0; i < TickRate * 61; i++)
        {
            _ = Ride(world, state, 1, direction: i / TickRate % 2 == 0 ? s_east : -s_east);
        }

        state.Inventory.GetSlot(0).IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void SelectingAMount_TellsOtherClientsThroughTheHeldItem()
    {
        AuthoritativeWorldMultiplayerTests.RecordingOutboundSink sink = new();
        (AuthoritativeWorld world, PlayerState state) = Enter(Sword, bagged: Wolf, sink: sink);
        Vector2 at = Position(world, state);
        _ = world.TryEnterWorld(2UL, Character(at, new InventoryContainer(PlayerInventoryLayout.TotalCapacity)));
        world.StepFixedTick();
        sink.EquipmentChanges.Clear();

        world.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);
        world.StepFixedTick();

        sink.EquipmentChanges.Should().Contain(c => c.EntityNetworkId == state.Session.PlayerNetworkId && c.WeaponId == Wolf);
    }

    [Fact]
    public void JudgingTheSaddle_AllocatesNothing()
    {
        (AuthoritativeWorld world, PlayerState state) = Enter(Stag);
        Func<PlayerState, float> speed = typeof(AuthoritativeWorld)
            .GetMethod("MountSpeedLocked", BindingFlags.Instance | BindingFlags.NonPublic)!
            .CreateDelegate<Func<PlayerState, float>>(world);
        _ = speed(state);

        long before = GC.GetAllocatedBytesForCurrentThread();
        float total = 0f;
        for (int i = 0; i < 10_000; i++)
        {
            total += speed(state);
        }

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0L);
        total.Should().BeGreaterThan(0f);
    }

    private static void Hit(AuthoritativeWorld world, PlayerState state)
    {
        MethodInfo damage = typeof(AuthoritativeWorld).GetMethod("ApplyDamageToPlayerLocked", BindingFlags.Instance | BindingFlags.NonPublic)!;
        float before = world.Simulation.Entities.GetHealth(state.Entity).Current;
        for (int i = 0; i < 50 && world.Simulation.Entities.GetHealth(state.Entity).Current == before; i++)
        {
            // A dodged hit does not count, so swing until one lands.
            _ = damage.Invoke(world, [state, 0UL, state.Entity, state.Session.PlayerNetworkId, Position(world, state), 2f, default(Carbon.Progression.Characters.DamageKind), null, 0f, (byte)1]);
        }
    }

    private static float DistancePerTick(uint held, Ground ground)
    {
        (AuthoritativeWorld world, PlayerState state) = Enter(held, ground: ground);
        return Ride(world, state, 1);
    }

    // Steps with one input per tick; returns the distance of the last tick.
    private static float Ride(AuthoritativeWorld world, PlayerState state, int ticks, bool sprint = false, Vector2? direction = null)
    {
        float last = 0f;
        for (int i = 0; i < ticks; i++)
        {
            ClearCreatures(world, state);

            // Back and forth over long rides, so the rider stays on the field.
            Vector2 way = direction ?? (ticks > TickRate && i / TickRate % 2 == 1 ? -s_east : s_east);
            Vector2 from = Position(world, state);
            world.EnqueueMoveInput(Conn, state.LastClientTick + 1U, way, sprint);
            world.StepFixedTick();
            last = Vector2.Distance(from, Position(world, state));
        }

        return last;
    }

    private static void ClearCreatures(AuthoritativeWorld world, PlayerState rider)
    {
        foreach (int slot in world.Simulation.Entities.GetPool<Velocity2D>().EntitySlots.ToArray())
        {
            Entity other = world.Simulation.Entities.GetEntity(slot);
            if (other != rider.Entity)
            {
                world.Simulation.DespawnEntity(other);
            }
        }
    }

    private static Vector2 Position(AuthoritativeWorld world, PlayerState state) => world.Simulation.Entities.GetTransform(state.Entity).Position;

    private static void ChunkWorldFor(out Carbon.Maps.Streaming.ChunkWorld2D map) =>
        map = new Carbon.Maps.Streaming.ChunkWorld2D(new Carbon.Maps.Generators.ProceduralWorldGenerator(42UL), Tile);

    private static (AuthoritativeWorld World, PlayerState State) Enter(
        uint held,
        uint bagged = 0,
        float durability = 0f,
        Ground ground = Ground.Grass,
        AuthoritativeWorldMultiplayerTests.RecordingOutboundSink? sink = null)
    {
        AuthoritativeWorld world = new(
            42UL,
            Tile,
            Carbon.Maps.Generators.ProceduralWorldGenerator.DefaultFrequency,
            TickRate,
            Substitute.For<IChunkDeltaStore>(),
            Substitute.For<ICharacterStore>(),
            sink ?? new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            entropy: TestGameplayEntropy.Create(7UL));
        BiomeKind biome = ground == Ground.Swamp ? BiomeKind.MistySwamp : BiomeKind.LushPlains;
        for (int y = FieldY - 6; y <= FieldY + 6; y++)
        {
            for (int x = FieldX - 30; x <= FieldX + 30; x++)
            {
                world.Chunks.SetTileAtWorld(x, y, new MapTile(biome, 0.5f, 0.5f, 0.5f, false, 0));
                if (ground == Ground.Road)
                {
                    world.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.StoneFloor);
                }
            }
        }

        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, new ItemSlot(held, 1, InstanceId: 1, Durability: durability > 0f ? durability : Max(world, held)));
        if (bagged != 0U)
        {
            bag.SetSlot(1, new ItemSlot(bagged, 1, InstanceId: 2, Durability: Max(world, bagged)));
        }

        Vector2 start = new((FieldX - 10) * Tile, (FieldY + 0.5f) * Tile);
        _ = world.TryEnterWorld(Conn, Character(start, bag));
        world.StepFixedTick();
        world.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
        state!.IsGodMode = true;
        return (world, state);
    }

    private static CharacterRecord Character(Vector2 position, InventoryContainer bag) => new(
        Guid.NewGuid(), Guid.NewGuid(), "Rider", 100UL, default, position.X, position.Y, 100f, 100f, 0,
        InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch);

    private static float Max(AuthoritativeWorld world, uint item) =>
        world.ItemRules.Items.TryGet(item, out ItemArchetype? def) ? def.MaxDurability : 0f;
}
