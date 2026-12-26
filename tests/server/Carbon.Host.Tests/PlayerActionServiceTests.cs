// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World;
using Carbon.Application.World.Hosting;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System;
using Carbon.Contracts.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Props;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Stamina;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Cooldowns;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Data.Registry;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Building;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using Carbon.Survival.Config;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Maps.Props.Growth;
using Carbon.Progression.Skills;
using Carbon.Progression.Config;

namespace Carbon.Host.Tests;

public sealed class PlayerActionServiceTests
{
    private const uint MonsterLayer = 2U;

    [Fact]
    public void Attack_HealingConsumableWhileHurt_HealsUsesOneAndStartsTheConsumableCooldown()
    {
        Harness h = new();
        ItemArchetype potion = h.Find(a => a.Category == ItemCategory.Consumable && a.HealHealth > 0f);
        h.Hold(new ItemSlot(potion.Id, 2));
        h.Simulation.Entities.SetHealth(h.Player.Entity, new HealthComponent(10f, 100f));

        h.Actions.Attack(h.Player);

        h.Host.ProtectionEnds.Should().Be(0, "drinking a potion keeps the protection");
        h.Simulation.Entities.GetHealth(h.Player.Entity).Current.Should().BeGreaterThan(10f);
        h.Player.Inventory.GetSlot(0).Quantity.Should().Be(1);
        h.IsCooldownReady(PlayerActionService.ConsumableAbilityId).Should().BeFalse();
        h.Outbound.Pending.SlotChanges.Should().ContainSingle();
        h.Host.Wakes.Should().Be(0, "using a consumable does not stand a resting player up");
    }

    [Fact]
    public void Attack_FullHealthAndResourcesWithAConsumable_DoesNotUseIt()
    {
        Harness h = new();
        ItemArchetype potion = h.Find(a => a.Category == ItemCategory.Consumable && a.HealHealth > 0f && a.RestoreMana <= 0f && a.RestoreStamina <= 0f);
        h.Hold(new ItemSlot(potion.Id, 2));

        h.Actions.Attack(h.Player);

        h.Player.Inventory.GetSlot(0).Quantity.Should().Be(2);
        h.IsCooldownReady(PlayerActionService.ConsumableAbilityId).Should().BeFalse("the client started the wait when it sent");
    }

    [Theory]
    [InlineData("reset")]
    [InlineData("recall")]
    [InlineData("treat")]
    [InlineData("scroll")]
    public void Attack_RefusedUseOfAConsumable_KeepsItAndStartsTheWait(string use)
    {
        Harness h = new();
        uint itemId = use switch
        {
            "reset" => h.Find(a => a.Category == ItemCategory.Consumable && a.ResetsAttributes).Id,
            "recall" => h.Find(a => a.Category == ItemCategory.Consumable && a.TriggersHomeRecall).Id,
            "treat" => h.Rules.ItemCatalog.ResolveId("taming_bait"),
            _ => h.Rules.ItemCatalog.ResolveId("scroll_whirlwind"),
        };
        h.Player.Power = 10_000UL;
        h.Player.Progression.SetSkillRank(SkillCatalog.WhirlwindId, byte.MaxValue);
        h.Hold(new ItemSlot(itemId, 1));

        h.Actions.Attack(h.Player);

        h.Player.Inventory.GetSlot(0).Quantity.Should().Be(1);
        h.IsCooldownReady(PlayerActionService.ConsumableAbilityId).Should().BeFalse();
    }

    // The client starts the wait of a dose when it sends, so a refused horn starts it too.
    [Fact]
    public void Attack_WarHornThatIsRefused_StaysInTheBagAndStartsTheConsumableWait()
    {
        Harness h = new();
        h.Hold(new ItemSlot(h.Rules.ItemCatalog.ResolveId("war_horn"), 1));

        h.Actions.Attack(h.Player);

        h.Player.Inventory.GetSlot(0).Quantity.Should().Be(1);
        h.IsCooldownReady(PlayerActionService.ConsumableAbilityId).Should().BeFalse();
    }

    [Fact]
    public void Attack_SkillScroll_UnlocksOnceAutoEquipsAndRefusesDuplicateReuse()
    {
        Harness h = new();
        h.Player.Power = 10_000UL;
        uint scrollId = h.Rules.ItemCatalog.ResolveId("scroll_whirlwind");
        h.Hold(new ItemSlot(scrollId, 2));
        h.Player.PendingAttackAbility = 0;

        h.Actions.Attack(h.Player);

        h.Player.Progression.GetSkillRank(SkillCatalog.WhirlwindId).Should().Be(1);
        h.Player.Progression.GetEquippedSkill(0).Should().Be(SkillCatalog.WhirlwindId);
        h.Player.Inventory.GetSlot(0).Quantity.Should().Be(1, "consuming one scroll unlocks the skill once");

        // Advance cooldown past consumable delay and attempt to use the second scroll copy -> must refuse and keep stack = 1!
        for (int i = 0; i < 60; i++)
        {
            h.Tick += 1;
        }

        h.Player.PendingAttackAbility = 0;
        h.Actions.Attack(h.Player);

        h.Player.Inventory.GetSlot(0).Quantity.Should().Be(1, "an already-unlocked skill scroll cannot be reused or wasted");
    }

    // Whirlwind: rank 1 asks 2,000 Power and 1 scroll, rank 2 asks 50,000 and 3.
    [Theory]
    [InlineData(0, 2_000UL, 1, false, 1, 0, 1, 0)]
    [InlineData(0, 1_999UL, 1, false, 1, 0, 0, 1)]
    [InlineData(0, 1UL, 1, true, 1, 0, 1, 1)]
    [InlineData(0, 2_000UL, 1, false, 2, 0, 0, 1)]
    [InlineData(1, 50_000UL, 2, false, 1, 0, 1, 2)]
    [InlineData(1, 50_000UL, 3, false, 1, 0, 2, 0)]
    [InlineData(1, 49_999UL, 3, false, 1, 0, 1, 3)]
    [InlineData(7, 800_000_000_000UL, 100, false, 1, 0, 7, 100)]
    [InlineData(7, 1UL, 1, true, 1, 0, 7, 1)]
    [InlineData(0, 2_000UL, 1, false, 1, 1, 0, 1)]
    [InlineData(0, 2_000UL, 1, false, 1, 4, 1, 0)]
    public void Attack_SkillScroll_ForTheNextRank_AnswersAsTheTable(
        int rank, ulong power, int held, bool creative, int race, int training, int rankAfter, int scrollsAfter)
    {
        Harness h = new();
        h.Player.Power = power;
        CharacterRecord record = h.Player.SourceCharacter;
        h.Player.SourceCharacter = record with
        {
            Look = new CharacterLook((ushort)race, 0, []),
            Flags = creative ? record.Flags | CharacterTraits.CreativeMode : record.Flags,
        };
        if (rank > 0)
        {
            h.Player.Progression.SetSkillRank(SkillCatalog.WhirlwindId, (byte)rank);
        }

        if (training != 0)
        {
            h.Player.Progression.SetTraining((ushort)training, 1, 5_000L);
        }

        h.Hold(new ItemSlot(h.Rules.ItemCatalog.ResolveId("scroll_whirlwind"), held));
        h.Player.PendingAttackAbility = 0;

        h.Actions.Attack(h.Player);

        h.Player.Progression.GetSkillRank(SkillCatalog.WhirlwindId).Should().Be((byte)rankAfter);
        ItemSlot slot = h.Player.Inventory.GetSlot(0);
        (slot.IsEmpty ? 0 : slot.Quantity).Should().Be(scrollsAfter);
    }

