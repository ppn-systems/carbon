// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text.Json.Nodes;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Abstractions.Persistence;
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
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;
using Carbon.Testing;

namespace Carbon.Host.Tests;

/// <summary>Every death of a monster counts the same, and a fight reaches only what it can reach (prompt 228).</summary>
public sealed class FairFightWorldTests
{
    private const ulong Hero = 228UL;
    private const ulong Partner = 229UL;
    private const float Tile = 32f;

    public enum Death
    {
        Blow,
        Shot,
        PulseOfTheHero,
        PulseOfNobodyAfterABlow,
        TrapAfterABlow,
    }

    public enum Unclaimed
    {
        PulseOfNobody,
        PulseOfACasterWhoLeft,
        Trap,
    }

    [Theory]
    [InlineData(Death.Blow)]
    [InlineData(Death.Shot)]
    [InlineData(Death.PulseOfTheHero)]
    [InlineData(Death.PulseOfNobodyAfterABlow)]
    [InlineData(Death.TrapAfterABlow)]
    public void AMonsterTheHeroHurt_IsAKill_HoweverItDies(Death death)
    {
        Arena arena = new();
        arena.SeedAnEmptyCryptChest();
        Entity warden = arena.SpawnWarden();
        ulong power = arena.State(Hero).Power;

        switch (death)
        {
            case Death.Blow:
                arena.SlayByHand(Hero, warden);
                break;
            case Death.Shot:
                arena.State(Hero).Inventory.SetSlot(0, arena.Item("hunting_bow"));
                arena.SlayByHand(Hero, warden, range: 90f);
                break;
            case Death.PulseOfTheHero:
                arena.Bleed(warden, arena.State(Hero).Entity);
                break;
            case Death.PulseOfNobodyAfterABlow:
                arena.Wound(Hero, warden);
                arena.Bleed(warden, Entity.Null);
                break;
            case Death.TrapAfterABlow:
                arena.Wound(Hero, warden);
                arena.Trap(warden);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(death));
        }

