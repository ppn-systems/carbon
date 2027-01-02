// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Progression.Quests;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>
/// The deed of each quest of chapters 1 to 5, done through the world's own calls. The Desktop tests play it too, to read
/// the letters of a character who got there by real hand-ins.
/// </summary>
internal static class QuestScript
{
    private const ulong Conn = QuestWorldFixture.Conn;

    private const ushort CopperSwordRecipe = 31;

    private static ushort Archetype(string code) => code switch
    {
        "wild_slime" => 101,
        "skeleton_archer" => 105,
        "thornback_boar" => 118,
        "blood_bat" => 141,
        _ => throw new InvalidOperationException($"no archetype for '{code}'"),
    };

    public static void Do(QuestWorldFixture f, QuestDefinition quest, ref ulong npc)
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