    [Fact]
    public void UseSkill_PercentageCostAndStaminaRestore_ScaleWithMaxPools()
    {
        Harness h = new();
        h.Player.Progression.SetSkillRank(SkillCatalog.VitalSurgeId, 1);
        _ = h.Player.Progression.TryAutoAssignSkill(SkillCatalog.VitalSurgeId);
        h.Host.RecomputeDerivedStats(h.Player);
        h.Player.RestoreMana(999f);
        h.Player.CurrentStamina = 10f;
        float maxMana = h.Player.Stats.MaxMana;
        float maxSta = h.Player.Stats.MaxStamina;
        SkillCatalog.Skills.TryGet(SkillCatalog.VitalSurgeId, out SkillDefinition? vitalDef).Should().BeTrue();
        SkillSpec spec = vitalDef!.EvaluateRank(1);
        float expectedMpCost = spec.ComputeManaCost(maxMana);

        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(SkillCatalog.VitalSurgeId);
        h.Actions.Attack(h.Player);

        h.Player.CurrentMana.Should().BeApproximately(maxMana - expectedMpCost, 0.5f);
        h.Player.CurrentStamina.Should().BeGreaterThan(10f + (maxSta * 0.25f));
        h.Host.ProtectionEnds.Should().Be(1, "a cast gives up the protection");
    }

    [Fact]
    public void UseSkill_PressThatCastsNothing_KeepsTheProtection()
    {
        Harness h = new();
        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(SkillCatalog.VitalSurgeId);
        h.Actions.Attack(h.Player); // not learned

        h.Player.Progression.SetSkillRank(SkillCatalog.VitalSurgeId, 1);
        _ = h.Player.Progression.TryAutoAssignSkill(SkillCatalog.VitalSurgeId);
        h.Host.RecomputeDerivedStats(h.Player);
        h.Player.CurrentMana = 0f;
        h.Actions.Attack(h.Player); // no mana

        h.Host.ProtectionEnds.Should().Be(0);
    }

    [Fact]
    public void UseSkill_StartsPerSkillCastLock_BlockingSkillChainingAndNormalAttacks()
    {
        Harness h = new();
        h.Player.Progression.SetSkillRank(TestSkillIds.ShadowDashId, 1);
        h.Player.Progression.SetSkillRank(TestSkillIds.ThunderstrikeId, 1);
        _ = h.Player.Progression.TryAutoAssignSkill(TestSkillIds.ShadowDashId);
        _ = h.Player.Progression.TryAutoAssignSkill(TestSkillIds.ThunderstrikeId);
        h.Host.RecomputeDerivedStats(h.Player);
        h.Player.RestoreMana(999f);
        h.Player.RestoreStamina(999f);
        h.Hold(new ItemSlot(h.Find(i => i.BaseDamage > 0f && i.ProjectileSpeed <= 0f).Id, 1));
        Entity mob = h.SpawnMonster(health: 500f);
        h.Simulation.Entities.SetTransform(mob, new Transform2D(new Vector2(20f, 0f)));

        SkillCatalog.Skills.TryGet(TestSkillIds.ThunderstrikeId, out SkillDefinition? thunderDef).Should().BeTrue();
        SkillCatalog.Skills.TryGet(TestSkillIds.ShadowDashId, out SkillDefinition? dashDef).Should().BeTrue();
        uint thunderLockTicks = (uint)MathF.Ceiling(thunderDef!.CastLockSeconds * 30f);
        uint dashLockTicks = (uint)MathF.Ceiling(dashDef!.CastLockSeconds * 30f);

        // Heavy skill (Thunderstrike, 1.00s cast lock = 30 ticks at 30 Hz) locks skill chaining and normal attacks.
        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(TestSkillIds.ThunderstrikeId);
        h.Actions.Attack(h.Player);
        float manaAfterThunder = h.Player.CurrentMana;

        h.IsCooldownReady(PlayerActionService.ActionLockAbilityId).Should().BeFalse();

        // Advance 5 ticks (~0.17s) inside lock: ShadowDash must be blocked, and normal attack must be blocked.
        h.Tick += 5;
        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(TestSkillIds.ShadowDashId);
        h.Actions.Attack(h.Player);
        h.Player.CurrentMana.Should().Be(manaAfterThunder, "chaining a second skill during cast lock must be rejected");
        h.IsCooldownReady(PlayerActionService.SkillAbilityIdBase + TestSkillIds.ShadowDashId).Should().BeTrue();

        h.Player.PendingAttackAbility = 0;
        h.Actions.Attack(h.Player);
        h.Simulation.Entities.GetHealth(mob).Current.Should().Be(500f, "basic attacks must be locked while skill cast lock is active");

        // Advance past Thunderstrike's cast lock: normal attack and ShadowDash unlock cleanly.
        h.Tick += thunderLockTicks - 4;
        h.IsCooldownReady(PlayerActionService.ActionLockAbilityId).Should().BeTrue();

        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(TestSkillIds.ShadowDashId);
        h.Actions.Attack(h.Player);
        h.Player.CurrentMana.Should().BeLessThan(manaAfterThunder, "second skill succeeds once cast lock expires");
        h.IsCooldownReady(PlayerActionService.ActionLockAbilityId).Should().BeFalse("ShadowDash starts its shorter 0.45s cast lock");

        // Advance past ShadowDash's shorter lock -> normal attack works again.
        h.Tick += dashLockTicks + 1;
        h.Simulation.Entities.SetTransform(mob, new Transform2D(h.Simulation.Entities.GetTransform(h.Player.Entity).Position + new Vector2(18f, 0f)));
        h.Player.PendingAttackAim = h.Simulation.Entities.GetTransform(mob).Position;
        h.Player.PendingAttackAbility = 0;
        h.Actions.Attack(h.Player);
        h.Simulation.Entities.GetHealth(mob).Current.Should().BeLessThan(500f, "normal attack works again once cast lock expires");
    }

    [Fact]
    public void Attack_RangedWeapon_LaunchesAProjectileAndStartsTheAttackCooldown()
    {
        Harness h = new();
        ItemArchetype bow = h.Find(a => a.ProjectileSpeed > 0f && a.AttackManaCost <= 0f);
        h.Hold(new ItemSlot(bow.Id, 1, Durability: bow.MaxDurability));
        h.Player.PendingAttackAim = new Vector2(100f, 0f);

        h.Actions.Attack(h.Player);

        h.Projectiles.Count.Should().Be(1);
        h.IsCooldownReady(PlayerActionService.AttackAbilityId).Should().BeFalse();
        h.Host.Wakes.Should().Be(1);
        h.Host.ProtectionEnds.Should().Be(1, "a shot gives up the protection");
    }