        arena.World.Simulation.Entities.IsAlive(warden).Should().BeFalse();
        arena.Chest.IsEmpty.Should().BeFalse("the crypt is told");
        arena.State(Hero).Codex.GetKillCount(arena.ArchetypeOf("crypt_warden")).Should().Be(1);
        arena.State(Hero).Power.Should().BeGreaterThan(power);
    }

    [Theory]
    [InlineData(Unclaimed.PulseOfNobody)]
    [InlineData(Unclaimed.PulseOfACasterWhoLeft)]
    [InlineData(Unclaimed.Trap)]
    public void AMonsterNobodyHereHurt_StillDies_AndPaysNothing(Unclaimed death)
    {
        Arena arena = new();
        arena.SeedAnEmptyCryptChest();
        Entity warden = arena.SpawnWarden();
        ulong power = arena.State(Hero).Power;
        int onTheGround = arena.World.LyingLoot.Count;

        switch (death)
        {
            case Unclaimed.PulseOfNobody:
                arena.Bleed(warden, Entity.Null);
                break;
            case Unclaimed.PulseOfACasterWhoLeft:
                arena.Enter(Partner);
                Entity caster = arena.State(Partner).Entity;
                arena.StartBleeding(warden, caster);
                arena.Leave(Partner);
                arena.Pulse(warden);
                break;
            case Unclaimed.Trap:
                arena.Trap(warden);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(death));
        }

        arena.World.Simulation.Entities.IsAlive(warden).Should().BeFalse();
        arena.Chest.IsEmpty.Should().BeFalse("the death counts");
        arena.State(Hero).Codex.GetKillCount(arena.ArchetypeOf("crypt_warden")).Should().Be(0);
        arena.State(Hero).Power.Should().Be(power);
        arena.World.LyingLoot.Count.Should().Be(onTheGround);
    }

    [Fact]
    public void TheLastToHurtItLeft_TheOneBeforeThemIsPaid()
    {
        Arena arena = new();
        arena.Enter(Partner);
        Entity warden = arena.SpawnWarden();
        arena.Wound(Hero, warden);
        arena.Wound(Partner, warden);
        arena.Leave(Partner);

        arena.Trap(warden);

        arena.World.Simulation.Entities.IsAlive(warden).Should().BeFalse();
        arena.State(Hero).Codex.GetKillCount(arena.ArchetypeOf("crypt_warden")).Should().Be(1);
    }

    [Fact]
    public void ACastSkill_StandsARestingPlayerUp()
    {
        Arena arena = new();
        PlayerState hero = arena.State(Hero);
        hero.Progression.SetSkillRank(SkillCatalog.VitalSurgeId, 1);
        _ = hero.Progression.TryAutoAssignSkill(SkillCatalog.VitalSurgeId);
        hero.RestoreMana(999f);
        arena.World.TrySetResting(Hero, rest: true).Should().Be(OpStatus.Ok);
        arena.Step(30);
        hero.RestMode.Should().NotBe(RestMode.None);

        _ = arena.World.EnqueueAttackInput(Hero, 0UL, arena.Position(Hero), AbilityInputEncoding.EncodeSkill(SkillCatalog.VitalSurgeId));
        arena.Step(2);

        arena.Sink.SkillCasts.Should().NotBeEmpty("the skill was really cast");
        hero.RestMode.Should().Be(RestMode.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASwing_ChargesNothing_ForAMonsterBehindAWall(bool walled)
    {
        Arena arena = new();
        PlayerState hero = arena.State(Hero);
        hero.Inventory.SetSlot(0, arena.Item("copper_sword"));
        Entity target = arena.Spawn("crypt_spider", arena.Position(Hero) + new Vector2(40f, 0f));
        if (walled)
        {
            arena.WallEastOfTheHero();
        }

        float stamina = hero.CurrentStamina = hero.Stats.MaxStamina;
        float health = arena.Health(target);

        _ = arena.World.EnqueueAttackInput(Hero, 0UL, arena.Position(Hero) + new Vector2(40f, 0f), 0);
        arena.Step(1);

        if (walled)
        {
            hero.CurrentStamina.Should().Be(stamina);
            arena.Health(target).Should().Be(health);
        }
        else
        {
            hero.CurrentStamina.Should().BeLessThan(stamina, "the same swing in the open pays for what it strikes");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AShot_HitsTheFirstLivingBodyOnItsPath(bool nearerIsDead)
    {
        Arena arena = new();
        arena.Enter(Partner);
        arena.Enter(Partner + 1UL);
        Vector2 origin = arena.At(0);
        // The first to enter is looked at first, so it is the one that must not be chosen: dead and near, or farther.
        ulong first = Partner;
        ulong second = Partner + 1UL;
        arena.Place(Hero, origin - new Vector2(200f, 0f));
        arena.Place(first, origin + new Vector2(nearerIsDead ? 40f : 70f, 0f));
        arena.Place(second, origin + new Vector2(nearerIsDead ? 70f : 40f, 0f));
        if (nearerIsDead)
        {
            WorldProbe.Kill(arena.World, arena.State(first));
        }

        float before = arena.Health(arena.State(second).Entity);
        float other = arena.Health(arena.State(first).Entity);
        Entity shooter = arena.Spawn("dune_scorpion", origin - new Vector2(0f, 64f));

        _ = arena.World.Damage.LaunchMonsterProjectile(new ProjectileLaunchRequest(
            shooter, origin, new Vector2(3000f, 0f), 20f, uint.MaxValue, 10U, 6f, 6));
        arena.Step(1);

        arena.Health(arena.State(second).Entity).Should().BeLessThan(before);
        if (!nearerIsDead)
        {
            arena.Health(arena.State(first).Entity).Should().Be(other);
        }
    }

    [Fact]
    public void AShotOfAShooterNowDead_KeepsItsNameAndItsEffect()
    {
        Arena arena = new();
        PlayerState hero = arena.State(Hero);
        Vector2 origin = arena.At(0);
        arena.Place(Hero, origin + new Vector2(60f, 0f));
        Entity shooter = arena.Spawn("dune_scorpion", origin);
        arena.Aim(shooter, "dune_scorpion", AttackKind.Projectile);
        _ = arena.World.Damage.LaunchMonsterProjectile(new ProjectileLaunchRequest(
            shooter, origin, new Vector2(300f, 0f), 20f, uint.MaxValue, 30U, 6f, 6));
        arena.World.Simulation.DespawnEntity(shooter);
        float health = arena.Health(hero.Entity);

        arena.Step(10);

        arena.Health(hero.Entity).Should().BeLessThan(health);
        arena.World.StatusRules.TryGetBuffer(hero.Entity, out StatusEffectBuffer buffer).Should().BeTrue();
        arena.World.StatusRules.Catalog.TryGetByKey("poisoned", out StatusEffectDefinition poison).Should().BeTrue();
        buffer.ActiveEffects.ToArray().Select(e => e.EffectId).Should().Contain(poison.Id);
    }

    [Fact]
    public void AKillByTheShotOfAShooterNowDead_NamesTheShooter()
    {
        Arena arena = new();
        PlayerState hero = arena.State(Hero);
        Vector2 origin = arena.At(0);
        arena.Place(Hero, origin + new Vector2(60f, 0f));
        Entity shooter = arena.Spawn("dune_scorpion", origin);
        _ = arena.World.Damage.LaunchMonsterProjectile(new ProjectileLaunchRequest(
            shooter, origin, new Vector2(300f, 0f), 5_000f, uint.MaxValue, 30U, 6f, 6));
        arena.World.Simulation.DespawnEntity(shooter);

        arena.Step(10);

        hero.IsDead.Should().BeTrue();
        arena.Sink.PlayerDeaths.Should().ContainSingle().Which.Death.KillerArchetypeId.Should().Be(arena.ArchetypeOf("dune_scorpion"));
    }

    /// <summary>One hero on open grass with a crypt chest nearby, in a world where only the test places monsters.</summary>
    private sealed class Arena
    {
        private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;

        // Every attack that names a status applies it, so the fight does not turn on a roll.
        private readonly CreatureContent _creatures = TestCreatures.WithoutWanderers() with { Catalog = CatalogWithSureProcs() };
        private readonly GameEconomy _economy;
        private readonly int _tileX;
        private readonly int _tileY;

        private static MonsterCatalog CatalogWithSureProcs()
        {
            JsonNode document = JsonNode.Parse(File.ReadAllText(Path.Combine(s_configDir, CreatureContent.MonstersFileName)))!;
            foreach (JsonNode? monster in document["monsters"]!.AsArray())
            {
                foreach (JsonNode? attack in monster!["attacks"]!.AsArray())
                {
                    attack!["procChance"] = 1f;
                }
            }

            return MonsterCompiler.LoadFromJson(document.ToJsonString());
        }

        public Arena()
        {
            static string Read(string file) => File.ReadAllText(Path.Combine(s_configDir, file));
            _economy = GameEconomy.Load(
                Read("items.json"),
                Read("recipes.json"),
                Read("economy.json"),
                Read("crafting_fees.json"),
                Read("loot.json"),
                Read("enhancement.json"),
                Read("repair.json"),
                treasureJson: Read("treasure.json"));
            this.World = TestWorld.Create(this.Sink, d => d with
            {
                Economy = _economy,
                Creatures = _creatures,
                Entropy = TestGameplayEntropy.Create(228UL),
                Time = this.Time,
            });
            Vector2 spawn = this.World.DefaultSpawnWorldPosition;
            _tileX = (int)MathF.Floor(spawn.X / Tile);
            _tileY = (int)MathF.Floor(spawn.Y / Tile);
            for (int y = -5; y <= 5; y++)
            {
                for (int x = -8; x <= 8; x++)
                {
                    this.World.Chunks.LayTile(_tileX + x, _tileY + y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, IsSolid: false, Variant: 0));
                }
            }

            this.Enter(Hero);
            // Towards the east edge of the tile, so a blow still reaches across a one-tile wall.
            this.Place(Hero, this.At(0) + new Vector2(10f, 0f));
        }

        public AuthoritativeWorld World { get; }

        public RecordingOutboundSink Sink { get; } = new();

        public ManualClock Time { get; } = new(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));

        public ChestState Chest
        {
            get
            {
                (int x, int y) = this.ChestTile;
                this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
                delta!.Contents.TryGetChest(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), out ChestState? chest).Should().BeTrue();
                return chest!;
            }
        }

        private (int X, int Y) ChestTile => (_tileX - 3, _tileY + 2);

        public Vector2 At(int column) => new((_tileX + column + 0.5f) * Tile, (_tileY + 0.5f) * Tile);

        public void Enter(ulong connection)
        {
            Vector2 spawn = this.World.DefaultSpawnWorldPosition;
            this.World.TryEnterWorld(connection, new CharacterRecord(
                Guid.NewGuid(), Guid.NewGuid(), $"Fighter{connection}", 100UL, default, spawn.X, spawn.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(new InventoryContainer(PlayerInventoryLayout.TotalCapacity)), DateTimeOffset.UnixEpoch,
                Flags: CharacterTraits.StarterLoadoutGranted)).Status.Should().Be(OpStatus.Ok);
            this.Step(1);
        }

        /// <summary>Signs the player out and waits until nothing of them stands in the world.</summary>
        public void Leave(ulong connection)
        {
            Guid character = this.State(connection).SourceCharacter.Id;
            this.World.LeaveWorld(connection).Should().BeTrue();
            for (int i = 0; i < 90 * 30 && WorldProbe.Players(this.World).FindByCharacter(character) is not null; i++)
            {
                this.Heal(Hero);
                this.Step(1);
            }

            WorldProbe.Players(this.World).FindByCharacter(character).Should().BeNull();
        }

        public PlayerState State(ulong connection)
        {
            this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        public Vector2 Position(ulong connection) => this.World.Simulation.Entities.GetTransform(this.State(connection).Entity).Position;

        public void Place(ulong connection, Vector2 at) =>
            this.World.Simulation.Entities.SetTransform(this.State(connection).Entity, new Transform2D(at));

        public float Health(Entity entity) => this.World.Simulation.Entities.GetHealth(entity).Current;

        public ItemSlot Item(string code)
        {
            uint id = _economy.Items.ResolveId(code);
            _ = _economy.Items.TryGet(id, out ItemCatalogEntry? entry);
            return new ItemSlot(id, 1, Durability: entry?.MaxDurability ?? 0f);
        }

        public ushort ArchetypeOf(string id) => _creatures.Catalog.GetDefinition(_creatures.Catalog.GetIndex(id)).ArchetypeId;

        public void WallEastOfTheHero()
        {
            for (int y = -3; y <= 3; y++)
            {
                this.World.Chunks.Buildings.ForcePlaceStructure(_tileX + 1, _tileY + y, StructureKind.StoneWall);
            }
        }

        public void SeedAnEmptyCryptChest()
        {
            (int x, int y) = this.ChestTile;
            this.World.Chunks.Buildings.ForcePlaceStructure(x, y, StructureKind.CryptChest);
            this.World.Crypts.SeedCavernChestLocked(x, y);
            this.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
            delta!.Contents.SetChest(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), new ChestState { FilledAtUnixMs = this.Chest.FilledAtUnixMs });
            this.Time.Advance(TimeSpan.FromHours(3));
        }

        /// <summary>Spawns a monster and lets the world give it its network identity.</summary>
        public Entity Spawn(string id, Vector2 position)
        {
            ushort index = _creatures.Catalog.GetIndex(id);
            ScaledMonsterStats stats = new MonsterScaling(_creatures.Spawning).Compute(0f, false, _creatures.Catalog.GetDefinition(index));
            Entity monster = MonsterFactory.Spawn(
                this.World.Simulation,
                _creatures.Catalog,
                new MonsterBirth(index, position, stats, _creatures.Spawning.MonsterLayer, _creatures.Spawning.TargetLayerMask));
            this.Step(1);
            this.World.Simulation.Entities.SetTransform(monster, new Transform2D(position));
            return monster;
        }

        public Entity SpawnWarden() => this.Spawn("crypt_warden", this.Position(Hero) + new Vector2(24f, 0f));

        /// <summary>Puts the monster in the middle of its attack of that kind, as when it lets a shot go.</summary>
        public void Aim(Entity monster, string id, AttackKind kind)
        {
            _creatures.Catalog.GetAttackProfileRange(_creatures.Catalog.GetIndex(id), out ushort first, out int count);
            ushort profile = Enumerable.Range(first, count)
                .Select(i => (ushort)i)
                .First(i => _creatures.Catalog.TryGetAttackProfileDefinition(i, out AttackProfileDefinition? d) && d!.Kind == kind);
            this.World.Simulation.Entities.SetComponent(monster, new AttackStateComponent(
                AttackPhase.Active, kind, profile, 0U, 100U, 0U, 100U, Entity.Null, default, default, new Vector2(1f, 0f), 0f, 0U, 1f, default));
        }

        /// <summary>Swings or shoots at the monster, kept in place and on its last legs, until it dies.</summary>
        public void SlayByHand(ulong connection, Entity monster, float range = 24f)
        {
            Vector2 at = this.Position(connection) + new Vector2(range, 0f);
            for (int i = 0; i < 120 && this.World.Simulation.Entities.IsAlive(monster); i++)
            {
                this.Hold(monster, at, 0.5f);
                this.State(connection).RestoreMana(999f);
                _ = this.World.EnqueueAttackInput(connection, 0UL, at, 0);
                this.Step(1);
            }

            this.World.Simulation.Entities.IsAlive(monster).Should().BeFalse();
        }

        /// <summary>One blow that hurts the monster and leaves it alive.</summary>
        public void Wound(ulong connection, Entity monster)
        {
            Vector2 at = this.Position(connection) + new Vector2(24f, 0f);
            this.World.Simulation.Entities.SetHealth(monster, new HealthComponent(10_000f, 10_000f));
            for (int i = 0; i < 120 && this.Health(monster) >= 10_000f; i++)
            {
                this.Hold(monster, at, this.Health(monster));
                _ = this.World.EnqueueAttackInput(connection, 0UL, at, 0);
                this.Step(1);
            }

            this.Health(monster).Should().BeLessThan(10_000f);
        }

        public void StartBleeding(Entity monster, Entity caster)
        {
            this.World.Simulation.Entities.SetHealth(monster, new HealthComponent(0.5f, 100f));
            _ = this.World.StatusRules.Attach(monster);
            this.World.StatusRules.Catalog.TryGetByKey("bleeding", out StatusEffectDefinition bleeding).Should().BeTrue();
            this.World.StatusRules.Apply(monster, bleeding, caster, StatusSource.Skill, 0).Should().BeTrue();
        }

        /// <summary>Keeps the monster on its last legs until a pulse has done for it.</summary>
        public void Pulse(Entity monster)
        {
            for (int i = 0; i < 90 && this.World.Simulation.Entities.IsAlive(monster); i++)
            {
                float max = this.World.Simulation.Entities.GetHealth(monster).Max;
                this.World.Simulation.Entities.SetHealth(monster, new HealthComponent(0.5f, max));
                this.Step(1);
            }
        }

        public void Bleed(Entity monster, Entity caster)
        {
            this.StartBleeding(monster, caster);
            this.Pulse(monster);
        }

        /// <summary>Lays a spike trap under the monster and holds it there until the trap has done for it.</summary>
        public void Trap(Entity monster)
        {
            // Out of the hero's reach, so only the trap can end it.
            Vector2 at = this.At(4);
            this.World.Chunks.Buildings.ForcePlaceStructure(_tileX + 4, _tileY, StructureKind.SpikeTrap);
            for (int i = 0; i < 120 && this.World.Simulation.Entities.IsAlive(monster); i++)
            {
                this.Hold(monster, at, 0.5f);
                this.Step(1);
            }
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        private void Hold(Entity monster, Vector2 at, float health)
        {
            ref Transform2D transform = ref this.World.Simulation.Entities.GetTransform(monster);
            transform = transform with { Position = at };
            float max = this.World.Simulation.Entities.GetHealth(monster).Max;
            this.World.Simulation.Entities.SetHealth(monster, new HealthComponent(health, max));
            this.Heal(Hero);
        }

        private void Heal(ulong connection)
        {
            PlayerState player = this.State(connection);
            float max = this.World.Simulation.Entities.GetHealth(player.Entity).Max;
            this.World.Simulation.Entities.SetHealth(player.Entity, new HealthComponent(max, max));
        }
    }
}
