// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Reflection;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Progression.Quests;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using FluentAssertions;
using NSubstitute;

namespace Carbon.Host.Tests;

/// <summary>
/// One hero in a real world who does the deeds of the quest chain through the same calls the packet handlers queue.
/// Materials are put straight into the bag (gathering them has its own tests); monsters and quest givers are spawned
/// beside the hero so the test does not have to search the map for them.
/// </summary>
internal sealed class QuestWorldFixture
{
    public const ulong Conn = 9_100UL;
    private const float TileSize = 32f;
    private const byte SwordSlot = 0;
    private const byte HammerSlot = 1;
    private const byte RodSlot = 2;
    private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;

    public QuestWorldFixture(
        CharacterRecord? hero = null,
        IWorldOutboundSink? sink = null,
        QuestCatalog? quests = null,
        ICharacterStore? characters = null,
        string worldId = "overworld",
        GameEconomy? economy = null,
        CharacterQuest quest = default)
    {
        this.Economy = economy ?? GameEconomy.LoadFromDirectory(s_configDir);
        this.Sink = new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink();
        this.World = new AuthoritativeWorld(new AuthoritativeWorldDependencies
        {
            WorldSeed = 1337UL,
            TileSize = TileSize,
            Frequency = 0.0008f,
            TickRate = 30,
            ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
            CharacterStore = characters ?? Substitute.For<ICharacterStore>(),
            Quests = quests,
            WorldId = worldId,
            WorldKind = worldId == "skyhaven" ? WorldKind.TownHub : WorldKind.Overworld,
            GeneratorKind = worldId == "skyhaven" ? "skyhaven" : "procedural",
            OutboundSink = sink ?? this.Sink,
            Economy = this.Economy,
            Entropy = TestGameplayEntropy.Create(66UL),
        });
        this.Characters = characters;
        this.X = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.X / TileSize);
        this.Y = (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.Y / TileSize);
        for (int y = this.Y - 4; y <= this.Y + 6; y++)
        {
            for (int x = this.X - 4; x <= this.X + 8; x++)
            {
                this.SetTile(x, y, x >= this.X + 3 && x <= this.X + 6 && y <= this.Y ? BiomeKind.ShallowWater : BiomeKind.LushPlains);
            }
        }

