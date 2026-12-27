// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Admin;
using Carbon.AI.Components;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>
/// A real world whose open sea is laid with what a test needs: deep water everywhere around (0, 0), then land, shores,
/// bridges, walls and cliffs on it. One hero stands on it, and monsters are summoned onto it.
/// </summary>
internal sealed class SightGround
{
    public const uint Sword = 3;
    public const uint Bow = 24;
    public const float Tile = 32f;

    private const ulong Conn = 1UL;

    // Open sea of seed 42: no prop stands on it.
    private const int OriginX = 1200;
    private const int OriginY = -6000;
    private const int HalfWidth = 24;
    private const int HalfHeight = 14;

    private SightGround(AuthoritativeWorld world) => this.World = world;

    public AuthoritativeWorld World { get; }

    public PlayerState Hero { get; private set; } = null!;

    public static SightGround Sea()
    {
        AuthoritativeWorld world = TestWorld.Create(new TestSinks(), d => d with
        {
            WorldSeed = 42UL,
            Frequency = Carbon.Maps.Generators.ProceduralWorldGenerator.DefaultFrequency,
            Creatures = TestCreatures.WithoutWanderers(),
            Entropy = TestGameplayEntropy.Create(7UL),
        });
        SightGround ground = new(world);
        for (int y = -HalfHeight; y <= HalfHeight; y++)
        {
            for (int x = -HalfWidth; x <= HalfWidth; x++)
            {
                ground.DeepWater(x, y);
            }
        }

        return ground;
    }

    public static Vector2 Centre(int x, int y) => new((OriginX + x + 0.5f) * Tile, (OriginY + y + 0.5f) * Tile);

    /// <summary>The north-west corner of a tile.</summary>
    public static Vector2 Corner(int x, int y) => new((OriginX + x) * Tile, (OriginY + y) * Tile);

    public void DeepWater(int x, int y) =>
        this.Lay(x, y, new MapTile(BiomeKind.DeepOcean, WaterDepth.ToElevation(WaterDepth.DeepFrom + 0.01f), 0.5f, 0.5f, true, 0));

    public void Land(int x, int y, byte height = 0) =>
        this.Lay(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0, height));

    public void Land(int fromX, int fromY, int toX, int toY, byte height = 0)
    {
        for (int y = fromY; y <= toY; y++)
        {
            for (int x = fromX; x <= toX; x++)
            {
                this.Land(x, y, height);
            }
        }
    }

    public void Build(int x, int y, StructureKind kind) =>
        this.World.Chunks.Buildings.ForcePlaceStructure(OriginX + x, OriginY + y, kind);

    /// <summary>Enters the hero at the centre of a tile with a sword or a bow in hand.</summary>
    public PlayerState Enter(int x, int y, uint held = Sword)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        this.World.ItemRules.Items.TryGet(held, out Carbon.Items.Definitions.ItemArchetype? item).Should().BeTrue();
        bag.SetSlot(0, new ItemSlot(held, 1, InstanceId: 1, Durability: item!.MaxDurability));
        Vector2 at = Centre(x, y);
        this.World.TryEnterWorld(Conn, new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Watcher", 100UL, default, at.X, at.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch,
            Flags: CharacterTraits.StarterLoadoutGranted)).Status.Should().Be(OpStatus.Ok);
        this.World.StepFixedTick();
        this.World.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
        this.Hero = hero!;
        return this.Hero;
    }

    public Vector2 HeroPosition => this.Position(this.Hero.Entity);

    public void MoveHero(Vector2 to) => this.World.Simulation.Entities.SetTransform(this.Hero.Entity, new Transform2D(to));

    /// <summary>Summons one monster at the centre of a tile.</summary>
    public Entity Summon(string monsterId, int x, int y)
    {
        ReadOnlySpan<int> before = this.World.Simulation.Entities.GetPool<AiBrainComponent>().EntitySlots;
        int had = before.Length;
        _ = this.World.Features.Admin.SubmitAdminActionAsync(new WorldAdminRequest(
            WorldAdminActionKind.SummonCreature, Conn, StringArg0: monsterId,
            FloatArg0: OriginX + x - 1, FloatArg1: OriginY + y, IntArg1: 1L)).AsTask();
        this.World.StepFixedTick();
        ReadOnlySpan<int> slots = this.World.Simulation.Entities.GetPool<AiBrainComponent>().EntitySlots;
        slots.Length.Should().Be(had + 1, $"a {monsterId} was summoned");
        return this.World.Simulation.Entities.GetEntity(slots[^1]);
    }

    public Vector2 Position(Entity entity) => this.World.Simulation.Entities.GetTransform(entity).Position;

    public float Health(Entity entity) => this.World.Simulation.Entities.GetHealth(entity).Current;

    /// <summary>Attacks towards a point once and lets the swing or the shot run its course.</summary>
    public void Attack(Vector2 aim, byte ability = 0, int ticks = 30)
    {
        this.World.EnqueueAttackInput(Conn, 0UL, aim, ability).Should().Be(OpStatus.Ok);
        this.Pass(ticks);
    }

    public void Pass(int ticks)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            this.World.StepFixedTick();
        }
    }

    private void Lay(int x, int y, in MapTile tile) => this.World.Chunks.LayTile(OriginX + x, OriginY + y, in tile);
}
