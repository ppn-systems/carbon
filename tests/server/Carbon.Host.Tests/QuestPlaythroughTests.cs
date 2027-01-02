// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures;
using Carbon.Progression.Actors;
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
    public void WholeChain_PlayedInOrder_IsOverAndKeepsTheAnswer(byte answer)
    {
        QuestWorldFixture f = new();
        QuestCatalog chain = QuestCatalog.Embedded;
        const int firstChapters = 25;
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
            if (i < firstChapters)
            {
                QuestScript.Do(f, quest, ref npc);
            }
            else
            {
                Report(f, quest, ref npc);
            }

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
        f.Quest.Answers.FirstEmber.Should().Be(answer, "the letters after the first Ember are picked by it");
        f.World.TryAcceptQuest(Conn).Should().Be(OpStatus.NotFound, "the story is told");
    }

    // Chapters 6 to 10: the deed as the feature that sees it announces it.
    private static void Report(QuestWorldFixture f, QuestDefinition quest, ref ulong npc)
    {
        if (quest.Kind == QuestGoalKind.Talk)
        {
            NpcCatalog.Embedded.TryGetByCode(quest.Target, out NpcArchetypeSpec person).Should().BeTrue();
            npc = f.SpawnNpc(person.ArchetypeId);
            f.Step(2);
            return;
        }

        CreatureContent creatures = CreatureContent.LoadDefault();
        uint boss = quest.Kind == QuestGoalKind.Boss ? creatures.Catalog.GetDefinition(creatures.Catalog.GetIndex(quest.Target)).ArchetypeId : 0U;
        uint target = quest.Kind switch
        {
            QuestGoalKind.Boss => boss,
            QuestGoalKind.Craft => f.Id(quest.Target),
            QuestGoalKind.Build => (uint)Enum.Parse<StructureKind>(quest.Target),
            QuestGoalKind.Sleep => quest.Target == QuestGoalRules.InnTarget ? QuestGoalRules.InnBed : 0U,
            QuestGoalKind.None or QuestGoalKind.Kill or QuestGoalKind.Gather or QuestGoalKind.Reach or QuestGoalKind.Talk or
            QuestGoalKind.Fish or QuestGoalKind.Enhance or QuestGoalKind.TowerFloor or QuestGoalKind.RiftTier or
            QuestGoalKind.WorldBoss or QuestGoalKind.Socket or QuestGoalKind.Harvest or QuestGoalKind.Tame or
            QuestGoalKind.Outpost or QuestGoalKind.Treasure or QuestGoalKind.Bounty or QuestGoalKind.SeaChest or _ => 0U,
        };
        PlayerDeed deed = Enum.GetValues<PlayerDeed>().First(d => QuestGoalRules.Counts(quest.Kind, d, target, target, targetIsBoss: true));
        Action<PlayerState, PlayerDeed, uint, int> announce = WorldProbe.PlayerDeeds(f.World);
        if (QuestGoalRules.IsHeight(quest.Kind))
        {
            announce(f.Hero, deed, target, quest.Count);
        }
        else
        {
            for (int done = 0; done < quest.Count; done++)
            {
                announce(f.Hero, deed, target, 1);
            }
        }

        f.Step(2);
    }
}
