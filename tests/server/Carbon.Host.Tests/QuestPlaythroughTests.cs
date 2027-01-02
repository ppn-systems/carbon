// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Creatures;
using Carbon.Maps.Biomes;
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
    public void WholeChain_PlayedInOrderWithEitherAnswer_IsOver(byte answer)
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
                Do(f, quest, ref npc);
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
        f.World.TryAcceptQuest(Conn).Should().Be(OpStatus.NotFound, "the story is told");
        foreach (QuestChoice choice in Enumerable.Range(0, chain.Count).Select(i => chain[i].Choice).Where(static c => c != QuestChoice.None))
        {
            f.Quest.Answers.Of(choice).Should().Be(answer, choice.ToString());
        }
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

    private const ushort CopperSwordRecipe = 31;

    private static ushort Archetype(string code) => code switch
    {
        "wild_slime" => 101,
        "skeleton_archer" => 105,
        "thornback_boar" => 118,
        "blood_bat" => 141,
        _ => throw new InvalidOperationException($"no archetype for '{code}'"),
    };

    private static void Do(QuestWorldFixture f, QuestDefinition quest, ref ulong npc)
    {
        switch (quest.Id)
        {
            case "first_wood":
                f.Give("wood_log", quest.Count);
                f.World.TryMoveInventorySlot(Conn, 3, 20, 0).Should().Be(OpStatus.Ok);
                break;
            case "first_blade":
                f.Give("wood_plank", 3);
                f.Give("plant_fiber", 2);
                f.Craft(62).Should().Be(OpStatus.Ok);
                break;
            case "first_hunt":
            case "boar_trouble":
            case "bone_hunt":
                for (int i = 0; i < quest.Count; i++)
                {
                    f.Kill(Archetype(quest.Target));
                }

                break;
            case "first_fire":
                f.Give("wood_log", 4);
                f.Build(StructureKind.Campfire, -2, 0);
                break;
            case "first_bed":
                f.Give("wood_plank", 30);
                f.World.Chunks.Buildings.ForcePlaceStructure(f.X - 1, f.Y, StructureKind.WoodFloor);
                f.World.Chunks.Buildings.ForcePlaceStructure(f.X - 1, f.Y + 1, StructureKind.WoodFloor);
                f.Build(StructureKind.WoodBed, -1, 0);
                break;
            case "first_night":
                f.World.TrySetResting(Conn, rest: true).Should().Be(OpStatus.Ok);
                f.World.TrySetResting(Conn, rest: false).Should().Be(OpStatus.Ok);
                break;
            case "workshop":
                f.Give("wood_log", 6);
                f.Build(StructureKind.Workbench, 0, 2);
                break;
            case "stone_tools":
                f.Give("wood_plank", 3);
                f.Give("stone_chunk", 6);
                f.Give("rope", 1);
                f.Craft(13).Should().Be(OpStatus.Ok);
                break;
            case "storage":
                f.Give("wood_plank", 6);
                f.Build(StructureKind.WoodChest, -1, -2);
                break;
            case "sharpen":
                f.World.Chunks.Buildings.ForcePlaceStructure(f.X + 1, f.Y + 1, StructureKind.ForgeAnvil);
                f.Hero.Wallet.TryCredit(Carbon.Economy.Currency.CurrencyKind.Gold, 10_000L, Carbon.Economy.Currency.CurrencyReason.Quest, 0UL);
                f.Give("stone_chunk", 99);
                f.Give("iron_ingot", 30);
                f.Give("copper_ingot", 30);
                f.Give("wood_plank", 30);
                for (uint attempt = 0; attempt < 10U && f.Quest.Progress < quest.Count; attempt++)
                {
                    f.World.TryEnhanceInventoryItem(Conn, 0, 0);
                    f.Step(1);
                }

                break;
            case "meet_elder":
            case "report_elder":
                npc = f.SpawnNpc(215);
                break;
            case "meet_smith":
            case "bones_badge":
                npc = f.SpawnNpc(204);
                break;
            case "first_catch":
                for (int i = 0; i < quest.Count; i++)
                {
                    f.Fish();
                }

                break;
            case "deep_forest":
            case "into_dark":
                f.WalkInto(Enum.Parse<BiomeKind>(quest.Target));
                break;
            case "iron_seam":
                f.Give("iron_ore", quest.Count);
                f.World.TryMoveInventorySlot(Conn, 3, 20, 0).Should().Be(OpStatus.Ok);
                break;
            case "alchemist":
                f.World.Chunks.Buildings.ForcePlaceStructure(f.X + 1, f.Y - 1, StructureKind.AlchemyBench);
                for (int i = 0; i < 2; i++)
                {
                    f.Give("berry_herb", 2);
                    f.Give("slime_gel", 1);
                    f.Give("bone_dust", 2);
                    f.Craft(48).Should().Be(OpStatus.Ok);
                }

                break;
            case "forged_blade":
                f.World.Chunks.Buildings.ForcePlaceStructure(f.X + 1, f.Y + 1, StructureKind.ForgeAnvil);
                f.Give("copper_ingot", 3);
                f.Give("wood_plank", 1);
                f.Craft(CopperSwordRecipe).Should().Be(OpStatus.Ok);
                break;
            case "keeper_words":
                npc = f.SpawnNpc(203);
                break;
            case "board_work":
                // The road from a paid contract is covered beside the board.
                WorldProbe.PlayerDeeds(f.World)(f.Hero, PlayerDeed.Bounty, 0U, 1);
                break;
            case "first_boss":
                f.Kill(114);
                break;
            default:
                throw new InvalidOperationException($"the script does not know quest '{quest.Id}'");
        }

        f.Step(2);
    }
}
