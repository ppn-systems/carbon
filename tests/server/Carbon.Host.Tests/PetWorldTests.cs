// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Progression.Quests;
using Carbon.Progression.Achievements;
using Carbon.Application.World.WorldBoss;
using Carbon.Abstractions.Social;
using Carbon.Creatures.Components;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures;
using Carbon.Creatures.Pets;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Items.Definitions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Pets through a real world (ADR-104): taming, the fight, growth, hiding, knock out and the saved stable.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class PetWorldTests
{
    private const ulong Conn = 91UL;
    private const ulong Other = 92UL;
    private const int TickRate = 30;

    [Fact]
    public void Treat_OnAWeakenedBeast_TamesItWithoutLootOrPower()
    {
        Fixture f = new(tameChance: "1");
        f.Hero.Quest = QuestWorldFixture.QuestAt("mastery_pet");
        Entity slime = f.SpawnMonster("wild_slime", health: 0.2f);
        ulong power = f.Hero.Power;

        f.UseTreat();

        f.LastStatus.Result.Should().Be(PetResult.Tamed);
        f.Hero.Pets.Count.Should().Be(1);
        f.Hero.Pets[0].Species.Should().Be(101);
        f.Treats.Should().Be(9);
        f.World.Simulation.Entities.IsAlive(slime).Should().BeFalse();
        f.World.GroundLoot.Count.Should().Be(0);
        f.Hero.Power.Should().Be(power);
        f.Kills.Should().Be(0);
        f.Hero.Quest.Progress.Should().Be(1L, "the taming quest counts it");
    }

    [Fact]
    public void Call_APet_GivesItNoBrainThatCouldThinkLessOften()
    {
        Fixture f = new();

        _ = f.GivePet();

        f.Hero.Companion.Spawned.Should().NotBeNull();
        f.World.Simulation.Entities.HasComponent<AiBrainComponent>(f.Hero.Companion.Entity).Should().BeFalse(
            "a pet is stepped by the world on every tick, not by the AI system (ADR-112 D3)");
    }

    [Theory]
    [InlineData("healthy", PetResult.TooHealthy)]
    [InlineData("far", PetResult.NoTarget)]
    [InlineData("elite", PetResult.NoTarget)]
    [InlineData("species", PetResult.NoTarget)]
    [InlineData("full", PetResult.StableFull)]
    public void Treat_WhenNothingCanBeTamed_StaysInTheBag(string why, PetResult expected)
    {
        Fixture f = new(tameChance: "1");
        _ = f.SpawnMonster(
            why == "species" ? "skeleton_archer" : "wild_slime",
            health: why == "healthy" ? 0.25f : 0.2f,
            tiles: why == "far" ? 4f : 1f,
            rank: why == "elite" ? MonsterRank.Elite : MonsterRank.Normal);

        for (int i = 0; why == "full" && i < PetRoster.Capacity; i++)
        {
            f.Hero.Pets.TryAdd(101).Should().BeTrue();
        }

        int before = f.Hero.Pets.Count;
        f.UseTreat();

        f.LastStatus.Result.Should().Be(expected);
        f.Treats.Should().Be(10);
        f.Hero.Pets.Count.Should().Be(before);
    }

    [Fact]
    public void Treat_ThatMisses_CostsOneAndRaisesTheNextChanceOfThatSpecies()
    {
        Fixture f = new(tameChance: "0.000001", tameChancePerMiss: "0");
        _ = f.SpawnMonster("wild_slime", health: 0.2f);

        f.UseTreat();
        f.LastStatus.Result.Should().Be(PetResult.Missed);

        // A second press inside the item cooldown does nothing at all.
        f.Attack();
        f.Treats.Should().Be(9);
        f.UseTreat();

        f.Treats.Should().Be(8);
        f.Hero.Pets.MissesOf(101).Should().Be(2);
        f.Hero.Pets.MissesOf(103).Should().Be(0);
    }

    [Fact]
    public void TameChance_Is35PercentPlus15ForEveryMiss()
    {
        PetRules rules = CreatureContent.LoadDefault().Pets!;

        new[] { rules.TameChance(0), rules.TameChance(1), rules.TameChance(3), rules.TameChance(9) }
            .Should().Equal([0.35f, 0.5f, 0.8f, 1f], static (a, b) => Math.Abs(a - b) < 0.0001f);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(40)]
    [InlineData(100)]
    public void Bite_OfATopLevelPet_StaysUnderATenthOfTheOwnersStrike(int stage)
    {
        Fixture f = new();
        f.Hero.Power = f.World.Progression.GetStagePowerThreshold(stage);
        f.RecomputeHero();
        _ = f.GivePet(level: 30);
        Entity target = f.SpawnMonster("rock_golem", health: 1f, maxHealth: 10_000_000f);
        ulong targetId = f.NetworkId(target);

        for (int i = 0; i < 8; i++)
        {
            f.Attack(hotbarSlot: 1); // an empty hand, not the bait
            f.Step(TickRate);
        }

        // The smallest of the owner's strikes, so that a lucky critical does not widen the bound.
        float strike = f.Sink.CombatHits.Where(h => h.DefenderNetworkId == targetId && h.AttackerNetworkId == f.HeroNetworkId).Min(h => h.Damage);

        float[] bites = [.. f.Sink.CombatHits.Where(h => h.DefenderNetworkId == targetId && h.AttackerNetworkId != f.HeroNetworkId).Select(h => h.Damage)];
        bites.Should().NotBeEmpty();
        bites.Max().Should().BeLessThan(strike * 0.1f);
        bites.Min().Should().BeGreaterThan(0f);
    }

    [Fact]
    public void Kill_MonsterSharingALootTable_TheModEventNamesTheMonster()
    {
        Fixture f = new();
        _ = f.GivePet();
        Entity target = f.SpawnMonster("frost_wolf", health: 1f, maxHealth: 40f);
        f.Hero.Companion.Attacker = target;
        f.Hero.Companion.AttackerUntil = ulong.MaxValue;
        f.World.Simulation.Entities.SetHealth(target, new HealthComponent(0.5f, 40f));

        f.Step(6 * TickRate);

        f.KilledIds.Should().Equal("frost_wolf");
    }

    [Fact]
    public void Kill_ByThePet_IsCreditedToTheOwnerOnceAndTeachesThePet()
    {
        Fixture f = new();
        PetRecord pet = f.GivePet();
        Entity target = f.SpawnMonster("wild_slime", health: 1f, maxHealth: 40f);
        f.Hero.Companion.Attacker = target;
        f.Hero.Companion.AttackerUntil = ulong.MaxValue;
        f.World.Simulation.Entities.SetHealth(target, new HealthComponent(0.5f, 40f));
        ulong power = f.Hero.Power;

        f.Step(6 * TickRate);

        f.World.Simulation.Entities.IsAlive(target).Should().BeFalse();
        f.Kills.Should().Be(1);
        f.Hero.Power.Should().BeGreaterThan(power);
        pet.Experience.Should().BeGreaterThan(0U);
    }

    [Fact]
    public void Pet_OutsideTheOwnersReach_DoesNotAttack()
    {
        Fixture f = new();
        _ = f.GivePet();
        Entity target = f.SpawnMonster("rock_golem", health: 1f, tiles: 8f, maxHealth: 1000f);
        f.Hero.Companion.OwnerTarget = target;
        f.Hero.Companion.OwnerTargetUntil = ulong.MaxValue;

        f.Step(6 * TickRate);

        f.Sink.CombatHits.Should().NotContain(h => h.DefenderNetworkId == f.NetworkId(target));
    }

    [Fact]
    public void HungryPet_FollowsButDoesNotFight_AndEatsFromTheBag()
    {
        Fixture f = new();
        PetRecord pet = f.GivePet();
        pet.Fullness = 0f;
        Entity target = f.SpawnMonster("rock_golem", health: 1f, maxHealth: 1000f);
        f.Hero.Companion.OwnerTarget = target;
        f.Hero.Companion.OwnerTargetUntil = ulong.MaxValue;
        f.Step(3 * TickRate);
        f.Sink.CombatHits.Should().BeEmpty();
        f.Hero.Companion.Presence.Should().Be(PetPresence.Following);

        uint wheat = f.Economy.ItemRules.ItemCatalog.ResolveId("wheat");
        f.Hero.Inventory.SetSlot(3, new ItemSlot(wheat, 2));
        f.World.TryPetCommand(Conn, PetAction.Feed, 0, 3).Should().Be(OpStatus.Ok);
        f.Step(1);

        f.LastStatus.Result.Should().Be(PetResult.Fed);
        pet.Fullness.Should().BeGreaterThan(30f);
        f.Hero.Inventory.CountItem(wheat).Should().Be(1);
        f.World.TryPetCommand(Conn, PetAction.Feed, 0, 0).Should().Be(OpStatus.Ok);
        f.Step(1);
        f.LastStatus.Result.Should().Be(PetResult.NotFood);
        f.Treats.Should().Be(10);
    }

    [Fact]
    public void FetchingPet_LeavesWhatItsOwnerThrewDown()
    {
        Fixture f = new();
        _ = f.GivePet();
        f.World.TryDropInventoryItem(Conn, 0, 0).Should().Be(OpStatus.Ok);

        f.Step(3 * TickRate);

        f.Treats.Should().Be(0);
        f.World.GroundLoot.Count.Should().Be(1);
    }

    [Fact]
    public void SummonedBeast_CannotBeTamed()
    {
        Fixture f = new(tameChance: "1");
        _ = f.SpawnMonster("wild_slime", health: 0.2f, traits: MonsterTraits.Summoned);

        f.UseTreat();

        f.LastStatus.Result.Should().Be(PetResult.NoTarget);
        f.Treats.Should().Be(10);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(10f, 30f)]
    public void Treat_OnABeastSomeoneElseFought_IsRefused(float own, float rival)
    {
        Fixture f = new(tameChance: "1");
        f.EnterOther();
        Entity slime = f.SpawnMonster("wild_slime", health: 0.2f, foughtByHero: false);
        f.Damage(Conn, slime, own);
        f.Damage(Other, slime, rival);

        f.UseTreat();

        f.LastStatus.Result.Should().Be(PetResult.NotYours);
        f.Treats.Should().Be(10);
        f.World.Simulation.Entities.IsAlive(slime).Should().BeTrue();
    }

    [Fact]
    public void Treat_OnABeastAPartyMemberFoughtHarder_IsAllowed()
    {
        Fixture f = new(tameChance: "1");
        f.EnterOther();
        f.World.Parties = new Pair(f.Hero.Session.CharacterId, f.Player(Other).Session.CharacterId);
        Entity slime = f.SpawnMonster("wild_slime", health: 0.2f, foughtByHero: false);
        f.Damage(Conn, slime, 10f);
        f.Damage(Other, slime, 30f);

        f.UseTreat();

        f.LastStatus.Result.Should().Be(PetResult.Tamed);
    }

    [Fact]
    public async Task Kill_ByThePet_CountsOnceForTheOwnersQuestAndAchievements()
    {
        Fixture f = new();
        AchievementProbe probe = new();
        f.World.Achievements = probe.Ledger;
        _ = f.GivePet();
        int quest = 0;
        while (QuestCatalog.Embedded[quest].Kind != QuestGoalKind.Kill || QuestCatalog.Embedded[quest].Count < 2)
        {
            quest++;
        }

        Entity target = f.SpawnMonster(QuestCatalog.Embedded[quest].Target, health: 1f, maxHealth: 1f);
        f.World.Simulation.Entities.SetHealth(target, new HealthComponent(0.001f, 100f));
        f.Hero.Quest = QuestWorldFixture.QuestAt(quest);
        f.Hero.Companion.OwnerTarget = target;
        f.Hero.Companion.OwnerTargetUntil = ulong.MaxValue;

        f.Step(5 * TickRate);

        f.World.Simulation.Entities.IsAlive(target).Should().BeFalse();
        f.Hero.Quest.Progress.Should().Be(1L);
        (await probe.CountAsync(f.Hero.Session.CharacterId, AchievementCounter.MonsterKills)).Should().Be(1U);
    }

    [Fact]
    public void Pet_OnTheEventBoss_AddsItsOwnersDamageAndIsIgnoredByTheFight()
    {
        WorldBossFixture f = new();
        f.Raise();
        f.Move(1UL, f.BossPosition + new Vector2(48f, 0f));
        PlayerState hero = f.Player(1UL);
        hero.Pets.TryAdd(123).Should().BeTrue("the boar draws monsters away");
        hero.Pets.TryChoose(0).Should().BeTrue();
        f.Step(1);
        hero.Companion.OwnerTarget = f.World.WorldBoss.WorldBossEntity;
        hero.Companion.OwnerTargetUntil = ulong.MaxValue;
        float before = f.BossHealth;

        f.Step(5 * 30);

        BossContribution share = f.World.WorldBoss.WorldBossShareOf(hero.SourceCharacter.Id);
        share.Damage.Should().BeGreaterThan(0f).And.BeApproximately(before - f.BossHealth, 0.5f);
        share.Hits.Should().Be(0, "a bite is not one of the owner's blows");
        hero.Pets[0].Health.Should().Be(1f);
        hero.Companion.Distracted.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Pet_IsPutAwayWhileItsOwnerRides()
    {
        Fixture f = new();
        _ = f.GivePet();
        const uint horse = 440;
        f.Economy.ItemRules.Items.TryGet(horse, out ItemArchetype? def).Should().BeTrue();
        f.Hero.Inventory.SetSlot(5, new ItemSlot(horse, 1, InstanceId: 9, Durability: def!.MaxDurability));
        f.World.TrySelectHotbarSlot(Conn, 5).Should().Be(OpStatus.Ok);
        f.Step(2);
        f.Hero.Companion.Presence.Should().Be(PetPresence.Hidden);

        f.World.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);
        f.Step(2);
        f.Hero.Companion.Presence.Should().Be(PetPresence.Following);
    }

    [Fact]
    public void Treat_AfterARealBlow_IsAllowed()
    {
        Fixture f = new(tameChance: "1");
        Entity slime = f.SpawnMonster("wild_slime", health: 1f, foughtByHero: false, maxHealth: 100_000f);
        f.Step(2 * TickRate);
        f.Attack(1);
        f.World.Simulation.Entities.GetHealth(slime).Current.Should().BeLessThan(100_000f);
        f.World.Simulation.Entities.SetHealth(slime, new HealthComponent(100f, 100_000f));
        f.World.Simulation.Entities.SetTransform(slime, new Transform2D(f.Position(f.Hero.Entity) + new Vector2(32f, 0f)));

        f.UseTreat();

        f.LastStatus.Result.Should().Be(PetResult.Tamed);
    }

    [Fact]
    public void Players_NeverStrikeAPet()
    {
        Fixture f = new();
        _ = f.GivePet();
        f.EnterOther();
        f.Step(2 * TickRate);
        ulong petId = f.Hero.Companion.NetworkId;
        Vector2 at = f.Position(f.Hero.Companion.Entity);
        float health = f.World.Simulation.Entities.GetHealth(f.Hero.Companion.Entity).Current;

        foreach (ulong conn in new[] { Conn, Other })
        {
            _ = f.World.EnqueueAttackInput(conn, petId, at, 1);
        }

        f.Step(TickRate);

        f.Sink.CombatHits.Should().NotContain(h => h.DefenderNetworkId == petId);
        f.World.Simulation.Entities.GetHealth(f.Hero.Companion.Entity).Current.Should().Be(health);
    }

    [Fact]
    public async Task Pet_IsPutAwayInADuelAndReturnsAfterIt()
    {
        Fixture f = new();
        _ = f.GivePet();
        f.EnterOther();
        ulong otherId = f.Player(Other).Session.PlayerNetworkId;
        // The fixture keeps its hero in god mode, in which nobody duels.
        f.Hero.IsGodMode = false;
        Task<WorldMutationOutcome> invite = f.World.Duels.SubmitDuelCommandAsync(Conn, DuelAction.Invite, otherId).AsTask();
        f.Step(1);
        ((DuelResult)(await invite.ConfigureAwait(true)).Revision).Should().Be(DuelResult.None);
        _ = f.World.Duels.SubmitDuelCommandAsync(Other, DuelAction.Accept, f.HeroNetworkId).AsTask();
        f.Step(2);

        f.Hero.Companion.Presence.Should().Be(PetPresence.Hidden);
        f.Hero.Companion.Spawned.Should().BeNull();

        _ = f.World.Duels.SubmitDuelCommandAsync(Conn, DuelAction.Forfeit, otherId).AsTask();
        f.Step(2);
        f.Hero.Companion.Presence.Should().Be(PetPresence.Following);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Pet_IsPutAwayInDeepWaterAndOnABoat(bool boat)
    {
        Fixture f = new();
        _ = f.GivePet();
        Vector2 land = f.Position(f.Hero.Entity);
        if (boat)
        {
            f.Hero.Inventory.SetSlot(1, new ItemSlot(f.Economy.ItemRules.ItemCatalog.ResolveId("wood_boat"), 1, 0, 100f));
            f.World.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);
        }

        f.MoveHeroToDeepWater();
        f.Step(2);

        f.Hero.Companion.Presence.Should().Be(PetPresence.Hidden);
        f.MoveHero(land);
        f.Step(2);
        f.Hero.Companion.Presence.Should().Be(PetPresence.Following);
    }

    [Fact]
    public void Pet_IsPutAwayInTheTower()
    {
        Fixture f = new(generator: "tower");
        _ = f.GivePet();
        f.Step(2);

        f.Hero.Companion.Presence.Should().Be(PetPresence.Hidden);
        f.Hero.Companion.Spawned.Should().BeNull();
    }

    [Fact]
    public void KnockedOutPet_ReturnsAfterThreeMinutes_AlsoOverARelog()
    {
        Fixture f = new();
        PetRecord pet = f.GivePet();
        pet.Health = 0.01f;
        Entity target = f.SpawnMonster("rock_golem", health: 1f, maxHealth: 100_000f);
        f.Hero.Companion.OwnerTarget = target;
        f.Hero.Companion.OwnerTargetUntil = ulong.MaxValue;
        for (int i = 0; i < 20 * TickRate && f.Hero.Companion.Presence != PetPresence.KnockedOut; i++)
        {
            f.Step(1);
        }

        f.Hero.Companion.Presence.Should().Be(PetPresence.KnockedOut);
        f.World.Simulation.DespawnEntity(target);

        CharacterRecord saved = f.Relog();
        saved.Pets.Should().NotBeNull();
        f.Time.Now += TimeSpan.FromSeconds(179);
        f.Step(2);
        f.Hero.Companion.Presence.Should().Be(PetPresence.KnockedOut);

        f.Time.Now += TimeSpan.FromSeconds(2);
        f.Step(2);
        f.Hero.Companion.Presence.Should().Be(PetPresence.Following);
        f.LastStatus.Slots[0].Health.Should().Be(100);
    }

    [Fact]
    public void Distraction_EndsAndTheMonsterTurnsBackToTheOwner()
    {
        Fixture f = new();
        _ = f.GivePet(species: 118);
        Entity target = f.SpawnMonster("rock_golem", health: 1f, maxHealth: 100_000f);
        f.Hero.Companion.OwnerTarget = target;
        f.Hero.Companion.OwnerTargetUntil = ulong.MaxValue;
        for (int i = 0; i < 3 * TickRate && !f.Hero.Companion.Distracted.IsValid; i++)
        {
            f.Step(1);
        }

        Entity petEntity = f.Hero.Companion.Entity;
        f.Hero.Companion.Distracted.Should().Be(target);
        f.Step((2 * TickRate) + 2);

        f.World.Simulation.Entities.GetAttachmentStore<ThreatTable>().TryGet(target, out ThreatTable? threats).Should().BeTrue();
        threats!.GetThreat(petEntity).Should().Be(0f);
        f.World.Simulation.Entities.GetComponent<AiBrainComponent>(target).TargetEntity.Should().NotBe(petEntity);
    }

    [Fact]
    public void Release_AndDismiss_ChangeTheStable()
    {
        Fixture f = new();
        _ = f.GivePet();
        f.Step(1);
        f.World.TryPetCommand(Conn, PetAction.Dismiss, 0, 0).Should().Be(OpStatus.Ok);
        f.Step(1);
        f.LastStatus.Presence.Should().Be(PetPresence.None);
        f.Hero.Companion.Spawned.Should().BeNull();
        f.World.TryPetCommand(Conn, PetAction.Release, 0, 0).Should().Be(OpStatus.Ok);
        f.Step(1);
        f.LastStatus.Result.Should().Be(PetResult.Released);
        f.LastStatus.Count.Should().Be(0);
        f.World.TryPetCommand(Conn, PetAction.Summon, 0, 0).Should().Be(OpStatus.Ok);
        f.Step(1);
        f.LastStatus.Result.Should().Be(PetResult.Refused);
    }

    private sealed class AdjustableTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L);

        public override DateTimeOffset GetUtcNow() => this.Now;
    }

    private sealed class CountingObserver : IWorldLifecycleObserver
    {
        public int Kills { get; private set; }

        public List<string?> Ids { get; } = [];

        public void OnWorldEvent(in WorldLifecycleEvent worldEvent)
        {
            if (worldEvent.Kind == WorldLifecycleEventKind.MonsterKilled)
            {
                this.Kills++;
                this.Ids.Add(worldEvent.MonsterId);
            }
        }
    }

    private sealed class Pair(Guid first, Guid second) : IPartyRoster
    {
        public bool Exists(long partyId) => partyId == 1L;

        public bool TryGetLapse(long partyId, out Guid characterId)
        {
            characterId = default;
            return false;
        }

        public int CopyMembers(Guid characterId, Span<PartyMemberRef> members)
        {
            members[0] = new PartyMemberRef(first, Conn);
            members[1] = new PartyMemberRef(second, Other);
            return 2;
        }

        public int TakeLootTurn(Guid characterId) => 0;
    }

    private sealed class Fixture
    {
        private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        private readonly CreatureContent _creatures;
        private readonly CountingObserver _observer = new();
        private CharacterRecord _record;

        public Fixture(string? tameChance = null, string? tameChancePerMiss = null, string generator = "procedural")
        {
            static string Read(string file) => File.ReadAllText(Path.Combine(s_configDir, file));
            this.Economy = GameEconomy.Load(
                Read("items.json"), Read("recipes.json"), Read("economy.json"), Read("crafting_fees.json"), Read("loot.json"), Read("enhancement.json"), Read("repair.json"));
            _creatures = TestCreatures.WithoutWanderers(); // only the monsters a test places
            string pets = Read(PetRules.FileName);
            if (tameChance is not null)
            {
                pets = pets.Replace("\"tameChance\": 0.35", $"\"tameChance\": {tameChance}", StringComparison.Ordinal);
            }

            if (tameChancePerMiss is not null)
            {
                pets = pets.Replace("\"tameChancePerMiss\": 0.15", $"\"tameChancePerMiss\": {tameChancePerMiss}", StringComparison.Ordinal);
            }

            _creatures = _creatures with { Pets = PetRules.LoadFromJson(pets, _creatures.Catalog) };
            this.Time = new AdjustableTime();
            this.Sink = new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink();
            this.World = new AuthoritativeWorld(new AuthoritativeWorldDependencies
            {
                WorldSeed = 1337UL,
                TickRate = TickRate,
                GeneratorKind = generator,
                ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
                CharacterStore = Substitute.For<ICharacterStore>(),
                OutboundSink = this.Sink,
                Economy = this.Economy,
                Creatures = _creatures,
                Entropy = TestGameplayEntropy.Create(104UL),
                Time = this.Time,
                LifecycleObserver = _observer,
            });

            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            bag.SetSlot(0, new ItemSlot(_creatures.Pets.Settings.TreatItem, 10));
            Vector2 spawn = this.World.DefaultSpawnWorldPosition;
            _record = new CharacterRecord(
                Guid.NewGuid(), Guid.NewGuid(), "Tamer", Power: 100UL, Look: default, PositionX: spawn.X, PositionY: spawn.Y,
                CurrentHealth: 100f, MaxHealth: 100f, SelectedHotbarSlot: 0, InventoryBlob: InventoryBinaryCodec.Serialize(bag),
                UpdatedAtUtc: DateTimeOffset.UnixEpoch, Flags: CharacterTraits.StarterLoadoutGranted);
            this.World.TryEnterWorld(Conn, _record).Status.Should().Be(OpStatus.Ok);
            this.Step(1);
            this.Hero.IsGodMode = true;
        }

        public AuthoritativeWorld World { get; }

        public GameEconomy Economy { get; }

        public AdjustableTime Time { get; }

        public AuthoritativeWorldMultiplayerTests.RecordingOutboundSink Sink { get; }

        public List<Entity> Spawned { get; } = [];

        public int Kills => _observer.Kills;

        public List<string?> KilledIds => _observer.Ids;

        public PlayerState Hero => this.Player(Conn);

        public ulong HeroNetworkId => this.Hero.Session.PlayerNetworkId;

        public int Treats => this.Hero.Inventory.CountItem(_creatures.Pets!.Settings.TreatItem);

        public PetStatusSnapshot LastStatus => this.Sink.PetStatuses.Last(s => s.ConnectionId == Conn).Status;

        public PlayerState Player(ulong connection)
        {
            this.World.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
            return state!;
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.StepFixedTick();
            }
        }

        public Vector2 Position(Entity entity) => this.World.Simulation.Entities.GetTransform(entity).Position;

        public ulong NetworkId(Entity entity) => this.World.Simulation.Entities.GetComponent<NetworkIdentity>(entity).NetworkId;

        public PetRecord GivePet(ushort species = 101, byte level = 1)
        {
            this.Hero.Pets.TryAdd(species).Should().BeTrue();
            this.Hero.Pets.TryChoose(this.Hero.Pets.Count - 1).Should().BeTrue();
            PetRecord pet = this.Hero.Pets.Active!;
            pet.Level = level;
            this.Step(1);
            return pet;
        }

        public void RecomputeHero() =>
            this.World.TrySelectHotbarSlot(Conn, 1).Should().Be(OpStatus.Ok);

        public Entity SpawnMonster(
            string id,
            float health,
            float tiles = 1f,
            MonsterRank rank = MonsterRank.Normal,
            float maxHealth = 100f,
            MonsterTraits traits = MonsterTraits.None,
            bool foughtByHero = true)
        {
            ushort index = _creatures.Catalog.GetIndex(id);
            Vector2 at = this.Position(this.Hero.Entity) + new Vector2(tiles * 32f, 0f);
            ScaledMonsterStats stats = new MonsterScaling(_creatures.Spawning).Compute(0f, false, _creatures.Catalog.GetDefinition(index));
            Entity monster = MonsterFactory.Spawn(
                this.World.Simulation, _creatures.Catalog, index, at, in stats,
                _creatures.Spawning.MonsterLayer, _creatures.Spawning.TargetLayerMask, rankOverride: rank, traits: traits);
            this.Step(1);

            // It stands still and harmless to the owner, so only the test decides what happens to it.
            this.World.Simulation.Entities.SetComponent(
                monster,
                this.World.Simulation.Entities.GetComponent<AiBrainComponent>(monster) with { AggroRadius = 0f, MoveSpeed = 0f, PatrolRadius = 0f, State = AiState.Idle });
            this.World.Simulation.Entities.SetHealth(monster, new HealthComponent(maxHealth * health, maxHealth));
            this.World.Simulation.Entities.SetTransform(monster, new Transform2D(at));
            this.Spawned.Add(monster);
            if (foughtByHero)
            {
                this.Damage(Conn, monster, 10f);
            }

            return monster;
        }

        // What a blow records for taming, without the blow.
        public void Damage(ulong connection, Entity monster, float amount) =>
            this.World.Pets.NoteTameDamage(this.Player(connection), this.NetworkId(monster), amount);

        public void Attack(byte hotbarSlot = 0)
        {
            Vector2 aim = this.Position(this.Hero.Entity) + new Vector2(32f, 0f);
            this.World.EnqueueAttackInput(Conn, 0UL, aim, hotbarSlot).Should().Be(OpStatus.Ok);
            this.Step(1);
        }

        public void UseTreat()
        {
            this.Step(2 * TickRate);
            this.Attack();
        }

        public void EnterOther()
        {
            Vector2 at = this.Position(this.Hero.Entity) + new Vector2(40f, 0f);
            CharacterRecord other = _record with { Id = Guid.NewGuid(), AccountId = Guid.NewGuid(), Name = "Rival", PositionX = at.X, PositionY = at.Y };
            this.World.TryEnterWorld(Other, other).Status.Should().Be(OpStatus.Ok);
            this.Step(1);
        }

        public void MoveHero(Vector2 to) =>
            this.World.Simulation.Entities.SetTransform(this.Hero.Entity, new Transform2D(to));

        public void MoveHeroToDeepWater()
        {
            int originX = (int)(this.World.DefaultSpawnWorldPosition.X / 32f);
            int originY = (int)(this.World.DefaultSpawnWorldPosition.Y / 32f);
            for (int radius = 16; radius < 1600; radius += 8)
            {
                for (int step = 0; step < 64; step++)
                {
                    float angle = step / 64f * MathF.Tau;
                    int x = originX + (int)(MathF.Cos(angle) * radius);
                    int y = originY + (int)(MathF.Sin(angle) * radius);
                    if (this.World.Chunks.GetTileAtWorld(x, y).Biome == BiomeKind.DeepOcean)
                    {
                        this.MoveHero(new Vector2((x + 0.5f) * 32f, (y + 0.5f) * 32f));
                        return;
                    }
                }
            }

            throw new InvalidOperationException("no deep water found");
        }

        public CharacterRecord Relog()
        {
            this.World.TrySnapshotAndLeaveForTransfer(Conn, out CharacterRecord? saved, out _, out _).Should().BeTrue();
            _record = saved!;
            this.World.TryEnterWorld(Conn, _record).Status.Should().Be(OpStatus.Ok);
            this.Step(1);
            this.Hero.IsGodMode = true;
            return saved!;
        }
    }
}
