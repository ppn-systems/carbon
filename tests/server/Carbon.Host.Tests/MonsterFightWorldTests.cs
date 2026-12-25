// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Combat.Attacks;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Monster blows stop at walls, and the monsters a monster calls join its fight where they can stand.</summary>
public sealed class MonsterFightWorldTests
{
    private const ulong Conn = 4UL;

    // Columns are counted from the player's tile; the attacker stands two tiles east.
    [Theory]
    [InlineData(AttackKind.Melee, null, 0, true)]
    [InlineData(AttackKind.Melee, 1, 0, false)]
    [InlineData(AttackKind.Spell, null, 0, true)] // ground circle aimed at the player
    [InlineData(AttackKind.Spell, 1, 0, false)] // aimed behind a wall the attacker cannot see past: it shields the player
    [InlineData(AttackKind.Spell, -1, -2, true)] // aimed behind a wall: a player on the attacker's side is still hit
    [InlineData(AttackKind.Spell, 1, 2, false)] // aimed on the attacker's side: the wall shields the player
    [InlineData(AttackKind.Spell, 1, 1, false)] // aimed into the wall: it comes from the attacker
    [InlineData(AttackKind.Spell, -1, -1, true)] // aimed into the wall behind the player: the attacker sees them
    public void Attack_PlayerBehindAWallOrNot_IsHitOnlyInSight(AttackKind kind, int? wallColumn, int aimColumn, bool hit)
    {
        Fight fight = new();
        if (wallColumn is { } column)
        {
            fight.Build(column);
        }

        Entity boss = fight.Spawn("crimson_overlord", fight.At(2));
        fight.Attack(boss, "crimson_overlord", kind, fight.At(aimColumn)).Should().Be(hit);
    }

    [Fact]
    public void Attack_GroundCircleOnAPointTheAttackerSees_ReachesAPlayerFromThatPoint()
    {
        Fight fight = new();
        fight.BuildTile(1); // hides the player from the attacker, but not the point a row and more above
        Entity boss = fight.Spawn("crimson_overlord", fight.At(2));

        fight.Attack(boss, "crimson_overlord", AttackKind.Spell, fight.At(1) + new Vector2(0f, -64f)).Should().BeTrue();
    }

    [Fact]
    public void Attack_ReturnedByThornsOnAMonsterNearDeath_LeavesItOnePointAndTheOtherAttacksAlone()
    {
        Fight fight = new();
        Entity striker = fight.Spawn("wild_slime", fight.At(1));
        Entity other = fight.Spawn("wild_slime", fight.At(5)); // after the striker in the pool of attacks
        fight.Still(striker);
        fight.Still(other);
        EnchantProfile thorns = default;
        thorns.Add(EnchantEffect.ThornsPercent, 100f);
        fight.Hero.SetEnchants(in thorns);
        fight.Haste(level: 3);
        EntityRegistry entities = fight.World.Simulation.Entities;
        entities.SetHealth(striker, new HealthComponent(20f, entities.GetHealth(striker).Max));
        fight.Begin(other, "wild_slime", AttackKind.Spell, fight.At(8), damage: 1f);
        fight.Begin(striker, "wild_slime", AttackKind.Melee, fight.At(0), damage: 60f);
        float before = fight.Health;
        AttackStateComponent othersAttack = entities.GetComponent<AttackStateComponent>(other);

        for (int i = 0; i < 80 && fight.Health >= before; i++)
        {
            fight.World.StepFixedTick();
        }

        fight.Health.Should().BeLessThan(before, "the blow landed");
        entities.IsAlive(striker).Should().BeTrue("a reflected blow does not kill");
        entities.GetHealth(striker).Current.Should().Be(1f);
        AttackStateComponent after = entities.GetComponent<AttackStateComponent>(other);
        (after.ProfileId, after.Damage, after.Origin).Should().Be((othersAttack.ProfileId, othersAttack.Damage, othersAttack.Origin));
    }

    [Theory]
    [InlineData(null, 0, true)]
    [InlineData(1, 0, false)] // aimed behind a wall the eel cannot see past
    [InlineData(1, 2, false)] // aimed on the eel's side: the wall shields the swimmer
    [InlineData(-1, -2, true)] // aimed behind a wall: a swimmer on the eel's side is still hit
    public void Attack_ByAWaterCreatureOnASwimmer_LooksThroughItsWaterButNotThroughWalls(int? wallColumn, int aimColumn, bool hit)
    {
        Fight fight = new();
        fight.Flood(-6, 6, WaterDepthTier.Abyss);
        if (wallColumn is { } column)
        {
            fight.Build(column);
        }

        Entity eel = fight.Spawn("abyss_eel", fight.At(2));
        fight.Attack(eel, "abyss_leviathan", AttackKind.Spell, fight.At(aimColumn)).Should().Be(hit);
    }