    [Fact]
    public void Attack_ManaWeaponWithoutEnoughMana_DoesNotFire()
    {
        Harness h = new();
        ItemArchetype staff = h.Find(a => a.ProjectileSpeed > 0f && a.AttackManaCost > 0f);
        h.Hold(new ItemSlot(staff.Id, 1, Durability: staff.MaxDurability));
        h.Player.CurrentMana = 0f;

        h.Actions.Attack(h.Player);

        h.Projectiles.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(0f, 100f)]
    [InlineData(100f, 0f)]
    public void Attack_StaffShotTheCasterCannotPayFor_TakesNeitherPoolAndStartsNoCooldown(float mana, float stamina)
    {
        ItemArchetype staff = new Harness().Find(a => a.ProjectileSpeed > 0f && a.AttackManaCost > 0f);
        // A spell swing is free in the test config, so this staff is given a cost of its own.
        Harness h = new(itemSwingCosts: new Dictionary<string, float> { [staff.Code] = StaminaTestConfig.RangedCost });
        h.Hold(new ItemSlot(staff.Id, 1, Durability: staff.MaxDurability));
        h.Player.CurrentMana = mana;
        h.Player.CurrentStamina = stamina;

        h.Actions.Attack(h.Player);

        h.Projectiles.Count.Should().Be(0);
        h.Player.CurrentMana.Should().Be(mana);
        h.Player.CurrentStamina.Should().Be(stamina);
        h.IsCooldownReady(PlayerActionService.AttackAbilityId).Should().BeTrue();
    }

    [Fact]
    public void Attack_MeleeSwingAtAMonsterInFront_DamagesIt()
    {
        Harness h = new();
        Entity mob = h.Simulation.SpawnNetworkEntity(500UL, new Vector2(5f, 0f), 8f);
        h.Simulation.Entities.SetCollider(mob, new Collider2D(ColliderKind.Circle, 8f, false, MonsterLayer, 0U));
        h.Simulation.Entities.SetHealth(mob, new HealthComponent(1000f, 1000f));
        h.Player.PendingAttackAim = new Vector2(50f, 0f);

        h.Actions.Attack(h.Player);

        h.Simulation.Entities.GetHealth(mob).Current.Should().BeLessThan(1000f);
    }

    [Fact]
    public void Attack_MeleeWithTwoStormscalePieces_HitsTwoPercentHarder()
    {
        float plain = MeleeDamage();
        float stormscale = MeleeDamage("stormscale_circlet", "stormscale_mantle");

        stormscale.Should().BeApproximately(plain * 1.02f, 1e-2f);

        static float MeleeDamage(params string[] armor)
        {
            Harness h = new();
            h.Hold(new ItemSlot(h.Rules.ItemCatalog.ResolveId("iron_sword"), 1, Durability: 200f));
            for (int i = 0; i < armor.Length; i++)
            {
                h.Player.Inventory.SetSlot(PlayerInventoryLayout.HeadSlot + i, new ItemSlot(h.Rules.ItemCatalog.ResolveId(armor[i]), 1, Durability: 100f));
            }

            h.Host.RecomputeDerivedStats(h.Player);
            Entity mob = h.SpawnMonster(100_000f);

            h.Actions.Attack(h.Player);

            return 100_000f - h.Simulation.Entities.GetHealth(mob).Current;
        }
    }

    [Fact]
    public void Attack_WhileTheAttackCooldownRuns_WakesButDoesNotStrike()
    {
        Harness h = new();
        h.StartCooldown(PlayerActionService.AttackAbilityId, 100U);
        ItemArchetype bow = h.Find(a => a.ProjectileSpeed > 0f && a.AttackManaCost <= 0f);
        h.Hold(new ItemSlot(bow.Id, 1, Durability: bow.MaxDurability));

        h.Actions.Attack(h.Player);

        h.Host.Wakes.Should().Be(1);
        h.Projectiles.Count.Should().Be(0);
    }

    [Fact]
    public void WearActiveTool_DurableItem_LowersDurabilityAndMarksTheInventoryDirty()
    {
        Harness h = new();
        ItemArchetype tool = h.Find(a => a.MaxDurability > 10f);
        ItemSlot held = new(tool.Id, 1, Durability: tool.MaxDurability);
        h.Hold(held);

        h.Wear.WearActiveTool(h.Player, in held, 2f, out ItemSlot worn).Should().BeTrue();

        worn.Durability.Should().Be(tool.MaxDurability - 2f);
        h.Player.Inventory.GetSlot(0).Should().Be(worn);
        h.Host.InventoryDirtyMarks.Should().Be(1);
        h.Wear.WearActiveTool(h.Player, ItemSlot.Empty, 2f, out _).Should().BeFalse();
    }

    [Fact]
    public void WearArmor_ChestplateAtOneDurabilityTakesAHit_IsDestroyedAndStatsLoseItsDefense()
    {
        Harness h = new();
        uint chest = h.Rules.ItemCatalog.ResolveId("iron_chestplate");
        h.Player.Inventory.SetSlot(PlayerInventoryLayout.ChestSlot, new ItemSlot(chest, 1, InstanceId: 5, Durability: 0.4f));
        h.Host.RecomputeDerivedStats(h.Player);
        float defenseWithArmor = h.Player.Stats.Defense;

        h.Wear.WearArmor(h.Player, 0.5f);

        h.Player.Inventory.GetSlot(PlayerInventoryLayout.ChestSlot).IsEmpty.Should().BeTrue("ADR-035: armor worn to 0 is destroyed, not left worn out");
        h.Player.Stats.Defense.Should().BeLessThan(defenseWithArmor, "the broken chestplate no longer adds its defense");
        h.Player.IsStatsDirty.Should().BeTrue("the owner must receive the recomputed stats");
        h.Host.EquipmentBroadcasts.Should().Be(1, "nearby players stop seeing the chestplate");
        h.Host.InventoryDirtyMarks.Should().Be(1, "the empty slot is saved");
        h.Outbound.Pending.SlotChanges.Should().ContainSingle().Which.Should().Be(
            new OutboundSlotChange(h.Player.Session.ConnectionId, PlayerInventoryLayout.ChestSlot, ItemSlot.Empty));
        h.Outbound.Pending.DurabilityAlerts.Should().ContainSingle().Which.Should().Be(
            new OutboundDurabilityAlert(h.Player.Session.ConnectionId, DurabilityAlertKind.Broke, chest, 0));
    }

    [Fact]
    public void WearArmor_HealthyPiece_OnlyWearsItWithoutAnAlert()
    {
        Harness h = new();
        uint chest = h.Rules.ItemCatalog.ResolveId("iron_chestplate");
        h.Player.Inventory.SetSlot(PlayerInventoryLayout.ChestSlot, new ItemSlot(chest, 1, InstanceId: 5, Durability: 200f));

        h.Wear.WearArmor(h.Player, 0.5f);

        h.Player.Inventory.GetSlot(PlayerInventoryLayout.ChestSlot).Durability.Should().Be(199.5f);
        h.Outbound.Pending.DurabilityAlerts.Should().BeEmpty();
        h.Host.EquipmentBroadcasts.Should().Be(0);
    }

