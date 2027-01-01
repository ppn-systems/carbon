// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Projectiles;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The order of a player's act: which checks refuse it, which rolls it makes and in what order, what it tells the client,
/// and what a skill's visual tier adds.
/// </summary>
public sealed class PlayerActOrderTests
{
    private const uint Horse = 440;

    [Fact]
    public void Swing_AtAMonster_RollsOnce_AndAtNothingRollsNot()
    {
        ActionHarness h = new();
        _ = h.Attack();
        h.Player.CombatRollNonce.Should().Be(0U);

        h.Tick += 1000;
        h.Hold(new ItemSlot(StarterGameCatalog.IronSword, 1, InstanceId: 9, Durability: 200f));
        _ = h.SpawnMonster(1000f);
        _ = h.Attack();

        h.Player.CombatRollNonce.Should().Be(1U);
    }

    [Fact]
    public void Shot_RollsOnce_AndTheArrowCarriesThatRoll()
    {
        ActionHarness h = new();
        ItemArchetype bow = h.Find(a => a.ProjectileSpeed > 0f && a.AttackManaCost <= 0f);
        h.Hold(new ItemSlot(bow.Id, 1, InstanceId: 9, Durability: bow.MaxDurability));
        h.Player.Stats = h.Player.Stats with { CritChance = 0.5f };
        h.Player.PendingAttackAim = new Vector2(100f, 0f);

        _ = h.Attack();

        h.Player.CombatRollNonce.Should().Be(1U);
        Arrows(h).Should().ContainSingle().Which.IsCritical.Should().Be(Predicted(h, 0.5f, h.Tick, 1U));
    }