    [Theory]
    [InlineData(-6, 6, 2, false)] // open water all round: placed in a ring
    [InlineData(0, 0, 2, true)] // only the caller's own column is deep: placed on the caller
    [InlineData(9, 9, 0, false)] // nowhere to stand: none
    public void Summon_InDeepWater_PlacesMinionsWhereTheirSpeciesLivesAndSetsThemOnTheCallersTarget(
        int fromColumn, int toColumn, int expected, bool onTheCaller)
    {
        Fight fight = new();
        fight.Flood(-6, 6, WaterDepthTier.Shallow);
        fight.Flood(fromColumn, toColumn, WaterDepthTier.Abyss);
        Entity caller = fight.Spawn("abyss_leviathan", fight.At(0));
        AiBrainComponent brain = fight.World.Simulation.Entities.GetComponent<AiBrainComponent>(caller);
        fight.World.Simulation.Entities.SetComponent(caller, brain with { State = AiState.Chase, TargetEntity = fight.Hero.Entity });
        fight.World.Simulation.PublishEvent(new AttackUtilityEvent(caller, fight.SummonProfile("abyss_eel"), 0f, 2));
        fight.World.StepFixedTick();

        Vector2 center = fight.World.Simulation.Entities.GetTransform(caller).Position;
        Entity[] minions = fight.MonstersBut(caller);
        minions.Should().HaveCount(expected);
        foreach (Entity minion in minions)
        {
            Vector2 at = fight.World.Simulation.Entities.GetTransform(minion).Position;
            Vector2.Distance(at, center).Should().BeApproximately(onTheCaller ? 0f : 46f, 12f);
            fight.World.Simulation.Entities.GetComponent<AiBrainComponent>(minion).TargetEntity.Should().Be(fight.Hero.Entity);
            fight.World.Simulation.Entities.GetAttachmentStore<ThreatTable>().TryGet(minion, out ThreatTable? threats).Should().BeTrue();
            threats!.GetThreat(fight.Hero.Entity).Should().BeGreaterThan(0f);
        }
    }

    /// <summary>A player on a flat, empty stretch of the real world, with nothing spawning by itself.</summary>
    private sealed class Fight
    {
        private const float Tile = 32f;
        private readonly CreatureContent _content = TestCreatures.WithoutWanderers();
        private readonly int _tileX;
        private readonly int _tileY;

        public Fight()
        {
            this.World = new AuthoritativeWorld(new AuthoritativeWorldDependencies
            {
                WorldSeed = 1337UL,
                TileSize = Tile,
                Frequency = 0.0008f,
                TickRate = 30,
                ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
                CharacterStore = Substitute.For<ICharacterStore>(),
                OutboundSink = new NullOutboundSink(),
                Creatures = _content,
                Entropy = TestGameplayEntropy.Create(4UL),
            });
            Vector2 spawn = this.World.DefaultSpawnWorldPosition;
            this.World.TryEnterWorld(Conn, new CharacterRecord(
                Guid.NewGuid(), Guid.NewGuid(), "Fighter", 101UL, default, spawn.X, spawn.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
                Flags: CharacterTraits.StarterLoadoutGranted)).Status.Should().Be(OpStatus.Ok);
            this.World.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
            this.Hero = hero!;
            _tileX = (int)MathF.Floor(spawn.X / Tile);
            _tileY = (int)MathF.Floor(spawn.Y / Tile);
            this.Paint(-6, 6, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, IsSolid: false, Variant: 0));
            // Towards the wall side of the tile, so a blow still reaches across a one-tile wall.
            this.World.Simulation.Entities.SetTransform(this.Hero.Entity, new Transform2D(this.At(0) + new Vector2(10f, 0f)));
        }

        public AuthoritativeWorld World { get; }

        public PlayerState Hero { get; }

        public float Health => this.World.Simulation.Entities.GetHealth(this.Hero.Entity).Current;

        public Vector2 At(int column) => new((_tileX + column + 0.5f) * Tile, (_tileY + 0.5f) * Tile);

        public void Build(int column)
        {
            for (int y = -3; y <= 3; y++)
            {
                this.World.Chunks.Buildings.TryPlaceStructure(_tileX + column, _tileY + y, StructureKind.StoneWall, BiomeKind.LushPlains, false, out _)
                    .Should().Be(PlacementValidationOutcome.Success);
            }
        }

        public void BuildTile(int column) =>
            this.World.Chunks.Buildings.TryPlaceStructure(_tileX + column, _tileY, StructureKind.StoneWall, BiomeKind.LushPlains, false, out _)
                .Should().Be(PlacementValidationOutcome.Success);

        public void Flood(int fromColumn, int toColumn, WaterDepthTier tier)
        {
            float depth = tier == WaterDepthTier.Abyss ? 0.250f : 0.030f;
            BiomeKind biome = WaterDepth.BiomeFor(WaterDepth.TierOf(depth));
            this.Paint(fromColumn, toColumn, new MapTile(biome, WaterDepth.ToElevation(depth), 0.5f, 0.85f, BiomeProperties.Get(biome).IsSolid, Variant: 0));
        }

