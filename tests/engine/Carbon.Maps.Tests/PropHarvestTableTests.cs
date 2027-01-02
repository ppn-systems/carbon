// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class PropHarvestTableTests
{
    private const string Breakable = """
        "oakTree": { "item": "wood_log", "xp": 15 }, "pineTree": { "item": "wood_log", "xp": 15 },
        "snowPine": { "item": "wood_log", "xp": 15 }, "palmTree": { "item": "wood_log", "xp": 15 },
        "birchTree": { "item": "wood_log", "xp": 15 }, "willowTree": { "item": "wood_log", "xp": 15 },
        "acaciaTree": { "item": "wood_log", "xp": 15 }, "cherryBlossomTree": { "item": "wood_log", "xp": 15 },
        "deadTree": { "item": "wood_log", "quantity": 1, "xp": 5 }, "cactus": { "item": "cactus_fiber", "quantity": 2, "xp": 10 },
        "bush": { "item": "berries", "quantity": 2, "xp": 10 }, "copperVein": { "item": "copper_ore", "quantity": 2, "xp": 20 },
        "ironVein": { "item": "iron_ore", "quantity": 2, "xp": 20 }, "goldVein": { "item": "gold_ore", "quantity": 2, "xp": 30 },
        "coalDeposit": { "item": "coal", "quantity": 3, "xp": 15 }, "silverVein": { "item": "silverthorn_ore", "quantity": 2, "xp": 34 },
        "crystalCluster": { "item": "mana_crystal", "quantity": 2, "xp": 28 }, "boulder": { "item": "stone_chunk", "quantity": 3, "xp": 15 }, "crackedWall": { "item": "stone_chunk", "quantity": 2, "xp": 10 }, "greatRock": { "item": "stone_chunk", "quantity": 5, "xp": 30 },
        "basaltPillar": { "item": "stone_chunk", "quantity": 5, "xp": 30 }, "glacialCrystal": { "item": "mana_crystal", "quantity": 2, "xp": 28 },
        "dryBush": { "item": "plant_fiber", "quantity": 2, "xp": 6 }, "duneGrass": { "item": "plant_fiber", "quantity": 1, "xp": 4 },
        "looseStones": { "item": "stone_chunk", "quantity": 1, "xp": 3 }, "fallenBranch": { "item": "wood_log", "quantity": 1, "xp": 3 },
        "emberiteVein": { "item": "emberite_ore", "quantity": 2, "xp": 48 }, "starfallVein": { "item": "starfall_ore", "quantity": 2, "xp": 70 },
        "bonePile": { "item": "bone_shard", "quantity": 1, "xp": 6 }, "cobwebCluster": { "item": "silk_thread", "quantity": 1, "xp": 8 },
        "stalagmiteSpire": { "item": "stone_chunk", "quantity": 3, "xp": 16 },
        "floorSpikeTrap": { "item": "iron_nails", "quantity": 2, "xp": 12 },
        "toxicSporeVent": { "item": "wild_mushroom", "quantity": 1, "xp": 12 },
        "frostRimeTrap": { "item": "stone_chunk", "quantity": 1, "xp": 12 }, "sandBladeTrap": { "item": "iron_nails", "quantity": 2, "xp": 12 },
        "emberVent": { "item": "coal", "quantity": 1, "xp": 12 },
        "glowcapBed": { "item": "lumen_cap", "quantity": 2, "xp": 16 }, "pearlClam": { "item": "black_pearl", "quantity": 1, "xp": 24 },
        "geodeBoulder": { "item": "rough_gem", "quantity": 1, "xp": 30 }, "resonantVein": { "item": "resonant_shard", "quantity": 2, "xp": 34 },
        "slagheartVein": { "item": "slagheart", "quantity": 2, "xp": 48 }
        """;

    private static string Document(string extra) => "{ \"harvest\": { " + Breakable + extra + " } }";

    [Fact]
    public void LoadFromJson_CompleteTable_ResolvesEachEntryAndBonus()
    {
        PropHarvestTable table = PropHarvestTable.LoadFromJson(
            Document(""", "mushroomCluster": { "item": "wild_mushroom", "quantity": 2, "xp": 10, "bonus": { "item": "glowcap", "chance": 0.1, "quantity": 1 } }"""));

        table.TryGet(MapPropKind.MushroomCluster, out PropHarvestRule mushroom).Should().BeTrue();
        mushroom.Should().Be(new PropHarvestRule("wild_mushroom", 2, 10U, "glowcap", 0.1f, 1));
        table.TryGet(MapPropKind.OakTree, out PropHarvestRule oak).Should().BeTrue();
        oak.Quantity.Should().Be(0, "a felled tree's wood comes from the growth stages");
        table.TryGet(MapPropKind.AncientShrine, out _).Should().BeFalse("shrines cannot be broken");
    }

    [Fact]
    public void LoadFromJson_BreakablePropWithoutEntry_IsRejected()
    {
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => PropHarvestTable.LoadFromJson(Document(string.Empty)));

        error.Message.Should().Contain("MushroomCluster");
    }

    [Theory]
    [InlineData(""", "mushroomCluster": { "item": "wild_mushroom", "quantity": 2, "xp": 10 }, "ancientShrine": { "item": "stone_chunk", "quantity": 1, "xp": 1 }""")]
    [InlineData(""", "mushroomCluster": { "item": "wild_mushroom", "quantity": 2, "xp": 10 }, "notAProp": { "item": "stone_chunk", "quantity": 1, "xp": 1 }""")]
    [InlineData(""", "mushroomCluster": { "item": "wild_mushroom", "quantity": 0, "xp": 10 }""")]
    [InlineData(""", "mushroomCluster": { "item": "", "quantity": 2, "xp": 10 }""")]
    [InlineData(""", "mushroomCluster": { "item": "wild_mushroom", "quantity": 2, "xp": 10, "bonus": { "item": "glowcap", "chance": 1.5, "quantity": 1 } }""")]
    public void LoadFromJson_BadEntry_IsRejected(string extra) =>
        Assert.Throws<InvalidDataException>(() => PropHarvestTable.LoadFromJson(Document(extra)));

    [Fact]
    public void LoadFromJson_TreeWithQuantity_IsRejected()
    {
        string json = Document(""", "mushroomCluster": { "item": "wild_mushroom", "quantity": 2, "xp": 10 }""")
            .Replace("\"oakTree\": { \"item\": \"wood_log\", \"xp\": 15 }", "\"oakTree\": { \"item\": \"wood_log\", \"quantity\": 3, \"xp\": 15 }", System.StringComparison.Ordinal);

        Assert.Throws<InvalidDataException>(() => PropHarvestTable.LoadFromJson(json)).Message.Should().Contain("oakTree");
    }
}