    [Fact]
    public void Attack_MeleeWeaponOnItsLastHit_HitsThenIsDestroyedAndTheOwnerGetsTheEmptySlotAndABreak()
    {
        Harness h = new();
        Entity mob = h.SpawnMonster(1000f);
        h.Hold(new ItemSlot(StarterGameCatalog.IronSword, 1, InstanceId: 9, Durability: 0.005f));

        h.Actions.Attack(h.Player);

        h.Simulation.Entities.GetHealth(mob).Current.Should().BeLessThan(1000f, "the last hit still lands");
        h.Player.Inventory.GetSlot(0).IsEmpty.Should().BeTrue("one combat strike wear step empties the last-hit sword");
        h.Outbound.Pending.SlotChanges.Should().ContainSingle().Which.Should().Be(new OutboundSlotChange(h.Player.Session.ConnectionId, 0, ItemSlot.Empty));
        h.Outbound.Pending.DurabilityAlerts.Should().ContainSingle().Which.Should().Be(
            new OutboundDurabilityAlert(h.Player.Session.ConnectionId, DurabilityAlertKind.Broke, StarterGameCatalog.IronSword, 0));
        h.Host.StatRecomputes.Should().Be(1, "the held weapon fed the derived stats");
        h.Host.EquipmentBroadcasts.Should().Be(1);
    }

    [Fact]
    public void Attack_BowOnItsLastShot_FiresThenIsDestroyed()
    {
        Harness h = new();
        ItemArchetype bow = h.Find(a => a.ProjectileSpeed > 0f && a.AttackManaCost <= 0f);
        h.Hold(new ItemSlot(bow.Id, 1, InstanceId: 9, Durability: 0.005f));
        h.Player.PendingAttackAim = new Vector2(100f, 0f);

        h.Actions.Attack(h.Player);

        h.Projectiles.Count.Should().Be(1, "the last shot still flies");
        h.Player.Inventory.GetSlot(0).IsEmpty.Should().BeTrue();
        h.Outbound.Pending.DurabilityAlerts.Should().ContainSingle().Which.Kind.Should().Be(DurabilityAlertKind.Broke);
    }

    [Fact]
    public void WearActiveTool_EnhancedSwordAtOne_BreaksLikeAnyOtherAndReportsItsLevel()
    {
        Harness h = new();
        ItemSlot held = new(StarterGameCatalog.IronSword, 1, InstanceId: 9, Durability: 1f, UpgradeLevel: 10);
        h.Hold(held);

        h.Wear.WearActiveTool(h.Player, in held, 1.5f, out ItemSlot after).Should().BeTrue();

        after.Should().Be(ItemSlot.Empty, "ADR-035 D2: enhancement does not protect an item from breaking");
        h.Player.Inventory.GetSlot(0).IsEmpty.Should().BeTrue();
        h.Outbound.Pending.DurabilityAlerts.Should().ContainSingle().Which.Should().Be(
            new OutboundDurabilityAlert(h.Player.Session.ConnectionId, DurabilityAlertKind.Broke, StarterGameCatalog.IronSword, 10));
    }

    [Fact]
    public void WearActiveTool_WornDownStepByStep_WarnsExactlyOnceAtTheCriticalShareThenBreaksOnce()
    {
        // Iron sword: 200 max, so the critical share (10 %) is 20. Start just above it and wear 1.5 per step.
        Harness h = new();
        ItemSlot held = new(StarterGameCatalog.IronSword, 1, InstanceId: 9, Durability: 21f);
        h.Hold(held);

        h.Wear.WearActiveTool(h.Player, in held, 1.5f, out held).Should().BeTrue();
        h.Outbound.Pending.DurabilityAlerts.Should().ContainSingle().Which.Should().Be(
            new OutboundDurabilityAlert(h.Player.Session.ConnectionId, DurabilityAlertKind.AboutToBreak, StarterGameCatalog.IronSword, 0),
            "21 → 19.5 crosses 10 % of 200");

        int steps = 1;
        while (!held.IsEmpty && steps < 100)
        {
            h.Wear.WearActiveTool(h.Player, in held, 1.5f, out held).Should().BeTrue();
            steps++;
        }

        held.IsEmpty.Should().BeTrue();
        h.Outbound.Pending.DurabilityAlerts.Select(a => a.Kind).Should().Equal(
            [DurabilityAlertKind.AboutToBreak, DurabilityAlertKind.Broke],
            "the warning fires once per descent, not on every step below 10 %");
        h.Host.StatRecomputes.Should().Be(1, "only the break changes the stats");
    }

    [Fact]
    public void Attack_BareHandSwing_DebitsExactlyTheBareHandCost()
    {
        Harness h = new();
        h.Player.PendingAttackAim = new Vector2(0f, 40f);

        h.Actions.Attack(h.Player);

        h.Player.CurrentStamina.Should().Be(100f - StaminaTestConfig.BareHandCost, "a punch or bare-hand gather costs stamina, hit or miss");
    }

    [Fact]
    public void Attack_MeleeWeaponAtAMonster_DebitsExactlyTheMeleeCostAndHits()
    {
        Harness h = new();
        ItemArchetype sword = h.Find(a => a.Capabilities.HasFlag(ToolCapabilities.MeleeWeapon) && a.Code != "wood_axe");
        h.Hold(new ItemSlot(sword.Id, 1, Durability: sword.MaxDurability));
        Entity mob = h.SpawnMonster(1000f);

        h.Actions.Attack(h.Player);

        h.Player.CurrentStamina.Should().Be(100f - StaminaTestConfig.MeleeCost);
        h.Simulation.Entities.GetHealth(mob).Current.Should().BeLessThan(1000f);
    }

    [Fact]
    public void Attack_ToolWithAnItemOverride_DebitsTheItemCost()
    {
        Harness h = new();
        ItemArchetype axe = h.Find(a => a.Code == "wood_axe");
        h.Hold(new ItemSlot(axe.Id, 1, Durability: axe.MaxDurability));
        h.Player.PendingAttackAim = new Vector2(0f, 40f);

        h.Actions.Attack(h.Player);

        h.Player.CurrentStamina.Should().Be(100f - StaminaTestConfig.WoodAxeCost, "itemSwingCosts scales the cost by tool");
    }

    [Fact]
    public void Attack_ToolWithoutAnOverride_DebitsTheToolCost()
    {
        Harness h = new();
        ItemArchetype pick = h.Find(a => a.Category == ItemCategory.Tool && a.Code != "wood_axe");
        h.Hold(new ItemSlot(pick.Id, 1, Durability: pick.MaxDurability));
        h.Player.PendingAttackAim = new Vector2(0f, 40f);

        h.Actions.Attack(h.Player);

        h.Player.CurrentStamina.Should().Be(100f - StaminaTestConfig.ToolCost);
    }

