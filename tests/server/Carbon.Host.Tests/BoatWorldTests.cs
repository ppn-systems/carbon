// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

// ADR-094: boats held on the hotbar, judged by the server from its own slot and the depth under the player.
public sealed class BoatWorldTests
{
    private const ulong Conn = 1UL;
    private const ushort TickRate = 30;
    private const float Tile = 32f;
    private const uint WoodBoat = 403;
    private const uint SailBoat = 404;
    private const uint Sword = 3;

    // Open sea of seed 42, overwritten with a lake of known depth.
    private const int LakeX = 1200;
    private const int LakeY = -6000;

    private static readonly Vector2 s_east = new(1f, 0f);

    [Theory]
    [InlineData(WoodBoat, 1.2f, WaterDepthTier.Shallow)]
    [InlineData(WoodBoat, 1.2f, WaterDepthTier.Medium)]
    [InlineData(WoodBoat, 1.2f, WaterDepthTier.Deep)]
    [InlineData(WoodBoat, 1.2f, WaterDepthTier.Abyss)]
    [InlineData(SailBoat, 1.6f, WaterDepthTier.Shallow)]
    [InlineData(SailBoat, 1.6f, WaterDepthTier.Medium)]
    [InlineData(SailBoat, 1.6f, WaterDepthTier.Deep)]
    [InlineData(SailBoat, 1.6f, WaterDepthTier.Abyss)]
    public void Sailing_AtEveryDepth_MovesAtTheBoatsMultipleOfWalking(uint boat, float multiple, WaterDepthTier tier)
    {
        float walked = DistancePerTick(Sword, WaterDepthTier.Dry);

        DistancePerTick(boat, tier).Should().BeApproximately(walked * multiple, 0.05f);
    }

    [Theory]
    [InlineData(WaterDepthTier.Dry)]
    [InlineData(WaterDepthTier.Shore)]
    public void SelectedOnLandOrShore_ABoatDoesNothing(WaterDepthTier tier) =>
        DistancePerTick(SailBoat, tier).Should().BeApproximately(DistancePerTick(Sword, tier), 0.01f);

    [Fact]
    public void InTheBag_ABoatDoesNothing()
    {
        (AuthoritativeWorld world, _, PlayerState state) = Enter(WaterDepthTier.Medium, held: Sword, bagged: SailBoat);

        float speed = SailEast(world, state, 1);

        speed.Should().BeLessThan(MovementSystem.BaseWalkSpeed / TickRate * 0.6f);
        world.TryGetOxygen(Conn, out _, out SwimState swim);
        swim.Should().Be(SwimState.Swimming);
    }

    [Fact]
    public void OnBoard_NeitherStaminaNorOxygenIsUsed_AndBothAreAgainAfterLeaving()
    {
        (AuthoritativeWorld world, _, PlayerState state) = Enter(WaterDepthTier.Abyss, held: WoodBoat, bagged: Sword, direction: -1);
        _ = SailEast(world, state, TickRate * 3, Vector2.Zero);
        float stamina = state.CurrentStamina;
        _ = SailEast(world, state, TickRate, s_east);

        world.TryGetOxygen(Conn, out float oxygen, out SwimState swim);
        oxygen.Should().Be(world.WaterRules.MaxOxygenSeconds);
        swim.Should().Be(SwimState.Walking);
        state.CurrentStamina.Should().BeGreaterThanOrEqualTo(stamina);

        world.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);
        float before = state.CurrentStamina;
        _ = SailEast(world, state, TickRate, s_east);

