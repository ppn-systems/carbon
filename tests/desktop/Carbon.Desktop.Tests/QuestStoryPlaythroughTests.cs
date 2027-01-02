// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.App.Hud.Activities.Quests;
using Carbon.App.Hud.Activities.Quests.Story;
using Carbon.Contracts.Common;
using Carbon.Host.Tests;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// ADR-223 D6: the chain played with real hand-ins, once for each answer to every choice; the letter after the first Ember
/// and the ending are the ones for those answers.
/// </summary>
[Collection(GameTextGroup.Name)]
public sealed class QuestStoryPlaythroughTests
{
    private const ulong Conn = QuestWorldFixture.Conn;

    [Theory]
    [InlineData((byte)1)]
    [InlineData((byte)2)]
    public void WholeChain_ThenTheLetters_AreTheOnesForTheAnswers(byte answer)
    {
        QuestWorldFixture f = new();
        QuestCatalog chain = QuestCatalog.Embedded;
        QuestDefinition after = chain[chain.IndexOf("mastery_gem")];

        for (int i = 0; i < chain.Count; i++)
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

        QuestScenePage ending = QuestScenes.Read(QuestScenes.Ending, in answers).Single();
        ending.TextKey.Should().Be("scene.ending.1.text");
        ending.More.Should().Be(
            $"scene.ending.2.text.first_ember_{answer} scene.ending.3.text.confession_{answer} " +
            $"scene.ending.4.text.embers_{answer} scene.ending.5.text.root_fire_{answer} scene.ending.6.text");
    }

    [Fact]
    public void Ending_ReadsEveryRoadOfTheFourChoices()
    {
        for (int road = 0; road < 16; road++)
        {
            byte ember = Answer(road, 0), confession = Answer(road, 1), embers = Answer(road, 2), root = Answer(road, 3);

            QuestScenePage ending = QuestScenes.Read(QuestScenes.Ending, new QuestAnswers(ember, confession, embers, root)).Single();

            ending.More.Should().Be(
                $"scene.ending.2.text.first_ember_{ember} scene.ending.3.text.confession_{confession} " +
                $"scene.ending.4.text.embers_{embers} scene.ending.5.text.root_fire_{root} scene.ending.6.text");
        }

        static byte Answer(int road, int choice) => (byte)(((road >> choice) & 1) + 1);
    }

    [Fact]
    public void MasteryGemLetter_OfAHeroWithNoSavedAnswer_IsThePlainOne()
    {
        QuestCatalog chain = QuestCatalog.Embedded;

        QuestLetter.Keys(chain[chain.IndexOf("mastery_gem")], QuestLetterPart.Text, current: true, namesHorn: false, default)
            .Words.Should().Be("quest.mastery_gem.text");
    }
}
