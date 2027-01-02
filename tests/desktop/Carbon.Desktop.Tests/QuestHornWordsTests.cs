// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Activities.Quests;
using Carbon.Items.Catalog;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The boss quest names the horn where there is one (ADR-201).</summary>
[Collection("GameText")]
public sealed class QuestHornWordsTests
{
    [Fact]
    public void BossQuest_WhereAHornCallsTheBoss_SaysSoInBothLanguages()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        QuestDefinition boss = QuestCatalog.Embedded[QuestCatalog.Embedded.IndexOf("together_boss")];
        QuestDefinition hunt = QuestCatalog.Embedded[QuestCatalog.Embedded.IndexOf("together_outpost")];

        QuestWords.NamesHorn(boss, rules).Should().BeTrue();
        QuestWords.NamesHorn(hunt, rules).Should().BeFalse();

        string previous = GameText.Current.Language;
        try
        {
            foreach ((string language, string horn) in new[] { ("en", "Titan Horn"), ("vi", "Tù Và Gọi Trùm") })
            {
                GameText.Current.SetLanguage(language).Should().BeTrue();
                GameText.Get(QuestWords.GoalKey(boss.Id, namesHorn: true)).Should().Contain(horn);
                GameText.Get(QuestLetter.Keys(boss, QuestLetterPart.Text, current: true, namesHorn: true, default).Words!).Should().Contain(horn);
                GameText.Get(QuestWords.GoalKey(boss.Id, namesHorn: false)).Should().NotContain(horn);
            }
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }
}