    [Fact]
    public void Attack_BowShot_DebitsExactlyTheRangedCost()
    {
        Harness h = new();
        ItemArchetype bow = h.Find(a => a.Capabilities.HasFlag(ToolCapabilities.RangedBow));
        h.Hold(new ItemSlot(bow.Id, 1, Durability: bow.MaxDurability));
        h.Player.PendingAttackAim = new Vector2(100f, 0f);

        h.Actions.Attack(h.Player);

        h.Player.CurrentStamina.Should().Be(100f - StaminaTestConfig.RangedCost);
        h.Projectiles.Count.Should().Be(1);
    }

    [Fact]
    public void Attack_MeleeWithoutEnoughStamina_IsRefusedAndNothingHappens()
    {
        Harness h = new();
        ItemArchetype sword = h.Find(a => a.Capabilities.HasFlag(ToolCapabilities.MeleeWeapon) && a.Code != "wood_axe");
        ItemSlot held = new(sword.Id, 1, Durability: sword.MaxDurability);
        h.Hold(held);
        Entity mob = h.SpawnMonster(1000f);
        h.Player.CurrentStamina = StaminaTestConfig.MeleeCost - 1f;

        h.Actions.Attack(h.Player);

        h.Simulation.Entities.GetHealth(mob).Current.Should().Be(1000f, "a refused swing does not hit");
        h.Player.Inventory.GetSlot(0).Should().Be(held, "a refused swing does not wear the weapon");
        h.Player.CurrentStamina.Should().Be(StaminaTestConfig.MeleeCost - 1f);
        h.IsCooldownReady(PlayerActionService.AttackAbilityId).Should().BeTrue("a refused swing does not start the cooldown");
        h.Player.StaminaRefusals.Should().Be(1U);
        h.Player.Stamina.IsExhausted.Should().BeTrue();
    }

    [Fact]
    public void Attack_WhileExhausted_IsRefusedEvenWhenTheSwingIsAffordable()
    {
        Harness h = new();
        Entity mob = h.SpawnMonster(1000f);
        h.Player.CurrentStamina = 2f;
        h.Actions.Attack(h.Player); // 2 < 3: refused, exhausted
        h.Player.CurrentStamina = 40f; // below the 50% recover fraction

        h.Actions.Attack(h.Player);

        h.Simulation.Entities.GetHealth(mob).Current.Should().Be(1000f);
        h.Player.CurrentStamina.Should().Be(40f);
        h.Player.StaminaRefusals.Should().Be(2U);
    }

    [Fact]
    public void QueueStatusIfChanged_AfterARefusal_PushesExhaustionAndTheRefusalCountOnce()
    {
        Harness h = new();
        h.Player.CurrentStamina = 1f;
        h.Actions.Attack(h.Player);

        h.Stamina.QueueStatusIfChanged(h.Player);
        h.Stamina.QueueStatusIfChanged(h.Player);

        h.Outbound.Pending.StaminaStatuses.Should().ContainSingle()
            .Which.Should().Be(new OutboundStaminaStatus(h.Player.Session.ConnectionId, Exhausted: true, RefusalCount: 1U));
    }

    [Fact]
    public void Regenerate_BeforeTheDelay_RestoresNothing()
    {
        Harness h = new();
        h.Player.PendingAttackAim = new Vector2(0f, 40f);
        h.Actions.Attack(h.Player); // 97, delay 1.5 s

        h.Stamina.StepTick(h.Player, 1.4f, wantsSprint: false, isSwimming: false, isMoving: false);

        h.Player.CurrentStamina.Should().Be(100f - StaminaTestConfig.BareHandCost);
    }

    [Theory]
    [InlineData(false, StaminaTestConfig.RegenStill)]
    [InlineData(true, StaminaTestConfig.RegenMoving)]
    public void Regenerate_AfterTheDelay_IsSlowerWhileMoving(bool isMoving, float expectedPerSecond)
    {
        Harness h = new();
        h.Player.CurrentStamina = 50f;

        h.Stamina.StepTick(h.Player, 1f, wantsSprint: false, isSwimming: false, isMoving);

        h.Player.CurrentStamina.Should().BeApproximately(50f + expectedPerSecond, 0.001f);
    }

    [Theory]
    [InlineData(RestState.Tired, HungerState.Fed, StaminaTestConfig.RegenStill * StaminaTestConfig.TiredScale)]
    [InlineData(RestState.Rested, HungerState.Starving, StaminaTestConfig.RegenStill * StaminaTestConfig.StarvingScale)]
    public void Regenerate_TiredOrStarving_SlowsRegen(RestState fatigue, HungerState hunger, float expectedPerSecond)
    {
        Harness h = new();
        h.Simulation.Entities.SetComponent(h.Player.Entity, new NeedsComponent { Fatigue = fatigue, Hunger = hunger });
        h.Player.CurrentStamina = 50f;

        h.Stamina.StepTick(h.Player, 1f, wantsSprint: false, isSwimming: false, isMoving: false);

        h.Player.CurrentStamina.Should().BeApproximately(50f + expectedPerSecond, 0.001f);
    }

    [Fact]
    public void Attack_WhileDead_SpendsNothingAndCountsNoRefusal()
    {
        Harness h = new();
        Entity mob = h.SpawnMonster(1000f);
        h.Player.IsDead = true;

        h.Actions.Attack(h.Player);

        h.Player.CurrentStamina.Should().Be(100f);
        h.Player.StaminaRefusals.Should().Be(0U, "a dead player's input is not an exhaustion refusal");
        h.Simulation.Entities.GetHealth(mob).Current.Should().Be(1000f);
    }

    [Fact]
    public void Regenerate_WhileDead_RestoresNothingAndBuildWorkIsBlocked()
    {
        Harness h = new();
        h.Player.CurrentStamina = 50f;
        h.Player.IsDead = true;

        h.Stamina.StepTick(h.Player, 5f, wantsSprint: false, isSwimming: false, isMoving: false);

        h.Player.CurrentStamina.Should().Be(50f);
        h.Stamina.CanWork(h.Player).Should().BeFalse();
        h.Stamina.StepTick(h.Player, 1f / 30f, wantsSprint: true, isSwimming: false, isMoving: true).IsSprinting.Should().BeFalse();
    }

    [Fact]
    public void Regenerate_StatusEffectScale_SlowsRegen()
    {
        Harness h = new();
        h.Player.CurrentStamina = 50f;

        h.Stamina.StepTick(h.Player, 1f, wantsSprint: false, isSwimming: false, isMoving: false, effectScale: 0.5f);

        h.Player.CurrentStamina.Should().BeApproximately(50f + (StaminaTestConfig.RegenStill * 0.5f), 0.001f, "ADR-029 effects scale stamina regen");
    }

    [Fact]
    public void DrainWork_OneSecondOfBuilding_DebitsExactlyTheBuildCost()
    {
        Harness h = new();

        for (int i = 0; i < 30; i++)
        {
            h.Stamina.DrainWork(h.Player, 1f / 30f);
        }

        h.Player.CurrentStamina.Should().BeApproximately(100f - StaminaTestConfig.BuildWorkPerSecond, 0.01f);
    }

    [Theory]
    [InlineData(14U, true)]
    [InlineData(15U, false)]
    public void Attack_DuringTheCooldown_IsHeldOnlyCloseToItsEnd(uint remainingTicks, bool held)
    {
        Harness h = new();
        h.StartCooldown(PlayerActionService.AttackAbilityId, remainingTicks);

        h.Actions.Attack(h.Player).Should().Be(held);
    }

