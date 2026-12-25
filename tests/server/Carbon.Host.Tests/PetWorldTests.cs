// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures;
using Carbon.Creatures.Pets;
using Carbon.Items.Definitions;
using Carbon.Items.Containers;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Pets through a real world (ADR-104): taming, the fight, growth, hiding, knock out and the saved stable.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class PetWorldTests
{
    private const ulong Conn = PetWorldFixture.Conn;
    private const ulong Other = PetWorldFixture.Other;
    private const int TickRate = PetWorldFixture.TickRate;

    [Fact]
    public void Treat_OnAWeakenedBeast_TamesItWithoutLootOrPower()
    {
        PetWorldFixture f = new(tameChance: "1");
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
        PetWorldFixture f = new();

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
        PetWorldFixture f = new(tameChance: "1");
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
        PetWorldFixture f = new(tameChance: "0.000001", tameChancePerMiss: "0");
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
        PetWorldFixture f = new();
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
        PetWorldFixture f = new();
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
        PetWorldFixture f = new();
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
        PetWorldFixture f = new();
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
        PetWorldFixture f = new();
        PetRecord pet = f.GivePet();
        WorldProbe.SetPet(pet, fullness: 0f);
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
        PetWorldFixture f = new();
        _ = f.GivePet();
        f.World.TryDropInventoryItem(Conn, 0, 0).Should().Be(OpStatus.Ok);

        f.Step(3 * TickRate);

        f.Treats.Should().Be(0);
        f.World.GroundLoot.Count.Should().Be(1);
    }

    [Fact]
    public void SummonedBeast_CannotBeTamed()
    {
        PetWorldFixture f = new(tameChance: "1");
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
        PetWorldFixture f = new(tameChance: "1");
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
        PetWorldFixture f = new(tameChance: "1");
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
        PetWorldFixture f = new();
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
        PetWorldFixture f = new();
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
        PetWorldFixture f = new(tameChance: "1");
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
        PetWorldFixture f = new();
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
        PetWorldFixture f = new();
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
        PetWorldFixture f = new();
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
        PetWorldFixture f = new(generator: "tower");
        _ = f.GivePet();
        f.Step(2);

        f.Hero.Companion.Presence.Should().Be(PetPresence.Hidden);
        f.Hero.Companion.Spawned.Should().BeNull();
    }

    [Fact]
    public void KnockedOutPet_ReturnsAfterThreeMinutes_AlsoOverARelog()
    {
        PetWorldFixture f = new();
        PetRecord pet = f.GivePet();
        WorldProbe.SetPet(pet, health: 0.01f);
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
        PetWorldFixture f = new();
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
        PetWorldFixture f = new();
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
}