    [Fact]
    public void Volley_RollsOncePerArrow_InTheOrderTheArrowsLeave()
    {
        SkillDefinition volley = SkillCatalog.Skills.All.ToArray().First(s => s.EffectKind == SkillEffectKind.ProjectileVolley);
        ActionHarness h = new();
        h.Ready(volley.Id);
        h.Player.Stats = h.Player.Stats with { CritChance = 0.5f, MaxMana = 1000f, MaxStamina = 1000f };
        h.Player.RefillVitals();
        h.Player.CombatRollNonce = 40U;
        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(volley.Id);

        _ = h.Attack();

        ProjectileState[] arrows = Arrows(h);
        int count = volley.EvaluateRank(1).ProjectileCount;
        arrows.Should().HaveCount(count).And.HaveCountGreaterThan(1);
        h.Player.CombatRollNonce.Should().Be(40U + (uint)count);
        arrows.Select(a => a.IsCritical).Should().Equal(Enumerable.Range(41, count).Select(n => Predicted(h, 0.5f, h.Tick, (uint)n)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Duel_SwingAndSkillAtAnOpponent_RollOnceEach(bool skill)
    {
        ActionHarness h = new();
        h.Ready(SkillCatalog.WhirlwindId);
        h.Hold(new ItemSlot(StarterGameCatalog.IronSword, 1, InstanceId: 9, Durability: 200f));
        Duel(h, fighting: true);
        h.Player.PendingAttackAbility = skill ? AbilityInputEncoding.EncodeSkill(SkillCatalog.WhirlwindId) : (byte)0;

        _ = h.Attack();

        h.Player.CombatRollNonce.Should().Be(1U);
    }

    [Fact]
    public void Attack_TellsOneHitAndTheWornWeaponOnce()
    {
        ActionHarness h = new();
        h.Hold(new ItemSlot(StarterGameCatalog.IronSword, 1, InstanceId: 9, Durability: 200f));
        _ = h.SpawnMonster(1000f);

        _ = h.Attack();

        Told(h).Should().Equal("SlotChanges:1", "CombatHits:1");
    }

    [Fact]
    public void Cast_OfASelfRestore_TellsTheCastAndThenTheHeal()
    {
        ActionHarness h = new();
        h.Ready(SkillCatalog.VitalSurgeId);
        h.Simulation.Entities.SetHealth(h.Player.Entity, new HealthComponent(10f, 100f));
        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(SkillCatalog.VitalSurgeId);

        _ = h.Attack();

        h.Outbound.Pending.SkillCasts.Should().ContainSingle();
        h.Outbound.Pending.CombatHits.Should().ContainSingle().Which.Hit.Damage.Should().BeLessThan(0f);
    }

    [Theory]
    [InlineData(1, 0f)]
    [InlineData(2, 0.10f)]
    [InlineData(3, 0.20f)]
    public void Cast_OfEachVisualTier_AddsItsCritChanceAndItsDamage(int tier, float bonus)
    {
        SkillDefinition whirlwind = Skill(SkillCatalog.WhirlwindId);
        byte rank = (byte)Enumerable.Range(1, 30).First(r => whirlwind.EvaluateRank((byte)r).VisualTier == tier);
        ActionHarness h = new();
        h.Ready(SkillCatalog.WhirlwindId);
        h.Player.Progression.SetSkillRank(SkillCatalog.WhirlwindId, rank);
        h.Player.Stats = h.Player.Stats with { CritChance = 0f, MaxMana = 10_000f, MaxStamina = 10_000f, AttackMultiplier = 2f };
        Entity mob = h.SpawnMonster(1_000_000f);
        float plain = -1f;

        for (int cast = 1; cast <= 60; cast++)
        {
            h.Tick += 1000;
            h.Player.RefillVitals();
            h.Simulation.Entities.SetHealth(mob, new HealthComponent(1_000_000f, 1_000_000f));
            h.Simulation.Entities.SetTransform(mob, new Transform2D(new Vector2(5f, 0f)));
            h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(SkillCatalog.WhirlwindId);
            _ = h.Attack();

            float taken = 1_000_000f - h.Simulation.Entities.GetHealth(mob).Current;
            bool critical = Predicted(h, bonus, h.Tick, (uint)cast);
            float expected = critical ? CombatRoll.ApplyCritical(plain, true, h.Player.Stats.CritDamage) : plain;
            if (cast == 1)
            {
                critical.Should().BeFalse("the first roll of this key is what the plain damage is read from");
                plain = taken;
                Weapon(h, whirlwind, rank).Should().BeApproximately(plain, 0.05f);
                continue;
            }

            taken.Should().BeApproximately(expected, 0.05f);
        }
    }

    [Fact]
    public void Cast_OfAnArcaneSpell_TakesTheLargerOfWeaponAndMana()
    {
        SkillDefinition spell = SkillCatalog.Skills.All.ToArray().First(s =>
            s.ScalingMode == SkillScalingMode.ArcaneSpell && s.EffectKind is SkillEffectKind.ArcStrike or SkillEffectKind.GroundNova);
        ActionHarness h = new();
        h.Ready(spell.Id);
        h.Player.Stats = h.Player.Stats with { CritChance = -1f, MaxMana = 1000f, DamageBonus = 0.5f, SpellPowerMultiplier = 3f };
        h.Player.RefillVitals();
        Entity mob = h.SpawnMonster(1_000_000f);
        h.Player.PendingAttackAim = new Vector2(5f, 0f);
        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(spell.Id);

        _ = h.Attack();

        float expected = (20f + (1000f * 0.22f)) * 1.5f * 3f * spell.EvaluateRank(1).DamageMultiplier;
        (1_000_000f - h.Simulation.Entities.GetHealth(mob).Current).Should().BeApproximately(expected, 0.05f);
    }

    [Fact]
    public void Scroll_ForARankOfThree_TakesFromTheHeldStackFirstAndThenTheLowest()
    {
        ActionHarness h = new();
        h.Player.Power = 50_000UL;
        h.Player.Progression.SetSkillRank(SkillCatalog.WhirlwindId, 1);
        uint scroll = h.Rules.ItemCatalog.ResolveId("scroll_whirlwind");
        h.Player.Inventory.SetSlot(5, new ItemSlot(scroll, 1));
        h.Player.Inventory.SetSlot(2, new ItemSlot(scroll, 5));
        h.Player.Inventory.SetSlot(7, new ItemSlot(scroll, 1));
        h.Player.Session = h.Player.Session with { SelectedHotbarSlot = 5 };
        h.Player.PendingAttackAbility = 5;

        _ = h.Attack();

        h.Player.Progression.GetSkillRank(SkillCatalog.WhirlwindId).Should().Be(2);
        h.Player.Inventory.GetSlot(5).IsEmpty.Should().BeTrue();
        h.Player.Inventory.GetSlot(2).Quantity.Should().Be(3);
        h.Player.Inventory.GetSlot(7).Quantity.Should().Be(1);
        h.Outbound.Pending.SlotChanges.Select(c => c.SlotIndex).Should().Equal(5, 2);
    }

    [Fact]
    public void Scroll_Refused_TakesNothingAndStartsNoSkillWait()
    {
        ActionHarness h = new();
        h.Player.Power = 1UL;
        h.Hold(new ItemSlot(h.Rules.ItemCatalog.ResolveId("scroll_whirlwind"), 1));

        _ = h.Attack();

        h.Player.Inventory.GetSlot(0).Quantity.Should().Be(1);
        h.IsCooldownReady(AbilityIds.ActionLock).Should().BeTrue();
        h.IsCooldownReady(AbilityIds.SkillBase + SkillCatalog.WhirlwindId).Should().BeTrue();
        h.IsCooldownReady(AbilityIds.Consumable).Should().BeFalse("the client started the wait of a dose when it sent");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BeforeTheCountdownEnds_NothingActs(bool skill)
    {
        ActionHarness h = new();
        h.Ready(SkillCatalog.WhirlwindId);
        Duel(h, fighting: false);
        float mana = h.Player.CurrentMana;
        h.Player.PendingAttackAbility = skill ? AbilityInputEncoding.EncodeSkill(SkillCatalog.WhirlwindId) : (byte)0;

        _ = h.Attack();

        h.Player.CurrentMana.Should().Be(mana);
        h.Player.CurrentStamina.Should().Be(h.Player.Stats.MaxStamina);
        h.IsCooldownReady(AbilityIds.Attack).Should().BeTrue();
        h.IsProtected.Should().BeTrue();
    }

    [Fact]
    public void WhileTheActionLockRuns_TheHotbarIsNotChanged()
    {
        ActionHarness h = new();
        h.StartCooldown(AbilityIds.ActionLock, 10U);
        h.Player.PendingAttackAbility = 1;

        _ = h.Attack();

        h.Player.Session.SelectedHotbarSlot.Should().Be(0);
        h.IsProtected.Should().BeTrue();
    }

    [Fact]
    public void Riding_TheHotbarChanges_AndAnotherItemLeavesTheSaddle()
    {
        ActionHarness h = new();
        h.Hold(new ItemSlot(Horse, 1, InstanceId: 3, Durability: 100f));
        h.Player.Inventory.SetSlot(1, new ItemSlot(StarterGameCatalog.IronSword, 1, InstanceId: 9, Durability: 200f));
        _ = h.SpawnMonster(1000f);

        _ = h.Attack();

        h.IsProtected.Should().BeTrue("nothing is attacked from the saddle");
        h.IsCooldownReady(AbilityIds.Attack).Should().BeTrue();

        h.Player.PendingAttackAbility = 1;
        _ = h.Attack();

        h.Player.Session.SelectedHotbarSlot.Should().Be(1);
        h.IsCooldownReady(AbilityIds.Attack).Should().BeFalse();
    }

    [Fact]
    public void Riding_CastsNothing()
    {
        ActionHarness h = new();
        h.Ready(SkillCatalog.WhirlwindId);
        h.Hold(new ItemSlot(Horse, 1, InstanceId: 3, Durability: 100f));
        float mana = h.Player.CurrentMana;
        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(SkillCatalog.WhirlwindId);

        _ = h.Attack();

        h.Player.CurrentMana.Should().Be(mana);
    }

    [Fact]
    public void InADuel_APotionInHandDoesNothing()
    {
        ActionHarness h = new();
        ItemArchetype potion = h.Find(a => a.Category == ItemCategory.Consumable && a.HealHealth > 0f);
        h.Hold(new ItemSlot(potion.Id, 2));
        h.Simulation.Entities.SetHealth(h.Player.Entity, new HealthComponent(10f, 100f));
        Duel(h, fighting: true);

        _ = h.Attack();

        h.Player.Inventory.GetSlot(0).Quantity.Should().Be(2);
        h.IsCooldownReady(AbilityIds.Consumable).Should().BeTrue();
        h.IsProtected.Should().BeTrue();
    }

    [Fact]
    public void InATown_OnlyAFireworkOrAScrollGetsThrough()
    {
        ActionHarness h = new();
        h.Hold(new ItemSlot(StarterGameCatalog.IronSword, 1, InstanceId: 9, Durability: 200f));
        _ = h.SpawnMonster(1000f);
        h.Player.PendingAttackInTown = true;

        _ = h.Attack();

        h.IsCooldownReady(AbilityIds.Attack).Should().BeTrue();
        h.IsProtected.Should().BeTrue();

        h.Hold(new ItemSlot(h.Find(a => a.Firework > 0).Id, 2));
        _ = h.Attack();

        h.Player.Inventory.GetSlot(0).Quantity.Should().Be(1);
        h.IsCooldownReady(AbilityIds.Firework).Should().BeFalse();

        h.Player.Power = 1_000_000_000UL;
        h.Hold(new ItemSlot(h.Find(a => a.UnlocksSkillId == SkillCatalog.WhirlwindId).Id, 2));
        _ = h.Attack();

        h.Player.Progression.GetSkillRank(SkillCatalog.WhirlwindId).Should().Be(1);
        h.Player.Inventory.GetSlot(0).Quantity.Should().Be(1);
    }

    [Fact]
    public void Potion_WhileItsWaitRuns_IsKeptAndNothingElseHappens()
    {
        ActionHarness h = new();
        ItemArchetype potion = h.Find(a => a.Category == ItemCategory.Consumable && a.HealHealth > 0f);
        h.Hold(new ItemSlot(potion.Id, 2));
        h.Simulation.Entities.SetHealth(h.Player.Entity, new HealthComponent(10f, 100f));
        h.StartCooldown(AbilityIds.Consumable, 5U);

        _ = h.Attack();

        h.Player.Inventory.GetSlot(0).Quantity.Should().Be(2);
        h.Simulation.Entities.GetHealth(h.Player.Entity).Current.Should().Be(10f);
        h.IsCooldownReady(AbilityIds.Attack).Should().BeTrue();
        h.IsProtected.Should().BeTrue();
    }

    [Fact]
    public void Stunned_TheInputIsDropped()
    {
        ActionHarness h = new();
        _ = h.SpawnMonster(1000f);
        h.Stun();

        h.Attack().Should().BeFalse();

        h.IsCooldownReady(AbilityIds.Attack).Should().BeTrue();
    }

    [Fact]
    public void Cast_WithoutStamina_KeepsTheMana()
    {
        ActionHarness h = new();
        h.Ready(SkillCatalog.WhirlwindId);
        h.Player.CurrentStamina = 0f;
        float mana = h.Player.CurrentMana;
        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(SkillCatalog.WhirlwindId);

        _ = h.Attack();

        h.Player.CurrentMana.Should().Be(mana);
        h.IsCooldownReady(AbilityIds.ActionLock).Should().BeTrue();
    }

    [Theory]
    [InlineData(0f, 0f, 0U)]
    [InlineData(100f, 0f, 1U)]
    public void Shot_AsksForTheManaBeforeItAsksForTheStamina(float mana, float stamina, uint refusals)
    {
        ItemArchetype staff = new ActionHarness().Find(a => a.ProjectileSpeed > 0f && a.AttackManaCost > 0f);
        ActionHarness h = new(itemSwingCosts: new Dictionary<string, float> { [staff.Code] = StaminaTestConfig.RangedCost });
        h.Hold(new ItemSlot(staff.Id, 1, Durability: staff.MaxDurability));
        h.Player.CurrentMana = mana;
        h.Player.CurrentStamina = stamina;

        _ = h.Attack();

        h.Player.StaminaRefusals.Should().Be(refusals);
    }

    [Fact]
    public void Swings_CarryTheShareOfATickToTheNextOne()
    {
        ActionHarness h = new();
        // Half a second at 30 Hz, twice as fast: seven and a half ticks.
        h.Player.Stats = h.Player.Stats with { AttackSpeedMultiplier = 2f };
        List<uint> waits = [];

        for (int swing = 0; swing < 4; swing++)
        {
            h.Tick += 1000;
            _ = h.Attack();
            waits.Add(h.RemainingTicks(AbilityIds.Attack));
        }

        waits.Should().Equal(7U, 8U, 7U, 8U);
    }

    [Fact]
    public void Kit_ThatPlacesNothing_StillStartsTheWait()
    {
        ActionHarness h = new();
        ItemArchetype kit = h.Find(a => a.Category == ItemCategory.Placeable);
        h.Hold(new ItemSlot(kit.Id, 1));
        h.Player.PendingAttackAim = new Vector2(10_000f, 0f);

        _ = h.Attack();

        h.IsCooldownReady(AbilityIds.Attack).Should().BeFalse();
        h.Player.Inventory.GetSlot(0).Quantity.Should().Be(1);
        h.Outbound.Pending.PlayerActs.Should().BeEmpty();
        h.IsProtected.Should().BeFalse();
    }

    [Fact]
    public void Duel_Volley_EveryArrowBelongsToTheDuel()
    {
        SkillDefinition volley = SkillCatalog.Skills.All.ToArray().First(s => s.EffectKind == SkillEffectKind.ProjectileVolley);
        ActionHarness h = new();
        h.Ready(volley.Id);
        Duel(h, fighting: true);
        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(volley.Id);

        _ = h.Attack();

        Arrows(h).Should().NotBeEmpty().And.OnlyContain(a => a.BoutId == 1U);
    }

    [Fact]
    public void Duel_AreaSkill_PutsItsProcOnTheOpponentAndNotOnAMonsterBesideThem()
    {
        SkillDefinition burst = Skill(TestSkillIds.FlameBurstId);
        ActionHarness h = new();
        h.Ready(burst.Id);
        h.Player.Stats = h.Player.Stats with { MaxMana = 10_000f, MaxStamina = 10_000f };
        Entity mob = h.SpawnMonster(1_000_000f);
        PlayerState opponent = Duel(h, fighting: true);
        h.Simulation.Entities.SetTransform(mob, new Transform2D(new Vector2(22f, 0f)));

        for (int cast = 0; cast < 20 && Effects(h, opponent.Entity) == 0; cast++)
        {
            h.Tick += 1000;
            h.Player.RefillVitals();
            h.Simulation.Entities.SetHealth(opponent.Entity, new HealthComponent(1_000_000f, 1_000_000f));
            h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(burst.Id);
            _ = h.Attack();
        }

        Effects(h, opponent.Entity).Should().BeGreaterThan(0);
        Effects(h, mob).Should().Be(0);
        h.Simulation.Entities.GetHealth(mob).Current.Should().Be(1_000_000f);
    }

    private static int Effects(ActionHarness h, Entity entity) =>
        h.Simulation.Entities.GetAttachmentStore<StatusEffectBuffer>().TryGet(entity, out StatusEffectBuffer? buffer) ? buffer.Count : 0;

    private static SkillDefinition Skill(ushort id)
    {
        SkillCatalog.Skills.TryGet(id, out SkillDefinition? skill).Should().BeTrue();
        return skill!;
    }

    // What a weapon skill hits for with the held item: the engine's strike, the attack multiplier and the rank.
    private static float Weapon(ActionHarness h, SkillDefinition skill, byte rank)
    {
        ItemSlot held = h.Player.Inventory.GetSlot(0);
        float weapon = Carbon.Items.Catalog.Tools.ToolUsagePolicy.EvaluateCombatStrike(h.Rules, in held, h.Player.Stats.DamageBonus).Damage;
        return weapon * h.Player.Stats.AttackMultiplier * skill.EvaluateRank(rank).DamageMultiplier;
    }

    private static bool Predicted(ActionHarness h, float chance, ulong tick, uint nonce) =>
        CombatRoll.Roll(chance, TestGameplayEntropy.Create(1UL).KeyAt(tick), CombatRoll.CriticalDomain, tick, h.Player.Session.PlayerNetworkId, nonce);

    private static ProjectileState[] Arrows(ActionHarness h)
    {
        List<ProjectileState> arrows = [];
        for (ulong id = 1UL; arrows.Count < h.Projectiles.Count && id < 2_000_000UL; id++)
        {
            if (h.Projectiles.TryGet(id, out ProjectileState arrow))
            {
                arrows.Add(arrow);
            }
        }

        return [.. arrows];
    }

    private static List<string> Told(ActionHarness h)
    {
        List<string> told = [];
        foreach ((string name, int count) in new[]
        {
            ("SlotChanges", h.Outbound.Pending.SlotChanges.Count),
            ("DurabilityAlerts", h.Outbound.Pending.DurabilityAlerts.Count),
            ("CombatHits", h.Outbound.Pending.CombatHits.Count),
            ("SkillCasts", h.Outbound.Pending.SkillCasts.Count),
        })
        {
            if (count > 0)
            {
                told.Add($"{name}:{count}");
            }
        }

        return told;
    }

    // A second player as the other side, both of them past or before the countdown.
    private static PlayerState Duel(ActionHarness h, bool fighting)
    {
        PlayerState opponent = h.Join(new Vector2(20f, 0f));
        opponent.Bout = new Fighter(opponent, h.Player, fighting);
        h.Player.Bout = new Fighter(h.Player, opponent, fighting);
        h.Player.PendingAttackAim = new Vector2(20f, 0f);
        return opponent;
    }

    private sealed class Fighter(PlayerState state, PlayerState opponent, bool fighting) : BoutFighter(state)
    {
        public override bool IsFighting => fighting;

        public override bool IsImmobile => !fighting;

        public override uint BoutId => 1U;

        public override int OpponentCount => 1;

        public override PlayerState OpponentAt(int index) => opponent;

        public override CharacterRecord ApplyHeld(CharacterRecord record, StatusSaveCodec savedStatuses) => record;
    }
}