        this.Enter(hero ?? NewHero(this.Economy, this.X, this.Y, quest));
    }

    public ICharacterStore? Characters { get; }

    public GameEconomy Economy { get; }

    public AuthoritativeWorld World { get; }

    public AuthoritativeWorldMultiplayerTests.RecordingOutboundSink Sink { get; }

    public int X { get; }

    public int Y { get; }

    public PlayerState Hero
    {
        get
        {
            this.World.Players.TryGetByConnection(Conn, out PlayerState? state).Should().BeTrue();
            return state!;
        }
    }

    public CharacterQuest Quest => this.Hero.Quest;

    public static CharacterRecord NewHero(GameEconomy economy, int tileX, int tileY, CharacterQuest quest = default, ulong power = 3_000UL)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(SwordSlot, new ItemSlot(economy.ItemRules.ItemCatalog.ResolveId("wood_sword"), 1, 1UL, 100f));
        bag.SetSlot(HammerSlot, new ItemSlot(StarterGameCatalog.WoodHammer, 1, 2UL, 120f));
        bag.SetSlot(RodSlot, new ItemSlot(economy.ItemRules.ItemCatalog.ResolveId("wood_rod"), 1, 3UL, 60f));
        return new CharacterRecord(
            Guid.NewGuid(), Guid.NewGuid(), "Quester", power, default,
            (tileX + 0.5f) * TileSize, (tileY + 0.5f) * TileSize, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UtcNow,
            Flags: CharacterTraits.StarterLoadoutGranted, Quest: quest);
    }

    /// <summary>The place of a quest in the chain, as the world itself would write it.</summary>
    public static CharacterQuest QuestAt(string id, bool accepted = true, long progress = 0L, bool hidden = false) =>
        new(QuestCatalog.Embedded.IndexOf(id), accepted, progress, hidden, id);

    public static CharacterQuest QuestAt(int index, bool accepted = true, long progress = 0L, bool hidden = false) =>
        QuestAt(QuestCatalog.Embedded[index].Id, accepted, progress, hidden);

    public void Enter(CharacterRecord hero)
    {
        this.World.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
        this.Step(1);
    }

    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.World.StepFixedTick();
        }
    }

    public uint Id(string code) => this.Economy.ItemRules.ItemCatalog.ResolveId(code);

    /// <summary>Puts materials in the first free bag slots, as if just gathered.</summary>
    public void Give(string code, int quantity)
    {
        uint id = this.Id(code);
        InventoryContainer bag = this.Hero.Inventory;
        for (int i = 3; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (bag.GetSlot(i).ItemId == 0U)
            {
                bag.SetSlot(i, new ItemSlot(id, (ushort)quantity));
                return;
            }
        }

        throw new InvalidOperationException("the bag is full");
    }

    /// <summary>Empties everything but the tools, so a long run never fills the bag.</summary>
    public void ClearBag()
    {
        InventoryContainer bag = this.Hero.Inventory;
        for (int i = 3; i < PlayerInventoryLayout.BagLimit; i++)
        {
            bag.SetSlot(i, default);
        }
    }

    public void FillBag(string code)
    {
        uint id = this.Id(code);
        InventoryContainer bag = this.Hero.Inventory;
        for (int i = 3; i < PlayerInventoryLayout.BagLimit; i++)
        {
            bag.SetSlot(i, new ItemSlot(id, 99));
        }
    }

    public void SetTile(int x, int y, BiomeKind biome)
    {
        float elevation = biome == BiomeKind.ShallowWater ? WaterDepth.ToElevation(0.02f) : 0.5f;
        this.World.Chunks.SetTileAtWorld(x, y, new MapTile(biome, elevation, 0.5f, 0.5f, false, 0));
    }

    /// <summary>Steps onto a neighbouring tile of <paramref name="biome"/> and back.</summary>
    public void WalkInto(BiomeKind biome)
    {
        Vector2 start = this.Position();
        this.SetTile(this.X, this.Y + 3, biome);
        this.Teleport(new Vector2(start.X, (this.Y + 3.5f) * TileSize));
        this.Step(2);
        this.SetTile(this.X, this.Y + 3, BiomeKind.LushPlains);
        this.Teleport(start);
        this.Step(2);
    }

    private void Teleport(Vector2 to) =>
        this.World.Simulation.Entities.SetTransform(this.Hero.Entity, new Transform2D(to));

    public OpStatus Craft(ushort recipeId, ushort quantity = 1)
    {
        OpStatus status = this.World.TryCraftRecipe(Conn, recipeId, quantity);
        this.Step(1);
        return status;
    }

    /// <summary>Places a blueprint beside the hero and lets the hammer finish it.</summary>
    public void Build(StructureKind kind, int dx, int dy)
    {
        this.World.TrySelectHotbarSlot(Conn, HammerSlot).Should().Be(OpStatus.Ok);
        this.World.TryPlaceStructure(Conn, this.X + dx, this.Y + dy, kind).Status.Should().Be(OpStatus.Ok, $"{kind} must be placeable");
        this.Step(400);
        this.World.Chunks.Buildings.TryGetStructure(this.X + dx, this.Y + dy, out _).Should().BeTrue($"{kind} must be finished");
    }

    /// <summary>Spawns a monster beside the hero with 1 health and kills it with the sword.</summary>
    public void Kill(ushort archetypeId)
    {
        this.World.TrySelectHotbarSlot(Conn, SwordSlot).Should().Be(OpStatus.Ok);
        Vector2 at = this.Position() + new Vector2(0f, 14f);
        ulong id = this.Spawn(EntityKind.Monster, archetypeId, at, 1f);
        for (int tick = 0; tick < 120; tick++)
        {
            if (!this.World.Simulation.TryGetEntityByNetworkId(id, out _))
            {
                return;
            }

            _ = this.World.EnqueueAttackInput(Conn, id, at, SwordSlot);
            this.Step(1);
        }

        throw new InvalidOperationException($"monster {archetypeId} survived");
    }

    /// <summary>Spawns a quest giver beside the hero.</summary>
    public ulong SpawnNpc(ushort archetypeId) => this.Spawn(EntityKind.Npc, archetypeId, this.Position() + new Vector2(20f, 0f), 100f);

    public Vector2 Position() => this.World.Simulation.Entities.GetTransform(this.Hero.Entity).Position;

    private ulong Spawn(EntityKind kind, ushort archetypeId, Vector2 at, float health)
    {
        NpcActorProfile profile = new(kind, archetypeId, "quest-target", 1, at, health, 0f, 8f, 0f, 1UL);
        if (kind == EntityKind.Npc)
        {
            return this.Field<SettlementNpcSpawner>("_settlements").SpawnActor(profile);
        }

        // A still monster to strike: the spawner of the village makes only people.
        ref ulong nextNetworkId = ref NextNetworkId(this.World);
        ulong netId = ++nextNetworkId;
        WorldSimulation simulation = this.World.Simulation;
        Entity entity = simulation.SpawnNetworkEntity(netId, at, 8f);
        simulation.Entities.SetCollider(entity, new Collider2D(ColliderKind.Circle, 8f, default, false, WorldLayers.Monster, uint.MaxValue));
        simulation.Entities.SetVelocity(entity, new Velocity2D(0f, 0f, 5f));
        simulation.Entities.SetHealth(entity, new HealthComponent(health, health));
        this.Field<Dictionary<ulong, NpcActorProfile>>("_actorsByNetworkId")[netId] = profile;
        return netId;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_nextNetworkId")]
    private static extern ref ulong NextNetworkId(AuthoritativeWorld world);

    private T Field<T>(string name) =>
        (T)typeof(AuthoritativeWorld).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(this.World)!;

    public void Fish()
    {
        this.World.TrySelectHotbarSlot(Conn, RodSlot).Should().Be(OpStatus.Ok);
        this.Step(1);
        this.World.TryFishingCast(Conn, this.X + 3, this.Y).Should().Be(OpStatus.Ok);
        for (int tick = 0; tick < 13 * 30 && this.Hero.Fishing.Phase != FishingPhase.Bite; tick++)
        {
            this.Step(1);
        }

        this.World.TryFishingReel(Conn).Should().Be(OpStatus.Ok);
        this.Step(1);
    }

    public QuestDefinition Current => QuestCatalog.Embedded[this.Quest.Completed];
}