    [Fact]
    public void Attack_Held_IsDroppedWhenAnotherSlotIsSelected()
    {
        Harness h = new();
        h.StartCooldown(PlayerActionService.AttackAbilityId, 5U);
        h.Actions.Attack(h.Player).Should().BeTrue();

        h.Player.Session = h.Player.Session with { SelectedHotbarSlot = 1 };

        h.Actions.Attack(h.Player).Should().BeFalse();
        h.Player.Session.SelectedHotbarSlot.Should().Be(1, "the old input does not switch back");
    }

    [Theory]
    [InlineData(0.5f, 0.5d)]
    [InlineData(0.1f, 0.275d)]
    public void Attack_BladeMasteryCrit_IsOneRollUnderTheCap(float statChance, double expected)
    {
        Harness h = new();
        h.Player.Progression.SetSkillRank(SkillCatalog.BladeMasteryId, 7);
        h.Hold(new ItemSlot(h.Find(i => (i.Capabilities & ToolCapabilities.MeleeWeapon) != 0 && i.ProjectileSpeed <= 0f).Id, 1, Durability: 1_000_000f));

        CritShare(h, statChance, () => h.Player.PendingAttackAbility = 0).Should().BeApproximately(expected, 0.02d);
    }

    [Fact]
    public void UseSkill_TierBonus_ComesOnTopOfTheCritCap()
    {
        Harness h = new();
        h.Player.Progression.SetSkillRank(SkillCatalog.WhirlwindId, 6);
        _ = h.Player.Progression.TryAutoAssignSkill(SkillCatalog.WhirlwindId);

        double share = CritShare(h, 0.5f, () => h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(SkillCatalog.WhirlwindId));

        share.Should().BeApproximately(0.7d, 0.02d, "a tier 3 cast adds 20% to the capped 50%");
    }

    [Fact]
    public void Attack_Mastery_UsesTheSkillDefinitionsInForce()
    {
        float shipped = SwordDamage(SkillCatalog.Skills);
        SkillDefinition[] edited = [.. SkillCatalog.Skills.All.ToArray().Select(s => s.Id == SkillCatalog.BladeMasteryId ? s with { DamageBonusRatioPerRank = 0.5f } : s)];

        SwordDamage(new(edited)).Should().BeApproximately(shipped / (1f + (7 * 0.12f)) * 4.5f, 0.05f);

        static float SwordDamage(DefinitionRegistry<ushort, SkillDefinition> skills)
        {
            Harness h = new(skills);
            h.Player.Progression.SetSkillRank(SkillCatalog.BladeMasteryId, 7);
            h.Hold(new ItemSlot(h.Find(i => (i.Capabilities & ToolCapabilities.MeleeWeapon) != 0 && i.ProjectileSpeed <= 0f).Id, 1));
            Entity mob = h.SpawnMonster(health: 100_000f);
            h.Player.Stats = h.Player.Stats with { CritChance = -1f };

            _ = h.Actions.Attack(h.Player);

            return 100_000f - h.Simulation.Entities.GetHealth(mob).Current;
        }
    }

    // The share of critical hits over many casts or swings at one monster.
    private static double CritShare(Harness h, float statChance, Action aim)
    {
        Entity mob = h.SpawnMonster(health: 1_000_000f);
        h.Player.Stats = h.Player.Stats with { CritChance = statChance, MaxMana = 1000f, MaxStamina = 1000f };
        const int Casts = 6000;
        float[] taken = new float[Casts];
        for (int i = 0; i < Casts; i++)
        {
            h.Tick += 1000;
            h.Player.RefillVitals();
            h.Simulation.Entities.SetHealth(mob, new HealthComponent(1_000_000f, 1_000_000f));
            h.Simulation.Entities.SetTransform(mob, new Transform2D(h.Simulation.Entities.GetTransform(h.Player.Entity).Position + new Vector2(5f, 0f)));
            aim();
            _ = h.Actions.Attack(h.Player);
            taken[i] = 1_000_000f - h.Simulation.Entities.GetHealth(mob).Current;
        }

        // Every hit is the plain one or the critical one, which is half as large again or more.
        float plain = taken.Min();
        plain.Should().BeGreaterThan(0f);
        return taken.Count(damage => damage > plain * 1.2f) / (double)Casts;
    }

    private sealed class Harness
    {
        private readonly NetworkIds _ids = new(9000UL);

        public Harness(DefinitionRegistry<ushort, SkillDefinition>? skills = null, Dictionary<string, float>? itemSwingCosts = null)
        {
            ChunkWorld2D chunks = new(new ProceduralWorldGenerator(1337UL), 32f, 0.0008f);
            WorldTables tables = TestTables.Of(this.Rules, skills: skills);
            GroundLootService loot = new GroundLootRig(this.Simulation, tables, _ids, this.Clock).Drops;
            HashSet<long> dirty = [];
            ConstructionService construction = new(chunks, StructureCatalog.LoadEmbedded(), (_, _) => false, this.Simulation, 32f, tables, this.Outbound, dirty, (_, _) => (0, 0), (_, _) => { });
            CombatService combat = new(this.Simulation, chunks, MonsterLayer, this.Outbound, (_, output) => output.Clear(), _ => { }, this.Clock);
            this.Projectiles = new ProjectileService(this.Simulation, chunks, MonsterLayer, _ids);
            NeedsService needs = new(this.Simulation, new BuildingGrid(TestStructures.Shipped), 32f, tables, new NeedsConfig(), null, TestGameplayEntropy.Create(1UL));
            InventoryService inventory = new(this.Simulation, new BuildingGrid(TestStructures.Shipped), 32f, TestGameplayEntropy.Create(1UL), tables, this.Clock, (_, _, _) => false, loot, _ => { });
            PropSwingTarget swingTarget = new(chunks, 32f, (_, _, _) => false);
            PropChangeNotice propNotice = new(this.Outbound, (_, _) => (0, 0));
            PropStrikeService strikes = new(
                new PropDamage(chunks, () => PropRegrowthRules.LoadEmbedded().Trees, _ => 900UL, this.Clock, 30, dirty),
                () => PropRegrowthRules.LoadEmbedded().Trees,
                tables,
                new EquipmentWearService(tables, this.Outbound, new BagReplicator(this.Outbound), new RecordingCharacterChanges(), new NoWornGear()),
                new PropHarvestReward(_ => { }, _ => { }, (_, _) => { }),
                new PropYieldOnGround(tables, TestGameplayEntropy.Create(1UL), this.Clock, loot, 32f, _ => 1f));
            PropSwing swing = new(
                this.Simulation, swingTarget, strikes, propNotice, new BagReplicator(this.Outbound), new StructureBlowService(construction, tables, this.Outbound));
            this.Stamina = new StaminaService(this.Simulation, StaminaTestConfig.Create(itemSwingCosts), this.Outbound);
            this.Wear = new EquipmentWearService(tables, this.Outbound, new BagReplicator(this.Outbound), this.Host, this.Host);
            this.Actions = new PlayerActionService(this.Simulation, 30, MonsterLayer, 1U, tables, this.Clock, new BagReplicator(this.Outbound), combat, this.Projectiles, swingTarget, swing, inventory, needs, this.Stamina, new ConsumableEffects(this.Simulation, combat), this.Host, TestGameplayEntropy.Create(1UL), this.Wear, this.Host,
                new PlayerActs(new PlayerRegistry(), this.Simulation, this.Outbound, this.Clock, 32f, 30, new Onlookers(new SpatialAoiTracker(), this.Outbound)));

            ConnectedPlayerSession session = new(9UL, Guid.NewGuid(), Guid.NewGuid(), "Tester", 900UL, 0, 0);
            CharacterRecord character = new(
                session.CharacterId, session.AccountId, "Tester", 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);
            Entity entity = this.Simulation.SpawnNetworkEntity(900UL, Vector2.Zero, 7f);
            this.Simulation.Entities.SetHealth(entity, new HealthComponent(100f, 100f));
            this.Player = new PlayerState(session, entity, character, new InventoryContainer(PlayerInventoryLayout.TotalCapacity))
            {
                PendingAttackAbility = 0,
            };
        }

