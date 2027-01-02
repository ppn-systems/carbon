// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Achievements;
using Carbon.Contracts.Common;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// ADR-107, ADR-223: a scripted player finishes the whole chain in order. In chapters 1 to 5 each deed is done through the
/// world's own calls. In chapters 6 to 10 talking and killing are, and every other deed is announced where the features
/// announce it; each of those roads is covered beside its feature.
/// </summary>
public sealed class QuestPlaythroughTests(ITestOutputHelper output)
{
    private const ulong Conn = QuestWorldFixture.Conn;

    [Theory]
    [InlineData((byte)1)]
    [InlineData((byte)2)]
    public async Task WholeChain_PlayedInOrder_IsOverAndKeepsTheAnswer(byte answer)
    {
        QuestWorldFixture f = new();
        AchievementProbe achievements = new();
        f.World.Shared.Achievements.Set(achievements.Ledger);
        achievements.Ledger.OnPlayerEntered(Conn, f.Hero.SourceCharacter.Id, "Quester", 1UL);
        await achievements.Storage.WaitForLoadsAsync();
        QuestCatalog chain = QuestCatalog.Embedded;
        f.Quest.Accepted.Should().BeTrue("the first quest is taken on entering the game");

        for (int i = 0; i < chain.Count; i++)
        {
            QuestDefinition quest = chain[i];
            output.WriteLine($"{i} {quest.Id} power={f.Hero.Power}");
            f.Quest.Completed.Should().Be(i);
            if (i > 0)
            {
                f.World.TryAcceptQuest(Conn).Should().Be(OpStatus.Ok, quest.Id);
                f.Step(1);
            }

            ulong npc = 0UL;
            f.ClearBag();
            QuestScript.Do(f, quest, ref npc);

            if (quest.Kind != QuestGoalKind.Talk)
            {
                f.Quest.Progress.Should().Be(quest.Count, quest.Id);
            }

            f.ClearBag();
            byte given = quest.Choice == QuestChoice.None ? QuestAnswers.NotAnswered : answer;
            f.World.TryTurnInQuest(Conn, npc, given).Should().Be(OpStatus.Ok, quest.Id);
            f.Step(1);
        }

        f.Quest.Completed.Should().Be(chain.Count);
        f.World.TryAcceptQuest(Conn).Should().Be(OpStatus.NotFound, "the story is told");
        foreach (QuestChoice choice in Enumerable.Range(0, chain.Count).Select(i => chain[i].Choice).Where(static c => c != QuestChoice.None))
        {
            f.Quest.Answers.Of(choice).Should().Be(answer, choice.ToString());
        }

        (string earned, string refused) = answer == 1 ? ("fire_keeper", "fire_returner") : ("fire_returner", "fire_keeper");
        achievements.Ledger.SelectTitle(Conn, refused);
        achievements.Statuses[^1].Result.Should().Be(AchievementResult.NotEarned);
        achievements.Ledger.SelectTitle(Conn, earned);
        achievements.Statuses[^1].Result.Should().Be(AchievementResult.Ok);
    }
}
