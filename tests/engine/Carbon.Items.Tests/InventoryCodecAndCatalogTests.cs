// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Items.Progression;
using Carbon.Items.Serialization;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

public sealed class InventoryCodecAndCatalogTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly ProgressionConfig s_progression = ProgressionConfig.LoadShippedDefaults();

    [Fact]
    public void InventoryBinaryCodec_ShouldRoundTripStarterLoadoutAndRejectCorruptPayloads()
    {
        InventoryContainer source = new(27);
        StarterGameCatalog.GrantStarterLoadout(source);
        source.SetSlot(12, new ItemSlot(StarterGameCatalog.ManaCrystal, 17));

        byte[] encoded = InventoryBinaryCodec.Serialize(source);
        encoded.Length.Should().BeGreaterThan(5);

        InventoryContainer restored = new(27);
        InventoryBinaryCodec.TryDeserializeInto(encoded, restored).Should().BeTrue();
        restored.OccupiedSlotCount.Should().Be(source.OccupiedSlotCount);
        restored.GetSlot(0).ItemId.Should().Be(StarterGameCatalog.WoodAxe);
        restored.GetSlot(2).ItemId.Should().Be(StarterGameCatalog.IronSword);
        restored.GetSlot(12).ItemId.Should().Be(StarterGameCatalog.ManaCrystal);
        restored.GetSlot(12).Quantity.Should().Be(17);

        InventoryBinaryCodec.TryDeserializeInto([], restored).Should().BeFalse();
        InventoryBinaryCodec.TryDeserializeInto([99, 0, 0, 0, 0], restored).Should().BeFalse();
    }

    [Fact]
    public void StarterGameCatalog_EveryDataDrivenRecipe_CraftsAtomicallyFromItsIngredients()
    {
        ReadOnlySpan<CraftingRecipe> recipes = s_rules.Recipes.All;
        recipes.Length.Should().Be(s_rules.RecipeCatalog.Count, "recipes come from recipes.json");
        recipes.Length.Should().BeGreaterThan(40);

        for (int i = 0; i < recipes.Length; i++)
        {
            CraftingRecipe recipe = recipes[i];
            InventoryContainer bag = new(16);
            foreach (RecipeIngredient ingredient in recipe.Ingredients)
            {
                bag.TryAdd(new ItemSlot(ingredient.ItemId, ingredient.Quantity), s_rules.GetMaxStackSize(ingredient.ItemId)).Should().Be(0);
            }

            RecipeMatcher.TryCraft(bag, recipe, s_rules.ItemCatalog, CraftContext.Unrestricted).IsOk.Should().BeTrue($"recipe '{recipe.Code}' should craft from exactly its ingredients");
            for (int o = 0; o < recipe.OutputCount; o++)
            {
                ItemSlot output = recipe.GetOutput(o);
                bag.CountItem(output.ItemId).Should().BeGreaterThanOrEqualTo(output.Quantity, $"'{recipe.Code}' output {o}");
            }

            foreach (RecipeIngredient ingredient in recipe.Ingredients)
            {
                bool alsoOutput = false;
                for (int o = 0; o < recipe.OutputCount; o++)
                {
                    alsoOutput |= recipe.GetOutput(o).ItemId == ingredient.ItemId;
                }

                if (!alsoOutput)
                {
                    bag.CountItem(ingredient.ItemId).Should().Be(0, $"'{recipe.Code}' consumes its ingredients");
                }
            }
        }
    }

    [Fact]
    public void StarterGameCatalog_ItemArchetypes_ComeFromItemsJsonStats()
    {
        s_rules.Items.Count.Should().Be(s_rules.ItemCatalog.Count, "every items.json entry has an archetype");
        ItemArchetype axe = s_rules.Items.GetRequired(StarterGameCatalog.WoodAxe);
        axe.EquipSlot.Should().Be(EquipmentSlotKind.Tool);
        axe.HarvestTier.Should().Be(1);
        axe.Capabilities.Should().Be(ToolCapabilities.ChopFlora);
        axe.FloraHarvestDamage.Should().Be(40f);
        s_rules.Items.GetRequired(StarterGameCatalog.HuntingBow).ProjectileSpeed.Should().Be(520f);
        ItemArchetype woodHammer = s_rules.Items.GetRequired(StarterGameCatalog.WoodHammer);
        woodHammer.Category.Should().Be(ItemCategory.Tool);
        woodHammer.Capabilities.Should().HaveFlag(ToolCapabilities.Build);
        woodHammer.HarvestTier.Should().Be(1);
        s_rules.Items.TryGet(s_rules.ItemCatalog.ResolveId("ember_blade"), out ItemArchetype? blade).Should().BeTrue("items beyond the starter set are simulated too");
        blade!.Capabilities.Should().HaveFlag(ToolCapabilities.MeleeWeapon);
    }

    [Fact]
    public void PlayerInventoryLayout_ItemEnhancement_And_CharacterProgression_ShouldEnforceRpgRules()
    {
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(9, new ItemSlot(StarterGameCatalog.IronHelmet, 1, 0UL, 220f));
        inv.SetSlot(10, new ItemSlot(StarterGameCatalog.WoodLog, 5));

        ItemSlot logSlot = inv.GetSlot(10);
        PlayerInventoryLayout.CanAcceptSlotItem(s_rules, PlayerInventoryLayout.HeadSlot, in logSlot, 99).Should().BeFalse();

        PlayerInventoryLayout.TryQuickMove(s_rules, inv, 9, 99, out int equippedSlot).Should().BeTrue();
        equippedSlot.Should().Be(PlayerInventoryLayout.HeadSlot);
        inv.GetSlot(PlayerInventoryLayout.HeadSlot).ItemId.Should().Be(StarterGameCatalog.IronHelmet);

        ItemSlot helmet = inv.GetSlot(PlayerInventoryLayout.HeadSlot);
        ItemSlot upgraded = ItemEnhancementPolicy.WithUpgradeLevel(in helmet, 5);
        ItemEnhancementPolicy.GetUpgradeLevel(in upgraded).Should().Be(5);
        inv.SetSlot(PlayerInventoryLayout.HeadSlot, in upgraded);

        DerivedCharacterStats stats = CharacterStatCalculator.Compute(s_rules, s_progression, 8, inv, byte.MaxValue, null);
        stats.Defense.Should().BeGreaterThan(10f);
        stats.MaxHealth.Should().BeGreaterThan(140f);
        stats.MaxMana.Should().Be(s_progression.BaseStats.MaxMana + (7f * s_progression.PerLevel.MaxMana), "level 8 with no mana gear");
        s_progression.GetXpToNextLevel(1).Should().BeGreaterThan(0U);
        s_progression.Mitigate(100f, DamageKind.Physical, in stats, attackerLevel: 3).Should().BeInRange(25f, 99f, "armor mitigates part of a hit, never all of it");

        ItemEnhancementPolicy.TryGetStep(s_rules, in upgraded, out EnhancementStep? step).Should().BeTrue();
        step!.FromLevel.Should().Be(5);
        step.MaterialSpan.ToArray().Should().Contain(m => m.ItemId == StarterGameCatalog.IronOre && m.Quantity > 0);
        step.MaterialSpan.ToArray().Should().Contain(m => m.ItemId == StarterGameCatalog.ManaCrystal && m.Quantity > 0);
        step.SuccessPermille.Should().BeInRange(1, EnhancementTable.WeightTotal);
    }

    [Fact]
    public void ToolUsagePolicy_ShouldPenalizeMisuseAndDeflectRock()
    {
        ItemSlot freshSword = new(StarterGameCatalog.IronSword, 1, 0, 200f);
        ItemSlot freshAxe = new(StarterGameCatalog.WoodAxe, 1, 0, 120f);
        ItemSlot freshPick = new(StarterGameCatalog.StonePickaxe, 1, 0, 160f);

        PropStrikeEvaluation swordOnTree = ToolUsagePolicy.EvaluatePropStrike(s_rules, in freshSword, ToolTargetKind.Flora, 1);
        swordOnTree.Outcome.Should().Be(ToolStrikeOutcome.SwordMisuseOnWood);
        swordOnTree.DurabilityLoss.Should().BeGreaterThan(3f);
        swordOnTree.Damage.Should().BeLessThan(s_rules.GetFloraHarvestDamage(StarterGameCatalog.WoodAxe));

        PropStrikeEvaluation swordOnRock = ToolUsagePolicy.EvaluatePropStrike(s_rules, in freshSword, ToolTargetKind.Mineral, 1);
        swordOnRock.Outcome.Should().Be(ToolStrikeOutcome.BladeBluntOnStone);
        swordOnRock.Damage.Should().Be(0f);
        swordOnRock.DurabilityLoss.Should().BeGreaterThan(4f);

        PropStrikeEvaluation axeOnTree = ToolUsagePolicy.EvaluatePropStrike(s_rules, in freshAxe, ToolTargetKind.Flora, 1);
        axeOnTree.Outcome.Should().Be(ToolStrikeOutcome.Optimal);

        PropStrikeEvaluation pickOnOre = ToolUsagePolicy.EvaluatePropStrike(s_rules, in freshPick, ToolTargetKind.Mineral, 2);
        pickOnOre.Outcome.Should().Be(ToolStrikeOutcome.Optimal);
    }

    [Fact]
    public void NonStackableGear_CodecV1V2_And_ZoneScaling_ShouldHoldInvariants()
    {
        ItemSlot instancedGear = new(StarterGameCatalog.IronSword, 1, InstanceId: 100UL, Durability: 200f);
        instancedGear.IsStackable.Should().BeFalse();
        ItemSlot forgedGear = new(StarterGameCatalog.IronSword, 1, 0UL, 200f, UpgradeLevel: 1);
        forgedGear.IsStackable.Should().BeFalse();
        ItemSlot mat = new(StarterGameCatalog.WoodLog, 5);
        mat.IsStackable.Should().BeTrue();

        InventoryContainer gearBag = new(PlayerInventoryLayout.TotalCapacity);
        gearBag.TryAdd(in forgedGear, 99).Should().Be(0);
        gearBag.TryAdd(in forgedGear, 99).Should().Be(0);
        gearBag.GetSlot(0).Quantity.Should().Be(1);
        gearBag.GetSlot(1).Quantity.Should().Be(1);

        int swordMaxStack = s_rules.GetMaxStackSize(StarterGameCatalog.IronSword);
        swordMaxStack.Should().Be(1);

        // Full bag (0..35) with armor slots (36..39) empty must refuse craft rather than spilling into armor slots.
        InventoryContainer fullBag = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit - 1; i++)
        {
            fullBag.SetSlot(i, new ItemSlot(StarterGameCatalog.WoodAxe, 1, 0UL, 120f));
        }

        fullBag.SetSlot(PlayerInventoryLayout.BagLimit - 1, new ItemSlot(StarterGameCatalog.WoodLog, 10));
        s_rules.Recipes.TryGet(1, out CraftingRecipe? plankRecipe).Should().BeTrue();
        PlayerInventoryLayout.TryCraftInBag(fullBag, plankRecipe!, s_rules.GetMaxStackSize(StarterGameCatalog.WoodHammer)).Should().BeFalse();
        fullBag.GetSlot(PlayerInventoryLayout.HeadSlot).IsEmpty.Should().BeTrue();

        // The codec preserves UpgradeLevel and an explicit InstanceId.
        InventoryContainer v2Source = new(PlayerInventoryLayout.TotalCapacity);
        v2Source.SetSlot(2, new ItemSlot(StarterGameCatalog.IronSword, 1, 42UL, 250f, UpgradeLevel: 7));
        byte[] v2Bytes = InventoryBinaryCodec.Serialize(v2Source);
        InventoryContainer v2Restored = new(PlayerInventoryLayout.TotalCapacity);
        InventoryBinaryCodec.TryDeserializeInto(v2Bytes, v2Restored).Should().BeTrue();
        v2Restored.GetSlot(2).UpgradeLevel.Should().Be(7);
        v2Restored.GetSlot(2).InstanceId.Should().Be(42UL);

        // Class starter loadouts grant Vanguard sword, Ranger HuntingBow, Arcanist ArcaneStaff (+MaxMP), and armor slots across all 3 classes.
        InventoryContainer vanguardBag = new(PlayerInventoryLayout.TotalCapacity);
        StarterGameCatalog.GrantStarterLoadout(vanguardBag, startingClass: 0);
        vanguardBag.GetSlot(PlayerInventoryLayout.HeadSlot).ItemId.Should().Be(StarterGameCatalog.LeatherCap);
        vanguardBag.GetSlot(PlayerInventoryLayout.ChestSlot).ItemId.Should().Be(StarterGameCatalog.LeatherTunic);
        vanguardBag.GetSlot(PlayerInventoryLayout.FeetSlot).ItemId.Should().Be(StarterGameCatalog.LeatherBoots);

        InventoryContainer rangerBag = new(PlayerInventoryLayout.TotalCapacity);
        StarterGameCatalog.GrantStarterLoadout(rangerBag, startingClass: 1);
        rangerBag.GetSlot(2).ItemId.Should().Be(StarterGameCatalog.HuntingBow);
        rangerBag.GetSlot(PlayerInventoryLayout.ChestSlot).ItemId.Should().Be(StarterGameCatalog.LeatherTunic);

        InventoryContainer mageBag = new(PlayerInventoryLayout.TotalCapacity);
        StarterGameCatalog.GrantStarterLoadout(mageBag, startingClass: 2);
        mageBag.GetSlot(2).ItemId.Should().Be(StarterGameCatalog.ArcaneStaff);
        mageBag.GetSlot(PlayerInventoryLayout.HeadSlot).ItemId.Should().Be(StarterGameCatalog.LeatherCap);
        mageBag.GetSlot(PlayerInventoryLayout.ChestSlot).ItemId.Should().Be(StarterGameCatalog.LeatherTunic);
        mageBag.GetSlot(PlayerInventoryLayout.FeetSlot).ItemId.Should().Be(StarterGameCatalog.LeatherBoots);
        DerivedCharacterStats baseStats = CharacterStatCalculator.Compute(s_rules, s_progression, 1, mageBag, byte.MaxValue, null);
        DerivedCharacterStats staffStats = CharacterStatCalculator.Compute(s_rules, s_progression, 1, mageBag, 2, null);
        staffStats.MaxMana.Should().BeGreaterThan(baseStats.MaxMana);

        ItemSlot bowSlot = rangerBag.GetSlot(2);
        ToolUsagePolicy.EvaluatePropStrike(s_rules, in bowSlot, ToolTargetKind.Mineral, 1).Outcome.Should().Be(ToolStrikeOutcome.BladeBluntOnStone);

        MonsterArchetypeSpec archer = WorldActorCatalog.GetMonsterSpec(WorldActorCatalog.SkeletonArcher);
        archer.AttackRange.Should().BeGreaterThan(200f);
        archer.ProjectileSpeed.Should().BeGreaterThan(0f);

        // Progression codec, SP cap, SkillCatalog, Capabilities flags, and TryCraftInBag safety guards
        CharacterProgressionState zeroPts = new();
        s_progression.GetUnspentStatPoints(1, zeroPts).Should().Be(0);
        CharacterProgressionPolicy.GetUnspentSkillPoints(1, zeroPts).Should().Be(1);
        s_progression.GetUnspentStatPoints(5, zeroPts).Should().Be(s_progression.GetTotalStatPoints(5));
        CharacterProgressionPolicy.GetUnspentSkillPoints(5, zeroPts).Should().Be(5);
        CharacterProgressionPolicy.GetTotalSkillPointsForLevel(20).Should().Be(20);
        CharacterProgressionPolicy.GetTotalSkillPointsForLevel(99).Should().Be(99);
        CharacterProgressionPolicy.GetTotalSkillPointsForLevel((ushort)(SkillCatalog.TotalUpgradeCost + 10)).Should().Be((ushort)SkillCatalog.TotalUpgradeCost);
        CharacterProgressionPolicy.GetUpgradeCost(0).Should().Be(0, "rank 0->1 requires a skill scroll");
        CharacterProgressionPolicy.GetUpgradeCost(1).Should().Be(1);
        CharacterProgressionPolicy.GetUpgradeCost(2).Should().Be(2);
        CharacterProgressionPolicy.GetUpgradeCost(3).Should().Be(3);
        CharacterProgressionPolicy.GetUpgradeCost(4).Should().Be(5);
        CharacterProgressionPolicy.TryGetSkillSpec(99, 1, out _).Should().BeFalse();
        CharacterProgressionPolicy.TryGetSkillSpec(SkillCatalog.WhirlwindId, 1, out SkillSpec r1).Should().BeTrue();
        CharacterProgressionPolicy.TryGetSkillSpec(SkillCatalog.WhirlwindId, 3, out SkillSpec r3).Should().BeTrue();
        r3.DamageMultiplier.Should().BeGreaterThan(r1.DamageMultiplier);

        CharacterProgressionState allocated = new();
        allocated.SetAttribute(PrimaryAttributeId.Vitality, 3);
        allocated.SetAttribute(PrimaryAttributeId.Wisdom, 2);
        allocated.SetAttribute(PrimaryAttributeId.Power, 4);
        allocated.SetAttribute(PrimaryAttributeId.Agility, 2);
        allocated.SetSkillRank(SkillCatalog.WhirlwindId, 2);
        allocated.SetSkillRank(SkillCatalog.ArcaneNovaId, 1);

        byte[] encodedProg = CharacterProgressionBinaryCodec.Serialize(allocated);
        CharacterProgressionState decodedProg = new();
        CharacterProgressionBinaryCodec.TryDeserializeInto(encodedProg, decodedProg).Should().BeTrue();
        decodedProg.GetAttribute(PrimaryAttributeId.Vitality).Should().Be(3);
        decodedProg.GetAttribute(PrimaryAttributeId.Power).Should().Be(4);
        decodedProg.GetSkillRank(SkillCatalog.WhirlwindId).Should().Be(2);
        decodedProg.GetSkillRank(SkillCatalog.ArcaneNovaId).Should().Be(1);
        CharacterSkillMasks.HasSkill(decodedProg.UnlockedSkillMask, SkillCatalog.WhirlwindId).Should().BeTrue();
        CharacterSkillMasks.HasSkill(decodedProg.UnlockedSkillMask, SkillCatalog.ArcaneNovaId).Should().BeTrue();
        CharacterSkillMasks.HasSkill(decodedProg.UnlockedSkillMask, SkillCatalog.VitalSurgeId).Should().BeFalse();

        DerivedCharacterStats boosted = CharacterStatCalculator.Compute(s_rules, s_progression, 5, mageBag, 2, allocated);
        DerivedCharacterStats unboosted = CharacterStatCalculator.Compute(s_rules, s_progression, 5, mageBag, 2, null);
        boosted.MaxHealth.Should().BeGreaterThan(unboosted.MaxHealth);
        boosted.MaxMana.Should().BeGreaterThan(unboosted.MaxMana);
        boosted.AttackMultiplier.Should().BeGreaterThan(unboosted.AttackMultiplier);
        boosted.MoveSpeedMultiplier.Should().BeGreaterThan(unboosted.MoveSpeedMultiplier);

        s_rules.Items.TryGet(StarterGameCatalog.RoastMeat, out _).Should().BeTrue();
        s_rules.Items.TryGet(StarterGameCatalog.ArcanePie, out _).Should().BeTrue();
        s_rules.Items.TryGet(StarterGameCatalog.DemonCleaver, out _).Should().BeTrue();
        s_rules.Items.TryGet(StarterGameCatalog.ShamanStaff, out ItemArchetype? shamanStaff).Should().BeTrue();
        shamanStaff!.Capabilities.HasFlag(ToolCapabilities.MagicFocus).Should().BeTrue();
        WorldActorCatalog.GetNpcSpec(WorldActorCatalog.MasterBlacksmith).Capabilities.HasFlag(NpcCapabilities.ForgeArtisan).Should().BeTrue();
        WorldActorCatalog.GetNpcSpec(WorldActorCatalog.VillageGuard).Capabilities.HasFlag(NpcCapabilities.ForgeArtisan).Should().BeFalse();
        WorldActorCatalog.GetNpcSpec(WorldActorCatalog.ShrineKeeper).Capabilities.HasFlag(NpcCapabilities.Shrine).Should().BeTrue();
        WorldActorCatalog.GetMonsterSpec(WorldActorCatalog.OrcShaman).ProjectileSpeed.Should().BeGreaterThan(0f);
        WorldActorCatalog.GetMonsterSpec(WorldActorCatalog.CrimsonDemon).BaseAttackDamage.Should().BeGreaterThan(25f);

        // TryCraftInBag must NOT consume equipped armor (36..39) or forge-enhanced (+1+) ingredients
        s_rules.Recipes.TryGet(15, out CraftingRecipe? ironHelmRecipe).Should().BeTrue();
        InventoryContainer craftGuardBag = new(PlayerInventoryLayout.TotalCapacity);
        craftGuardBag.SetSlot(0, new ItemSlot(StarterGameCatalog.IronOre, 5, 0UL, 0f, UpgradeLevel: 1));
        PlayerInventoryLayout.TryCraftInBag(craftGuardBag, ironHelmRecipe!, 1).Should().BeFalse();
    }

    [Fact]
    public void All_BuildHammers_Are_Craftable_And_Monster_Drops_Are_Valid_Items()
    {
        uint[] hammers = [StarterGameCatalog.WoodHammer, StarterGameCatalog.IronHammer, StarterGameCatalog.CrystalHammer];
        for (int i = 0; i < hammers.Length; i++)
        {
            uint hammerId = hammers[i];
            byte expectedTier = (byte)(i + 1);
            s_rules.Items.TryGet(hammerId, out ItemArchetype? hammerDef).Should().BeTrue($"hammer {hammerId} must exist");
            hammerDef!.Category.Should().Be(ItemCategory.Tool);
            hammerDef.Capabilities.Should().HaveFlag(ToolCapabilities.Build);
            hammerDef.HarvestTier.Should().Be(expectedTier);

            bool hasRecipe = false;
            foreach (CraftingRecipe rec in s_rules.Recipes.All)
            {
                if (rec.Output.ItemId == hammerId)
                {
                    hasRecipe = true;
                    break;
                }
            }

            hasRecipe.Should().BeTrue($"Builder's Hammer {hammerId} must have a crafting recipe");
        }

        ItemSlot[] tier1Bag = [new ItemSlot(StarterGameCatalog.WoodHammer, 1, 0UL, 120f)];
        s_rules.HasBuildToolForTier(tier1Bag, 0).Should().BeTrue();
        s_rules.HasBuildToolForTier(tier1Bag, 1).Should().BeTrue();
        s_rules.HasBuildToolForTier(tier1Bag, 2).Should().BeFalse();

        // Monster economy drops must all be valid catalog items
        ushort[] monsters =
        [
            WorldActorCatalog.WildSlime,
            WorldActorCatalog.RockGolem,
            WorldActorCatalog.FrostWolf,
            WorldActorCatalog.AshWraith,
            WorldActorCatalog.SkeletonArcher,
            WorldActorCatalog.OrcShaman,
            WorldActorCatalog.CrimsonDemon,
            WorldActorCatalog.OrcWarlord,
            WorldActorCatalog.SlimeKing,
            WorldActorCatalog.ShoreCrab,
            WorldActorCatalog.PiranhaSlime,
            WorldActorCatalog.DriftJelly,
            WorldActorCatalog.AbyssEel,
            WorldActorCatalog.AbyssLeviathan,
        ];
        foreach (ushort m in monsters)
        {
            MonsterArchetypeSpec spec = WorldActorCatalog.GetMonsterSpec(m);
            spec.ArchetypeId.Should().Be(m, $"archetype {m} should resolve to its own spec instead of falling back to WildSlime");
            s_rules.Items.TryGet(spec.DropItemId, out _).Should().BeTrue();
            if (spec.SecondaryDropItemId != 0U)
            {
                s_rules.Items.TryGet(spec.SecondaryDropItemId, out _).Should().BeTrue();
            }

            if (spec.RareDropItemId != 0U)
            {
                s_rules.Items.TryGet(spec.RareDropItemId, out _).Should().BeTrue();
            }
        }
    }
}