        world.TryGetOxygen(Conn, out float later, out SwimState swimming);
        swimming.Should().Be(SwimState.Diving);
        later.Should().BeLessThan(world.WaterRules.MaxOxygenSeconds);
        state.CurrentStamina.Should().BeLessThan(before);
    }

    [Theory]
    [InlineData(WaterDepthTier.Shallow, 10f)]
    [InlineData(WaterDepthTier.Medium, 10f)]
    [InlineData(WaterDepthTier.Deep, 2f)]
    [InlineData(WaterDepthTier.Abyss, 2f)]
    public void OnBoard_BreathComesBackSlowlyOnlyOverDeepWater(WaterDepthTier tier, float perSecond)
    {
        (AuthoritativeWorld world, _, PlayerState state) = Enter(tier, held: WoodBoat, bagged: Sword);
        _ = SailEast(world, state, 1, Vector2.Zero);
        state.OxygenSeconds = 5f;

        _ = SailEast(world, state, TickRate, Vector2.Zero);

        state.OxygenSeconds.Should().BeApproximately(5f + perSecond, 0.01f);
    }

    [Fact]
    public void OnBoard_AttacksSkillsSprintAndJumpAreRefused()
    {
        (AuthoritativeWorld world, _, PlayerState state) = Enter(WaterDepthTier.Medium, held: WoodBoat, bagged: Sword);
        float sailing = SailEast(world, state, 1);

        world.EnqueueMoveInput(Conn, 100U, s_east, sprint: true, jump: true);
        Vector2 from = Position(world, state);
        world.StepFixedTick();

        (Position(world, state).X - from.X).Should().BeApproximately(sailing, 0.01f, "no sprint on board");
        world.Simulation.Entities.TryGetComponent(state.Entity, out JumpComponent jump);
        jump.IsAirborne.Should().BeFalse();

        float stamina = state.CurrentStamina;
        float mana = state.CurrentMana;
        _ = world.EnqueueAttackInput(Conn, 0UL, Position(world, state) + new Vector2(40f, 0f), 0);
        world.StepFixedTick();
        world.Simulation.Entities.GetAttachmentStore<Carbon.Combat.Cooldowns.CooldownTracker>().TryGet(state.Entity, out _)
            .Should().BeFalse("a refused swing starts no cooldown");

        _ = world.EnqueueAttackInput(Conn, 0UL, Position(world, state) + new Vector2(40f, 0f), AbilityInputEncoding.EncodeSkill(0));
        world.StepFixedTick();
        state.CurrentMana.Should().BeGreaterThanOrEqualTo(mana);
        state.CurrentStamina.Should().BeGreaterThanOrEqualTo(stamina);
        world.Simulation.Entities.GetAttachmentStore<Carbon.Combat.Cooldowns.CooldownTracker>().TryGet(state.Entity, out _)
            .Should().BeFalse("a refused skill starts no cooldown");
    }

    [Fact]
    public void Sailing_WearsTheBoatByOnePerMinuteUnderWay_AndNotWhileStill()
    {
        (AuthoritativeWorld world, _, PlayerState state) = Enter(WaterDepthTier.Abyss, held: SailBoat, bagged: Sword);
        _ = SailEast(world, state, TickRate * 90, Vector2.Zero);
        state.Inventory.GetSlot(0).Durability.Should().Be(300f);

        // Back and forth, so the voyage stays on the lake.
        for (int i = 0; i < TickRate * 125; i++)
        {
            _ = SailEast(world, state, 1, i / TickRate % 2 == 0 ? s_east : -s_east);
        }

        state.Inventory.GetSlot(0).Durability.Should().Be(298f);
    }

    [Fact]
    public void AHit_WearsTheBoatByFive_AndBreaksItLeavingALivingSwimmer()
    {
        (AuthoritativeWorld world, _, PlayerState state) = Enter(WaterDepthTier.Abyss, held: WoodBoat, bagged: Sword, durability: 8f);
        state.IsGodMode = false;

        Hit(world, state);
        state.Inventory.GetSlot(0).Durability.Should().Be(3f);

        Hit(world, state);
        world.StepFixedTick();
        world.StepFixedTick();

        state.Inventory.GetSlot(0).IsEmpty.Should().BeTrue();
        state.IsDead.Should().BeFalse();
        world.TryGetOxygen(Conn, out _, out SwimState swim);
        swim.Should().Be(SwimState.Diving);
    }

    [Fact]
    public void SelectingABoat_TellsOtherClientsThroughTheHeldItem()
    {
        (AuthoritativeWorld world, RecordingOutboundSink sink, PlayerState state) =
            Enter(WaterDepthTier.Medium, held: Sword, bagged: SailBoat);
        _ = world.TryEnterWorld(2UL, Character(Position(world, state), new InventoryContainer(PlayerInventoryLayout.TotalCapacity)));
        world.StepFixedTick();
        sink.EquipmentChanges.Clear();

        world.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);
        world.StepFixedTick();

        sink.EquipmentChanges.Should().Contain(c => c.EntityNetworkId == state.Session.PlayerNetworkId && c.WeaponId == SailBoat);
    }

    private static void Hit(AuthoritativeWorld world, PlayerState state)
    {
        state.Progression.Should().NotBeNull();
        float before = state.Inventory.GetSlot(0).Durability;
        for (int i = 0; i < 50 && state.Inventory.GetSlot(0).Durability == before && !state.Inventory.GetSlot(0).IsEmpty; i++)
        {
            // A dodged hit does not count, so swing until one lands.
            _ = world.Damage.Apply(state, 0UL, state.Entity, state.Session.PlayerNetworkId, Position(world, state), 1f, null);
        }
    }

    private static float DistancePerTick(uint held, WaterDepthTier tier)
    {
        (AuthoritativeWorld world, _, PlayerState state) = Enter(tier, held, bagged: 0);
        return SailEast(world, state, 1);
    }

    // Steps with one input per tick; returns the distance of the last tick.
    private static float SailEast(AuthoritativeWorld world, PlayerState state, int ticks, Vector2? direction = null)
    {
        float last = 0f;
        for (int i = 0; i < ticks; i++)
        {
            ClearCreatures(world, state);
            Vector2 from = Position(world, state);
            world.EnqueueMoveInput(Conn, state.LastClientTick + 1U, direction ?? s_east, sprint: false);
            world.StepFixedTick();
            last = Vector2.Distance(from, Position(world, state));
        }

        return last;
    }

    // A sea creature that bumps into the sailor pushes them and would skew a measured distance.
    private static void ClearCreatures(AuthoritativeWorld world, PlayerState sailor)
    {
        foreach (int slot in world.Simulation.Entities.GetPool<Velocity2D>().EntitySlots.ToArray())
        {
            Entity other = world.Simulation.Entities.GetEntity(slot);
            if (other != sailor.Entity)
            {
                world.Simulation.DespawnEntity(other);
            }
        }
    }

    private static Vector2 Position(AuthoritativeWorld world, PlayerState state) => world.Simulation.Entities.GetTransform(state.Entity).Position;

    private static (AuthoritativeWorld World, RecordingOutboundSink Sink, PlayerState State) Enter(
        WaterDepthTier tier,
        uint held,
        uint bagged,
        float durability = 0f,
        int direction = 1)
    {
        RecordingOutboundSink sink = new();
        AuthoritativeWorld world = TestWorld.Create(sink, d => d with
        {
            WorldSeed = 42UL,
            TileSize = Tile,
            Frequency = Carbon.Maps.Generators.ProceduralWorldGenerator.DefaultFrequency,
            TickRate = TickRate,
            Entropy = TestGameplayEntropy.Create(7UL),
        });
        float depth = tier switch
        {
            WaterDepthTier.Dry => 0f,
            WaterDepthTier.Shore => WaterDepth.MinDepth,
            WaterDepthTier.Shallow => WaterDepth.ShallowFrom + 0.01f,
            WaterDepthTier.Medium => WaterDepth.MediumFrom + 0.01f,
            WaterDepthTier.Deep => WaterDepth.DeepFrom + 0.01f,
            WaterDepthTier.Abyss => WaterDepth.AbyssFrom + 0.01f,
            _ => 0f,
        };
        BiomeKind biome = depth > 0f ? WaterDepth.BiomeFor(tier) : BiomeKind.LushPlains;
        float elevation = depth > 0f ? WaterDepth.ToElevation(depth) : 0.5f;
        for (int y = LakeY - 6; y <= LakeY + 6; y++)
        {
            for (int x = LakeX - 30; x <= LakeX + 30; x++)
            {
                world.Chunks.LayTile(x, y, new MapTile(biome, elevation, 0.5f, 0.5f, false, 0));
            }
        }

        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        world.ItemRules.Items.TryGet(held, out _).Should().BeTrue();
        bag.SetSlot(0, new ItemSlot(held, 1, InstanceId: 1, Durability: durability > 0f ? durability : Max(world, held)));
        if (bagged != 0U)
        {
            bag.SetSlot(1, new ItemSlot(bagged, 1, InstanceId: 2, Durability: Max(world, bagged)));
            bag.SetSlot(PlayerInventoryLayout.HotbarCount, new ItemSlot(WoodBoat, 1, InstanceId: 3, Durability: 120f));
        }

        Vector2 start = new((LakeX + (direction < 0 ? 10 : -10)) * Tile, (LakeY + 0.5f) * Tile);
        _ = world.TryEnterWorld(Conn, Character(start, bag));
        world.StepFixedTick();
        world.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
        return (world, sink, state!);
    }

    private static float Max(AuthoritativeWorld world, uint item) =>
        world.ItemRules.Items.TryGet(item, out Carbon.Items.Definitions.ItemArchetype? def) ? def.MaxDurability : 0f;

    private static CharacterRecord Character(Vector2 position, InventoryContainer bag) => new(
        Guid.NewGuid(), Guid.NewGuid(), "Sailor", 100UL, default, position.X, position.Y, 100f, 100f, 0,
        InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch);
}
