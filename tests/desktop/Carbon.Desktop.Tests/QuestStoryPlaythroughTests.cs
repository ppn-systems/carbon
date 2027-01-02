// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.Activities.Quests;
using Carbon.Contracts.Common;
using Carbon.Host.Tests;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// ADR-223 D6: the five chapters played with real hand-ins, once for each answer to the first Ember, and the letter that
/// comes after is the one for that answer.
/// </summary>
[Collection(GameTextGroup.Name)]
public sealed class QuestStoryPlaythroughTests
{
    private const ulong Conn = QuestWorldFixture.Conn;

    [Theory]
    [InlineData((byte)1)]
    [InlineData((byte)2)]
    public void FiveChapters_ThenTheLetterAfter_IsTheOneForTheAnswer(byte answer)
    {
        QuestWorldFixture f = new();
        QuestCatalog chain = QuestCatalog.Embedded;
        QuestDefinition after = chain[chain.IndexOf("mastery_gem")];

        for (int i = 0; i < chain.IndexOf(after.Id); i++)
        {
            QuestDefinition quest = chain[i];
            if (i > 0)
            {
                f.World.TryAcceptQuest(Conn).Should().Be(OpStatus.Ok, quest.Id);
                f.Step(1);
            }

            ulong npc = 0UL;
            f.ClearBag();
            QuestScript.Do(f, quest, ref npc);
            f.ClearBag();
            byte given = quest.Choice == QuestChoice.None ? QuestAnswers.NotAnswered : answer;
            f.World.TryTurnInQuest(Conn, npc, given).Should().Be(OpStatus.Ok, quest.Id);
            f.Step(1);
        }

        QuestAnswers answers = f.Quest.Answers;
        QuestLetter.Keys(after, QuestLetterPart.Text, current: true, namesHorn: false, in answers)
            .Words.Should().Be($"quest.mastery_gem.text.first_ember_{answer}");
    }
}