        /// <summary>Spawns a monster and lets the world give it its network identity.</summary>
        public Entity Spawn(string id, Vector2 position)
        {
            ushort index = _content.Catalog.GetIndex(id);
            ScaledMonsterStats stats = this.World.Creatures.Spawner.Scaling.Compute(0f, isNight: false, _content.Catalog.GetDefinition(index));
            Entity monster = MonsterFactory.Spawn(
                this.World.Simulation, _content.Catalog, index, position, in stats, _content.Spawning.MonsterLayer, _content.Spawning.TargetLayerMask);
            this.World.StepFixedTick();
            return monster;
        }

        /// <summary>Takes a monster's brain away and ends what it was doing, so that it does only what the test says.</summary>
        public void Still(Entity monster)
        {
            _ = this.World.Simulation.Entities.RemoveComponent<AiBrainComponent>(monster);
            _ = this.World.Creatures.Attacks.Cancel(this.World.Simulation, monster);
        }

        public void Haste(byte level)
        {
            StatusEffectCatalog.LoadShippedDefaults().TryGetByKey("war_haste", out StatusEffectDefinition haste).Should().BeTrue();
            _ = this.World.Simulation.Entities.GetAttachmentStore<StatusEffectBuffer>()
                .GetOrAdd(this.Hero.Entity, static () => new StatusEffectBuffer())
                .ApplyOrRefresh(StatusEffectCatalog.CreateActive(haste, 30, Entity.Null, StatusSource.Monster, 101, level: level));
        }

        public void Begin(Entity attacker, string species, AttackKind kind, Vector2 aim, float damage)
        {
            _content.Catalog.GetAttackProfileRange(_content.Catalog.GetIndex(species), out ushort first, out int count);
            ushort profile = first;
            while (this.World.Creatures.Attacks.GetProfile(profile).Kind != kind && profile < first + count - 1)
            {
                profile++;
            }

            this.Order(attacker, profile, aim, damage);
        }

        /// <summary>Runs one attack of <paramref name="species"/> from the attacker alone, and says whether it hurt.</summary>
        public bool Attack(Entity attacker, string species, AttackKind kind, Vector2 aim)
        {
            // Without a brain it does nothing of its own, so the only attack is this one.
            _ = this.World.Simulation.Entities.RemoveComponent<AiBrainComponent>(attacker);
            _ = this.World.Creatures.Attacks.Cancel(this.World.Simulation, attacker);
            float before = this.Health;
            _content.Catalog.GetAttackProfileRange(_content.Catalog.GetIndex(species), out ushort first, out int count);
            ushort profile = ushort.MaxValue;
            for (int i = 0; i < count && profile == ushort.MaxValue; i++)
            {
                ref readonly AttackProfile candidate = ref this.World.Creatures.Attacks.GetProfile((ushort)(first + i));
                if (candidate.Kind == kind && candidate.AreaRadius >= 58f && candidate.SummonCount == 0)
                {
                    profile = (ushort)(first + i);
                }
            }

            this.Order(attacker, profile, aim, 10f);
            for (int i = 0; i < 80; i++)
            {
                this.World.StepFixedTick();
                if (this.Health < before)
                {
                    return true;
                }
            }

            return false;
        }

        // Aimed at a point, not at the player, so that the test says where the blow goes.
        private void Order(Entity attacker, ushort profile, Vector2 aim, float damage)
        {
            AttackOrder order = new(profile, Entity.Null, damage, _content.Spawning.TargetLayerMask, Accuracy: 1f) { Point = aim };
            this.World.Creatures.Attacks.TryBeginAttack(
                this.World.Simulation, attacker, in order, new FixedTickArgs(1_000_000UL, 1f / 30f, 0f)).Should().BeTrue();
        }

        public ushort SummonProfile(string species)
        {
            for (ushort id = 0; id < _content.Catalog.AttackProfiles.Length; id++)
            {
                if (_content.Catalog.TryGetAttackProfileDefinition(id, out AttackProfileDefinition? profile) && profile!.SummonMonsterId == species)
                {
                    return id;
                }
            }

            throw new InvalidOperationException($"no attack calls {species}");
        }

        public Entity[] MonstersBut(Entity caller)
        {
            ReadOnlySpan<int> slots = this.World.Simulation.Entities.GetPool<AiBrainComponent>().EntitySlots;
            System.Collections.Generic.List<Entity> found = [];
            for (int i = 0; i < slots.Length; i++)
            {
                Entity entity = this.World.Simulation.Entities.GetEntity(slots[i]);
                if (entity != caller)
                {
                    found.Add(entity);
                }
            }

            return [.. found];
        }

        private void Paint(int fromColumn, int toColumn, MapTile tile)
        {
            for (int x = _tileX + fromColumn; x <= _tileX + toColumn; x++)
            {
                for (int y = _tileY - 6; y <= _tileY + 6; y++)
                {
                    int chunkX = (int)MathF.Floor(x / (float)Chunk2D.Size);
                    int chunkY = (int)MathF.Floor(y / (float)Chunk2D.Size);
                    Chunk2D chunk = this.World.Chunks.GetOrCreateChunk(chunkX, chunkY);
                    chunk.ClearProps();
                    chunk.SetTile(x - (chunkX * Chunk2D.Size), y - (chunkY * Chunk2D.Size), tile);
                }
            }
        }
    }
}
