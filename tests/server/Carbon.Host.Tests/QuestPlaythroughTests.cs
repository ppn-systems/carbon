// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// ADR-107: a scripted player finishes the 25 quests of chapters 1 to 5 in order, doing each deed through the world's own
/// calls. The goals of chapters 6 to 10 are covered beside the feature each one reports from.
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class QuestPlaythroughTests(ITestOutputHelper output)
{
    private const ulong Conn = QuestWorldFixture.Conn;

    [Fact]
    public void FirstFiveChapters_PlayedInOrder_LeaveTheTwentySixthOpen()
    {
        QuestWorldFixture f = new();
        QuestCatalog chain = QuestCatalog.Embedded;
        const int firstChapters = 25;
        f.Quest.Accepted.Should().BeTrue("the first quest is taken on entering the game");

        for (int i = 0; i < firstChapters; i++)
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
            Do(f, quest, ref npc);
            if (quest.Kind != QuestGoalKind.Talk)
            {
                f.Quest.Progress.Should().Be(quest.Count, quest.Id);
            }

            f.World.TryTurnInQuest(Conn, npc).Should().Be(OpStatus.Ok, quest.Id);
            f.Step(1);
        }

        f.Quest.Completed.Should().Be(firstChapters);
        chain[firstChapters].Chapter.Should().Be(6);
        f.World.TryAcceptQuest(Conn).Should().Be(OpStatus.Ok, "the sixth chapter is open");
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
            case "bat_wings":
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
                    f.World.TryEnhanceInventoryItem(Conn, 0, 0, attempt);
                    f.Step(1);
                }

                break;
            case "meet_elder":
            case "report_elder":
                npc = f.SpawnNpc(215);
                break;
            case "meet_smith":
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
            case "stronger":
                // Experience comes from kills; the realm is read after the next one.
                f.Hero.Power = 200_000UL;
                f.Kill(101);
                break;
            case "forged_blade":
                f.World.Chunks.Buildings.ForcePlaceStructure(f.X + 1, f.Y + 1, StructureKind.ForgeAnvil);
                f.Give("copper_ingot", 3);
                f.Give("wood_plank", 1);
                f.Craft(CopperSwordRecipe).Should().Be(OpStatus.Ok);
                break;
            case "supplies":
                f.World.Chunks.Buildings.ForcePlaceStructure(f.X + 1, f.Y - 1, StructureKind.AlchemyBench);
                f.Give("berry_herb", 1);
                f.Give("mana_crystal", 1);
                f.Give("bone_dust", 1);
                f.Craft(49).Should().Be(OpStatus.Ok);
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
