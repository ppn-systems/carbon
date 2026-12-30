// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Codex.Bestiary;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Graphics.Batching.Common;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a creature of the codex tells, and where its page puts it (prompt 319).</summary>
[Collection("GameText")]
public sealed class CodexCreatureTests
{
    [Theory]
    [InlineData(0U, false, "codex.knowledge.values", 5U, 0f)]
    [InlineData(1U, false, "codex.knowledge.values", 4U, 0.1f)]
    [InlineData(4U, false, "codex.knowledge.values", 1U, 0.4f)]
    [InlineData(5U, false, "codex.knowledge.drops", 5U, 0.5f)]
    [InlineData(9U, false, "codex.knowledge.drops", 1U, 0.9f)]
    [InlineData(10U, false, "codex.knowledge.done", 10U, 1f)]
    [InlineData(30U, false, "codex.knowledge.done", 30U, 1f)]
    [InlineData(0U, true, "codex.knowledge.all", 1U, 0f)]
    [InlineData(1U, true, "codex.knowledge.done", 1U, 1f)]
    public void TheWayOfKnowledge_NamesTheNextStep(uint kills, bool boss, string key, uint count, float share)
    {
        KnowledgeWay way = new(new CodexMonsterKnowledge(kills, boss, Creative: false));

        (way.Key, way.Count).Should().Be((key, count));
        way.Share.Should().BeApproximately(share, 1e-6f);
        GameText.Get(way.Key).Should().NotBe(way.Key);
    }

    [Fact]
    public void TheMarks_ComeFromTheTiers_AndABossHasOne()
    {
        KnowledgeWay way = new(new CodexMonsterKnowledge(0U, Boss: false, Creative: false));
        KnowledgeWay boss = new(new CodexMonsterKnowledge(0U, Boss: true, Creative: false));

        way.Marks.Should().Be(3);
        new[] { way.Mark(0), way.Mark(1), way.Mark(2) }.Should().Equal(0.1f, 0.5f, 1f);
        boss.Marks.Should().Be(1);
        boss.Mark(0).Should().Be(1f);
    }

    [Fact]
    public void ACreatureNeverMet_GivesNoName()
    {
        MonsterDefinition monster = MonsterCompiler.LoadFromJson(File.ReadAllText(RepositoryPaths.ConfigFile("monsters.json"))).GetDefinition(0);

        // The cell's tip and the page both take the name from here.
        CreatureCell.Name(new CreatureStudy(monster, new CodexMonsterKnowledge(0U, Boss: false, Creative: false)))
            .Should().Be(GameText.Get("codex.unknown_entry"));
        CreatureCell.Name(new CreatureStudy(monster, new CodexMonsterKnowledge(1U, Boss: false, Creative: false)))
            .Should().NotBe(GameText.Get("codex.unknown_entry"));
    }

    [Theory]
    [InlineData(720, 2, CodexBestiaryLayout.StageHeight)]
    [InlineData(720, 13, CodexBestiaryLayout.StageHeight)]
    [InlineData(540, 13, CodexBestiaryLayout.LowStageHeight)]
    public void TheStage_GivesUpHeight_WhenTheDropsWouldLoseTheirRow(int height, int places, float stage)
    {
        CodexBestiaryLayout layout = new(CodexModalLayout.Compute(960, height));

        layout.Stage(places).Height.Should().Be(stage);
        RectangleF drops = layout.Drops(places, new Carbon.Desktop.Ui.Controls.Layout.ScrollRange()).Bounds;
        drops.Height.Should().BeGreaterThanOrEqualTo(ItemCell.Medium);
    }
}
