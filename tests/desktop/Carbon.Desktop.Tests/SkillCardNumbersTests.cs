// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Character.Skills;
using System;
using System.Linq;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Character;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A skill card shows the damage and the effect chance the server strikes with.</summary>
[Collection("GameText")]
public sealed class SkillCardNumbersTests
{
    private static readonly ProgressionConfig s_progression = ProgressionConfig.LoadShippedDefaults();

    [Theory]
    [InlineData(SkillCatalog.UnarmedMasteryId, null)]
    [InlineData(SkillCatalog.BladeMasteryId, "wood_sword")]
    [InlineData(SkillCatalog.AxeMasteryId, "wood_axe")]
    [InlineData(SkillCatalog.PickaxeMasteryId, "wood_pickaxe")]
    [InlineData(SkillCatalog.ArcaneFocusId, "arcane_staff")]
    [InlineData(SkillCatalog.BowMasteryId, "hunting_bow")]
    public void MasteryCard_EveryRank_ShowsTheDamageTheServerGives(ushort skillId, string? weapon)
    {
        GameEconomy economy = GameEconomy.LoadFromDirectory(RepositoryPaths.ConfigDirectory);
        SkillDefinition skill = SkillBookCatalog.Embedded.All.ToArray().Single(s => s.Id == skillId);
        ItemSlot held = weapon is null ? ItemSlot.Empty : new ItemSlot(economy.Items.ResolveId(weapon), 1);
        SkillTooltipBuilder tooltip = new();

        for (byte rank = 1; rank <= skill.MaxRank; rank++)
        {
            int shown = SkillFacts.MasteryBonusPercent(skill, rank);
            shown.Should().Be(ServerBonusPercent(economy.ItemRules, held, skillId, rank), "rank {0}", rank);

            _ = tooltip.Update(skill, rank, 200f, 100f, SkillNeeds.Of(skill, rank, s_progression));
            string line = tooltip.Lines.Select(l => l.Text).First(l => l.StartsWith(GameText.Get("hud.skills.fact_damage"), StringComparison.Ordinal));
            line.Should().Contain($"+{shown}%");
            if (rank < skill.MaxRank)
            {
                int next = ServerBonusPercent(economy.ItemRules, held, skillId, (byte)(rank + 1));
                line.Should().EndWith($"+{next}%", "the next rank at rank {0}", rank);
            }
        }
    }

    [Theory]
    [InlineData(1, 45)]
    [InlineData(3, 60)]
    [InlineData(6, 75)]
    public void ProcLine_HigherVisualTiers_ShowsTheRaisedChance(byte rank, int percent)
    {
        SkillDefinition skill = SkillBookCatalog.Embedded.All.ToArray().Single(s => s.Code == "whirlwind");
        SkillTooltipBuilder tooltip = new();

        _ = tooltip.Update(skill, rank, 200f, 100f, SkillNeeds.Of(skill, rank, s_progression));

        SkillSpec spec = skill.EvaluateRank(rank);
        string effect = GameText.Format(
            "hud.skills.val_effect",
            new TextArg("effect", GameText.Get("status_effects.bleeding.name")),
            new TextArg("chance", percent),
            new TextArg("level", spec.ProcLevel));
        tooltip.Lines.Select(l => l.Text).Should().Contain(l => l.Contains(effect, StringComparison.Ordinal));
    }

    private static int ServerBonusPercent(ItemRules rules, in ItemSlot held, ushort skillId, byte rank)
    {
        CharacterProgressionState progression = new();
        progression.SetSkillRank(skillId, rank);
        float multiplier = skillId is SkillCatalog.ArcaneFocusId or SkillCatalog.BowMasteryId
            && rules.Items.TryGet(held.ItemId, out ItemArchetype? ranged)
                ? SkillMasteryPolicy.EvaluateRanged(ranged, SkillCatalog.Skills, progression).DamageMultiplier
                : SkillMasteryPolicy.EvaluateMelee(rules, SkillCatalog.Skills, in held, progression).DamageMultiplier;
        return (int)MathF.Round((multiplier - 1f) * 100f);
    }
}
