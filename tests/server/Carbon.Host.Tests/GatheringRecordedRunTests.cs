// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Application.World.Loot;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Economy.Config;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;
using Carbon.Economy.Loot;
using static Carbon.Host.Tests.GatheringRun;

namespace Carbon.Host.Tests;

/// <summary>
/// One run over everything that is gathered and everything that lies on the ground (prompt 273), written down step by step
/// and compared with <c>Recordings/gathering.txt</c>. A change of the code's shape leaves the text as it is. To write it
/// again after a change of behaviour, set <c>CARBON_GATHER_RUN_OUT</c> to a file and copy the file over it.
/// </summary>
public sealed class GatheringRecordedRunTests
{
    [Fact]
    public async Task RecordedRun_OfGatheringAndGroundLoot_WritesTheSameAsBefore()
    {
        string text = Gathering() + Variants() + Creative() + Refusals() + Ground() + Pet() + await PartyGoldAsync().ConfigureAwait(true);
        if (Environment.GetEnvironmentVariable("CARBON_GATHER_RUN_OUT") is { Length: > 0 } path)
        {
            await File.WriteAllTextAsync(path, text).ConfigureAwait(true);
        }

        string[] expected = (await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Recordings", "gathering.txt")).ConfigureAwait(true))
            .ReplaceLineEndings("\n").Split('\n');
        string[] actual = text.Split('\n');
        for (int i = 0; i < Math.Min(expected.Length, actual.Length); i++)
        {
            actual[i].Should().Be(expected[i], $"line {i + 1} of the recorded run");
        }

        actual.Should().HaveCount(expected.Length);
    }

    private static string ToolFor(MapPropKind kind) =>
        MapProp.CategoryOf(kind) == PropCategory.Mineral ? "emberite_pickaxe" : "iron_axe";

    private static IEnumerable<MapPropKind> HarvestKinds() =>
        Enum.GetValues<MapPropKind>().Where(k => PropHarvestTable.LoadEmbedded().TryGet(k, out _));

    // Every kind of the harvest table and every stage of a tree, by the swing of the tick and by the harvest key.
    private static string Gathering()
    {
        GatheringRun run = new();
        foreach (MapPropKind kind in HarvestKinds())
        {
            Break(run, kind, TreeGrowthStage.Mature, ToolFor(kind));
        }

        foreach (MapPropKind tree in (MapPropKind[])[MapPropKind.OakTree, MapPropKind.PineTree, MapPropKind.PalmTree])
        {
            foreach (TreeGrowthStage stage in (TreeGrowthStage[])[TreeGrowthStage.Stump, TreeGrowthStage.Sapling, TreeGrowthStage.Young])
            {
                Break(run, tree, stage, "iron_axe");
            }
        }

        // A stump dug by hand and by a pickaxe, then the felled tree again on other ground, for other rolls.
        Break(run, MapPropKind.BirchTree, TreeGrowthStage.Stump, null);
        Break(run, MapPropKind.WillowTree, TreeGrowthStage.Stump, "stone_pickaxe");
        for (int i = 0; i < 3; i++)
        {
            Break(run, MapPropKind.PalmTree, TreeGrowthStage.Mature, "iron_axe");
        }

        return run.Text;
    }

    private static void Break(GatheringRun run, MapPropKind kind, TreeGrowthStage stage, string? tool, Action<GatheringRun>? prepare = null)
    {
        foreach (bool byKey in (bool[])[false, true])
        {
            (int x, int y) = run.NextSpot();
            run.Lay(kind, x, y, stage);
            run.Approach(x, y);
            run.Hold(tool);
            prepare?.Invoke(run);
            run.Line($"-- {kind} {stage} with {tool} by {(byKey ? "the key" : "the swing")}");
            if (byKey)
            {
                run.Harvest(x, y);
            }
            else
            {
                run.Swing(x, y);
            }
        }
    }

    private static readonly (MapPropKind Kind, TreeGrowthStage Stage)[] s_variantProps =
    [
        (MapPropKind.OakTree, TreeGrowthStage.Mature), (MapPropKind.OakTree, TreeGrowthStage.Stump), (MapPropKind.PalmTree, TreeGrowthStage.Mature),
        (MapPropKind.Boulder, TreeGrowthStage.Mature), (MapPropKind.Bush, TreeGrowthStage.Mature), (MapPropKind.GoldVein, TreeGrowthStage.Mature),
    ];

    private static string Variants()
    {
        GatheringRun run = new();
        Each("yield lines", r =>
        {
            EnchantProfile lines = default;
            lines.Add(EnchantEffect.BonusYieldChancePercent, 60f);
            lines.Add(EnchantEffect.RareFindChancePercent, 60f);
            r.Hero.SetEnchants(in lines);
        });
        EnchantProfile none = default;
        run.Hero.SetEnchants(in none);

        Each("blessing", r => Status(r).Apply(r.Hero.Entity, "shrine_bounty", StatusSource.None, durationSeconds: 3_600f).Should().BeTrue());
        _ = Status(run).RemoveByKey(run.Hero.Entity, "shrine_bounty");

        Each("mastery", r =>
        {
            r.Hero.Progression.SetSkillRank(SkillCatalog.AxeMasteryId, 5);
            r.Hero.Progression.SetSkillRank(SkillCatalog.PickaxeMasteryId, 5);
        });
        return run.Text;

        void Each(string name, Action<GatheringRun> prepare)
        {
            run.Line($"#### {name}");
            foreach ((MapPropKind kind, TreeGrowthStage stage) in s_variantProps)
            {
                Break(run, kind, stage, ToolFor(kind), prepare);
            }
        }
    }

    private static StatusEffectService Status(GatheringRun run) =>
        (StatusEffectService)run.World.GetType().GetField("_statusEffects", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(run.World)!;

    private static string Creative()
    {
        GatheringRun run = new(creative: true);
        run.Line("#### creative");
        foreach ((MapPropKind kind, TreeGrowthStage stage) in s_variantProps)
        {
            Break(run, kind, stage, null);
        }

        Break(run, MapPropKind.OakTree, TreeGrowthStage.Sapling, "iron_axe");
        return run.Text;
    }

    // What resists, what lies out of the aim, what stands behind, and what cannot be broken.
    private static string Refusals()
    {
        GatheringRun run = new();
        run.Line("#### refusals");
        foreach (string? tool in (string?[])[null, "wood_axe", "stone_pickaxe", "iron_sword"])
        {
            Break(run, MapPropKind.IronVein, TreeGrowthStage.Mature, tool);
        }

        Break(run, MapPropKind.PineTree, TreeGrowthStage.Mature, null);
        Break(run, MapPropKind.OakTree, TreeGrowthStage.Mature, "iron_sword");
        Break(run, MapPropKind.OakTree, TreeGrowthStage.Mature, "stone_pickaxe");
        Break(run, MapPropKind.AncientShrine, TreeGrowthStage.Mature, "iron_axe");

        // Aimed at bare ground: the probes ahead find the bush, and a vein that resists.
        foreach ((MapPropKind kind, string tool) in ((MapPropKind, string)[])[(MapPropKind.Bush, "iron_axe"), (MapPropKind.IronVein, "iron_axe")])
        {
            (int x, int y) = run.NextSpot();
            run.Lay(kind, x, y);
            run.Approach(x, y);
            run.Hold(tool);
            run.Line($"-- aimed past {kind}");
            run.Swing(x, y, Centre(x, y) + new Vector2(64f, 0f), swings: 6);
        }

        (int wx, int wy) = run.NextSpot();
        run.World.Chunks.Buildings.ForcePlaceStructure(wx, wy, StructureKind.StoneWall);
        run.Approach(wx, wy);
        run.Hold("iron_axe");
        run.Line("-- a wall");
        run.Swing(wx, wy, swings: 3);
        run.Line($"wall {(run.World.Chunks.Buildings.TryGetStructure(wx, wy, out StructureTile wall) ? wall.Destructibility.CurrentDurability : -1f)}");
        return run.Text;
    }

    private static string Ground()
    {
        GatheringRun run = new();
        run.Line("#### ground");
        GroundLootService loot = run.World.GroundLoot;
        ulong now = run.World.CurrentTick;
        GroundLootConfig rules = new();

        // Merging: beside, too far, past the stack size, into a claimed stack and into a pile of coins.
        Vector2 at = Centre(run.BaseX + 10, run.BaseY + 6);
        ItemSlot wood = Stack("wood_log", 40);
        ItemSlot more = Stack("wood_log", 20);
        loot.Spawn(at, in wood);
        loot.Spawn(at + new Vector2(10f, 0f), in more);
        loot.Spawn(at + new Vector2(60f, 0f), in more);
        ItemSlot many = Stack("wood_log", 90);
        loot.Spawn(at + new Vector2(10f, 4f), in many, fromProp: true);
        run.Note("merged");
        LootClaim claim = LootClaim.ForKill(rules, run.Hero.SourceCharacter.Id, run.Hero.Session.PlayerNetworkId, now, 30);
        ItemSlot claimedWood = Stack("wood_log", 3);
        loot.SpawnClaimed(at + new Vector2(0f, 100f), in claimedWood, in claim);
        loot.Spawn(at + new Vector2(0f, 100f), in more);
        loot.SpawnCurrency(at + new Vector2(0f, 200f), CurrencyKind.Gold, 75L, in claim);
        loot.Spawn(at + new Vector2(0f, 200f), in more);
        run.Note("claimed stacks take nothing in");
        run.Step(3);
        run.Note("replicated");

        // A crowd: more stacks around one point than the buffers hold.
        Vector2 crowd = at + new Vector2(300f, 0f);
        for (int i = 0; i < 70; i++)
        {
            ItemSlot one = new(Id("stone_chunk"), 1);
            loot.SpawnClaimed(crowd + new Vector2(i % 10, i / 10), in one, in claim);
        }

        ItemSlot chunk = Stack("stone_chunk", 2);
        loot.Spawn(crowd, in chunk);
        loot.Spawn(crowd, in chunk);
        run.Note("crowd");
        run.Move(crowd);
        run.Step(20);
        run.Note("crowd collected");

        // A thrown stack: not sucked back until the thrower has walked away.
        Vector2 home = Centre(run.BaseX + 10, run.BaseY + 16);
        run.Move(home);
        run.Hold("wood_log");
        run.Hero.Inventory.SetSlot(0, Stack("wood_log", 7));
        run.Line($"drop {run.World.TryDropInventoryItem(Conn, 0, 5)}");
        run.Step(20);
        run.Note("thrown, standing");
        run.Move(home + new Vector2(60f, 0f));
        run.Step(3);
        run.Note("walked away");
        run.Move(home);
        run.Step(20);
        run.Note("walked back");

        // A full bag, then room for part of a stack.
        run.Move(home + new Vector2(0f, 200f));
        run.Hold(null);
        for (int i = 0; i < run.Hero.Inventory.Capacity; i++)
        {
            run.Hero.Inventory.SetSlot(i, Stack("iron_sword"));
        }

        ItemSlot twenty = Stack("wood_log", 20);
        loot.Spawn(run.Position, in twenty);
        run.Step(20);
        run.Note("full bag");
        int slot = run.Hero.Inventory.Capacity - 1;
        run.Hero.Inventory.SetSlot(slot, Stack("wood_log", 94));
        run.Step(3);
        run.Note("room for some");
        run.Hero.Inventory.SetSlot(slot, ItemSlot.Empty);
        run.Step(3);
        run.Note("room for the rest");

        // Gold: a pile alone, one a stranger's kill left, and one that lies past its protection.
        run.Move(home + new Vector2(200f, 200f));
        loot.SpawnCurrency(run.Position, CurrencyKind.Gold, 120L, in claim);
        LootClaim stranger = LootClaim.ForKill(rules, Guid.Parse("00000000-0000-0000-0000-000000000999"), 77UL, run.World.CurrentTick, 30);
        loot.SpawnCurrency(run.Position, CurrencyKind.Diamond, 4L, in stranger);
        run.Step(20);
        run.Note("gold");
        run.Step((rules.OwnerProtectionSeconds * 30) + 30);
        run.Note("protection over");
        run.Move(home + new Vector2(600f, 0f));
        run.Step(rules.KillLootLifetimeSeconds * 30);
        run.Note("expired");
        return run.Text;
    }

    private static string Pet()
    {
        GatheringRun run = new();
        run.Line("#### pet");
        run.Hero.Pets.TryAdd(101).Should().BeTrue();
        run.Hero.Pets.TryChoose(run.Hero.Pets.Count - 1).Should().BeTrue();
        WorldProbe.SetPet(run.Hero.Pets.Active!, level: 30);
        run.Step(5);
        Vector2 at = run.Position;
        LootClaim claim = LootClaim.ForKill(
            new GroundLootConfig(), run.Hero.SourceCharacter.Id, run.Hero.Session.PlayerNetworkId, run.World.CurrentTick, 30);
        ItemSlot one = Stack("wood_log", 3);
        run.World.GroundLoot.SpawnClaimed(at + new Vector2(70f, 0f), in one, in claim);
        run.World.GroundLoot.SpawnClaimed(at + new Vector2(0f, 80f), in one, in claim);
        run.World.GroundLoot.Spawn(at + new Vector2(-70f, 0f), in one);
        run.Note("dropped about");
        run.Step(90);
        run.Note("fetched");
        return run.Text;
    }

    private static async Task<string> PartyGoldAsync()
    {
        using PartyFixture party = await PartyFixture.CreateAsync().ConfigureAwait(true);
        ulong[] members = await party.PartyAsync("Ann", "Bob").ConfigureAwait(true);
        party.PickUpGold(members[0], 100L);
        long ann = party.Game.Player(members[0]).Wallet.Gold;
        long bob = party.Game.Player(members[1]).Wallet.Gold;
        return $"#### party gold\nann {ann} bob {bob}\n";
    }
}
