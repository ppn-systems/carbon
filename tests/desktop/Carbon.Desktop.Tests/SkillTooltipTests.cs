// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Progression.Config;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The skill tooltip reads in the item tooltip's order: name, kind, numbers, next step, hint.</summary>
[Collection("GameText")]
public sealed class SkillTooltipTests
{
    [Fact]
    public void Lines_FollowTheItemTooltipsOrder_NameFirstAndSummaryLast()
    {
        ProgressionConfig progression = ProgressionConfig.LoadShippedDefaults();
        SkillDefinition skill = SkillBookCatalog.Embedded.All.ToArray().First(static s => !s.IsPassive && s.ProcEffectKey is { Length: > 0 });
        SkillTooltipBuilder tooltip = new();

        tooltip.Update(skill, 1, 200f, 100f, SkillNeeds.Of(skill, 1, progression)).Should().BeTrue();

        tooltip.Lines.Should().HaveCount(11, "name, kind, six facts, two of the next rank and the summary");
        tooltip.Lines[0].Text.Should().Be(GameText.Get("skill." + skill.Code + ".name"));
        tooltip.Lines[0].FontRole.Should().Be(GameFontRole.Ui);
        tooltip.Lines[1].Text.Should().Be(GameText.Format("hud.skills.tip_kind_active", new TextArg("rank", 1), new TextArg("max", skill.MaxRank)));
        tooltip.Lines[1].Color.Should().Be(UiPalette.TextMuted);
        tooltip.Lines[2].FontRole.Should().Be(GameFontRole.Numeric);
        tooltip.Lines[^1].Text.Should().Be(GameText.Get("skill." + skill.Code + ".summary"));
        tooltip.Lines[^1].Color.Should().Be(UiPalette.TextMuted);
    }

    [Fact]
    public void Lines_AreBuiltOncePerHover_AndAgainWhenTheRankChanges()
    {
        ProgressionConfig progression = ProgressionConfig.LoadShippedDefaults();
        SkillDefinition skill = SkillBookCatalog.Embedded.All[0];
        SkillTooltipBuilder tooltip = new();
        _ = tooltip.Update(skill, 1, 200f, 100f, SkillNeeds.Of(skill, 1, progression));

        tooltip.Update(skill, 1, 200f, 100f, SkillNeeds.Of(skill, 1, progression)).Should().BeFalse("an unchanged hover builds no string");
        tooltip.Update(skill, 2, 200f, 100f, SkillNeeds.Of(skill, 2, progression)).Should().BeTrue();
    }
}