        public ItemRules Rules { get; } = ItemRules.LoadShippedDefaults();

        public WorldTickClock Clock { get; } = TestClock.At(1000UL);

        public ulong Tick
        {
            get => this.Clock.CurrentTick;
            set => this.Clock.WindTo(value);
        }

        public WorldSimulation Simulation { get; } = new();

        public OutboundTickBuffer Outbound { get; } = new();

        public ProjectileService Projectiles { get; }

        public RecordingHost Host { get; } = new();

        public PlayerActionService Actions { get; }

        public EquipmentWearService Wear { get; }

        public StaminaService Stamina { get; }

        /// <summary>Learns and equips <paramref name="skillId"/> with full pools.</summary>
        public void Ready(ushort skillId)
        {
            this.Player.Progression.SetSkillRank(skillId, 1);
            _ = this.Player.Progression.TryAutoAssignSkill(skillId);
            this.Host.RecomputeDerivedStats(this.Player);
            this.Player.RestoreMana(999f);
            this.Player.RestoreStamina(999f);
            this.Player.PendingAttackAim = new Vector2(100f, 0f);
        }

        /// <summary>Roots the player as the slime does.</summary>
        public void Root()
        {
            StatusSaveCodec saved = new(StatusEffectLoader.ShippedDefaults, 30);
            StatusEffectService statuses = new(this.Simulation, 30, null, saved);
            statuses.Apply(this.Player.Entity, "slimed", StatusSource.Monster).Should().BeTrue();
        }

        public Entity SpawnMonster(float health)
        {
            Entity mob = this.Simulation.SpawnNetworkEntity(_ids.Next(), new Vector2(5f, 0f), 8f);
            this.Simulation.Entities.SetCollider(mob, new Collider2D(ColliderKind.Circle, 8f, false, MonsterLayer, 0U));
            this.Simulation.Entities.SetHealth(mob, new HealthComponent(health, health));
            this.Player.PendingAttackAim = new Vector2(50f, 0f);
            return mob;
        }

        public PlayerState Player { get; }

        public ItemArchetype Find(Func<ItemArchetype, bool> predicate)
        {
            foreach (ItemArchetype item in this.Rules.Items.All)
            {
                if (predicate(item))
                {
                    return item;
                }
            }

            throw new InvalidOperationException("No shipped item matches.");
        }

        public void Hold(ItemSlot slot) => this.Player.Inventory.SetSlot(0, in slot);

        public bool IsCooldownReady(uint abilityId) =>
            !this.Simulation.Entities.GetAttachmentStore<CooldownTracker>().TryGet(this.Player.Entity, out CooldownTracker? tracker) ||
            tracker.IsReady(abilityId, this.Tick);

        public void StartCooldown(uint abilityId, uint durationTicks) =>
            this.Simulation.Entities.GetAttachmentStore<CooldownTracker>()
                .GetOrAdd(this.Player.Entity, static () => new CooldownTracker())
                .StartCooldown(abilityId, this.Tick, durationTicks);
    }

    private sealed class RecordingHost : IPlayerActionContext, IWornGear
    {
        public float FireworkCooldownSeconds => 3f;

        private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
        private static readonly ProgressionConfig s_progression = ProgressionConfig.LoadShippedDefaults();

        public int Wakes { get; private set; }

        public int InventoryDirtyMarks { get; private set; }

        public int StatRecomputes { get; private set; }

        public int EquipmentBroadcasts { get; private set; }

        public int ProtectionEnds { get; private set; }

        public void MarkExchanged(PlayerState state)
        {
        }

        public void MarkDirty(PlayerState state, bool inventoryChanged)
        {
            if (inventoryChanged)
            {
                this.InventoryDirtyMarks++;
            }
        }

        public void Wake(PlayerState state) => this.Wakes++;

        public void EndProtection(PlayerState state) => this.ProtectionEnds++;

        public bool IsAboard(PlayerState state) => false;

        public bool IsRiding(PlayerState state) => false;

        public bool TryBeginEating(PlayerState state, in ItemSlot activeSlot) => false;

        public bool UsePlaceable(PlayerState state, Vector2 attackerPos, ItemSlot activeSlot, ItemArchetype archetype) => false;

        public bool TryRequestHomeRecall(PlayerState state) => false;

        public ushort EffectiveLevel { get; set; } = ushort.MaxValue;

        public void RecomputeDerivedStats(PlayerState state)
        {
            this.StatRecomputes++;
            state.Stats = CharacterStatCalculator.Compute(s_rules, s_progression, state.Inventory, state.Session.SelectedHotbarSlot, state.Progression);
        }

        public void BroadcastEquipment(PlayerState state) => this.EquipmentBroadcasts++;

        public bool StrikeOpponent(PlayerState state, PlayerState opponent, Vector2 origin, Vector2 aimDir, float damage, bool isCritical, float knockbackSpeed, bool weaponStrike, DamageKind kind) => false;

        public void ApplySkillSelfStatus(PlayerState state, SkillDefinition skill, in SkillSpec spec)
        {
        }

        public int SkillProcCalls { get; private set; }

        public int SkillProcTargets { get; private set; }

        public void ApplySkillProcToMonsters(PlayerState state, SkillDefinition skill, in SkillSpec spec, ReadOnlySpan<Entity> targets)
        {
            this.SkillProcCalls++;
            this.SkillProcTargets += targets.Length;
        }
    }

    [Theory]
    [MemberData(nameof(DashSkills))]
    public void UseSkill_RootedPlayer_DoesNotDashAndPaysNothing(ushort skillId)
    {
        Harness h = new();
        h.Ready(skillId);
        h.Root();
        Vector2 stood = h.Simulation.Entities.GetTransform(h.Player.Entity).Position;
        float mana = h.Player.CurrentMana;
        float stamina = h.Player.CurrentStamina;

        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(skillId);
        h.Actions.Attack(h.Player);

        h.Simulation.Entities.GetTransform(h.Player.Entity).Position.Should().Be(stood);
        h.Player.CurrentMana.Should().Be(mana);
        h.Player.CurrentStamina.Should().Be(stamina);
        h.IsCooldownReady(PlayerActionService.SkillAbilityIdBase + skillId).Should().BeTrue();
        h.IsCooldownReady(PlayerActionService.ActionLockAbilityId).Should().BeTrue();
        h.Host.ProtectionEnds.Should().Be(0, "a press that casts nothing keeps the protection");
    }

    [Fact]
    public void UseSkill_RootedPlayer_StillUsesASkillWithoutADash()
    {
        Harness h = new();
        h.Ready(SkillCatalog.WhirlwindId);
        h.Root();
        float mana = h.Player.CurrentMana;

        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(SkillCatalog.WhirlwindId);
        h.Actions.Attack(h.Player);

        h.Player.CurrentMana.Should().BeLessThan(mana);
        h.IsCooldownReady(PlayerActionService.SkillAbilityIdBase + SkillCatalog.WhirlwindId).Should().BeFalse();
    }

    public static TheoryData<ushort> DashSkills()
    {
        TheoryData<ushort> ids = [];
        foreach (SkillDefinition skill in SkillCatalog.Skills.All)
        {
            if (skill.EffectKind == SkillEffectKind.DashStrike)
            {
                ids.Add(skill.Id);
            }
        }

        return ids;
    }

    [Fact]
    public void UseSkill_LearnedButNotEquippedOnBar_IsRejected()
    {
        Harness h = new();
        h.Player.Progression.SetSkillRank(SkillCatalog.WhirlwindId, 1);
        h.Host.RecomputeDerivedStats(h.Player);
        h.Player.RestoreMana(999f);
        h.Player.RestoreStamina(999f);
        float manaBefore = h.Player.CurrentMana;

        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(SkillCatalog.WhirlwindId);
        h.Actions.Attack(h.Player);

        h.Player.CurrentMana.Should().Be(manaBefore, "unequipped skills cannot be triggered by packet spoofing");
        h.IsCooldownReady(PlayerActionService.SkillAbilityIdBase + SkillCatalog.WhirlwindId).Should().BeTrue();
    }

    [Fact]
    public void UseSkill_InvulnerableTarget_DoesNotApplySkillProcs()
    {
        Harness h = new();
        h.Player.Progression.SetSkillRank(SkillCatalog.WhirlwindId, 1);
        _ = h.Player.Progression.TryAutoAssignSkill(SkillCatalog.WhirlwindId);
        h.Host.RecomputeDerivedStats(h.Player);
        h.Player.RestoreMana(999f);
        h.Player.RestoreStamina(999f);
        h.Hold(new ItemSlot(h.Find(i => i.BaseDamage > 0f && i.ProjectileSpeed <= 0f).Id, 1));

        Entity mob = h.SpawnMonster(health: 500f);
        h.Simulation.Entities.SetTransform(mob, new Transform2D(new Vector2(20f, 0f)));
        h.Simulation.Entities.SetComponent(mob, new Carbon.Combat.Components.CombatStateComponent(Carbon.Combat.Statuses.CrowdControlMask.Invulnerable));

        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(SkillCatalog.WhirlwindId);
        h.Actions.Attack(h.Player);

        h.Host.SkillProcTargets.Should().Be(0, "invulnerable targets take zero damage and must not receive skill status procs");
    }

    [Fact]
    public void Attack_WeaponRegardlessOfRequiredLevel_DealsFullWeaponDamage()
    {
        float bare = AttackDamage(level: 1, held: ItemSlot.Empty);
        float withCleaverAt1 = AttackDamage(level: 1, held: CleaverSlot());
        float withCleaverAt35 = AttackDamage(level: 35, held: CleaverSlot());

        withCleaverAt1.Should().BeGreaterThan(bare, "ADR-080 removed item level gates");
        withCleaverAt35.Should().Be(withCleaverAt1);
    }

    [Fact]
    public void UseSkill_WeaponRegardlessOfRequiredLevel_ScalesFromWeapon()
    {
        float bare = SkillDamage(level: 15, held: ItemSlot.Empty);
        float withCleaver = SkillDamage(level: 15, held: CleaverSlot());

        withCleaver.Should().BeGreaterThan(bare, "ADR-080 removed item level gates");
        SkillDamage(level: 35, held: CleaverSlot()).Should().Be(withCleaver);
    }

    private static ItemSlot CleaverSlot()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        uint id = rules.ItemCatalog.ResolveId("demon_cleaver");
        _ = rules.Items.TryGet(id, out ItemArchetype? def);
        return new ItemSlot(id, 1, InstanceId: 9, Durability: def!.MaxDurability);
    }

    private static float AttackDamage(ushort level, ItemSlot held)
    {
        Harness h = new();
        h.Host.EffectiveLevel = level;
        h.Hold(held);
        h.Host.RecomputeDerivedStats(h.Player);
        Entity mob = h.SpawnMonster(100000f);
        h.Actions.Attack(h.Player);
        return 100000f - h.Simulation.Entities.GetHealth(mob).Current;
    }

    private static float SkillDamage(ushort level, ItemSlot held)
    {
        Harness h = new();
        h.Host.EffectiveLevel = level;
        h.Player.Progression.SetSkillRank(SkillCatalog.WhirlwindId, 1);
        _ = h.Player.Progression.TryAutoAssignSkill(SkillCatalog.WhirlwindId);
        h.Hold(held);
        h.Host.RecomputeDerivedStats(h.Player);
        h.Player.RestoreMana(999f);
        h.Player.RestoreStamina(999f);
        Entity mob = h.SpawnMonster(100000f);
        h.Simulation.Entities.SetTransform(mob, new Transform2D(new Vector2(20f, 0f)));
        h.Player.PendingAttackAbility = AbilityInputEncoding.EncodeSkill(SkillCatalog.WhirlwindId);
        h.Actions.Attack(h.Player);
        return 100000f - h.Simulation.Entities.GetHealth(mob).Current;
    }

    [Fact]
    public void Attack_BladeMasteryPassive_IncreasesSwordDamageWithoutHotbarAssignment()
    {
        Harness hBase = new();
        Entity mobBase = hBase.SpawnMonster(1000f);
        hBase.Hold(new ItemSlot(StarterGameCatalog.IronSword, 1, InstanceId: 9, Durability: 200f));
        hBase.Actions.Attack(hBase.Player);
        float baseDamage = 1000f - hBase.Simulation.Entities.GetHealth(mobBase).Current;

        Harness hMaster = new();
        Entity mobMaster = hMaster.SpawnMonster(1000f);
        hMaster.Hold(new ItemSlot(StarterGameCatalog.IronSword, 1, InstanceId: 9, Durability: 200f));
        hMaster.Player.Progression.SetSkillRank(SkillCatalog.BladeMasteryId, 5);
        hMaster.Actions.Attack(hMaster.Player);
        float masterDamage = 1000f - hMaster.Simulation.Entities.GetHealth(mobMaster).Current;

        masterDamage.Should().BeGreaterThan(baseDamage, "BladeMastery passively boosts melee sword attacks");
    }
}
