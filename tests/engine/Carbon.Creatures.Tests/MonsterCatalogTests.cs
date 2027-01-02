// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Tests;

public sealed class MonsterCatalogTests
{
    [Fact]
    public void FromJson_ShippedMonstersJson_ContainsRequiredMonstersAndEliteVariant()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();

        string[] required = ["wild_slime", "rock_golem", "frost_wolf", "ash_wraith", "skeleton_archer", "orc_shaman", "crimson_demon", "slime_king", "death_knight"];
        foreach (string id in required)
        {
            catalog.TryGetIndex(id, out _).Should().BeTrue($"'{id}' is a required monster");
        }

        catalog.GetPackId(catalog.GetIndex("death_knight")).Should().Be(
            catalog.GetPackId(catalog.GetIndex("wild_slime")),
            "Death Knight and Wild Slime share the slime pack so they assist each other in combat");

        catalog.TryGetEliteVariant(catalog.GetIndex("wild_slime"), out ushort elite).Should().BeTrue();
        catalog.GetDefinition(elite).Id.Should().Be("slime_king");
        catalog.GetDefinition(elite).IsElite.Should().BeTrue();
    }

    [Fact]
    public void FromJson_ShippedMonstersJson_EveryMonsterHasLootTableVisualKeyAndValidEnums()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        HashSet<string> lootTables = CreatureTestData.LoadLootTableIds();

        foreach (MonsterDefinition def in catalog.Definitions)
        {
            def.LootTableId.Should().NotBeNullOrWhiteSpace();
            lootTables.Should().Contain(def.LootTableId, $"'{def.Id}' must reference an economy loot.json table");
            def.VisualArchetype.Should().NotBeNullOrWhiteSpace("the client picks sprites by visual archetype key");
            def.ArchetypeId.Should().BeInRange(101, 199, "monsters use the WorldActorCatalog monster archetype range");
            def.PreferredBiomes.Should().NotBeEmpty().And.OnlyContain(b => Enum.IsDefined(b));
            def.Attacks.Should().NotBeEmpty().And.OnlyContain(a => Enum.IsDefined(a.Kind) && Enum.IsDefined(a.Shape));
        }
    }

    [Fact]
    public void FromJson_ShippedMonstersJson_UsesEveryAttackKind()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();

        HashSet<AttackKind> kinds = [];
        foreach (AttackProfile profile in catalog.AttackProfiles)
        {
            kinds.Add(profile.Kind);
        }

        kinds.Should().Contain(Enum.GetValues<AttackKind>(), "every attack kind is exercised by shipped data");
    }

    [Fact]
    public void FromJson_UnknownEnumName_ThrowsJsonException()
    {
        string json = CreatureTestData.MonstersJson.Replace("\"kind\": \"Leap\"", "\"kind\": \"Teleport\"", StringComparison.Ordinal);

        Action load = () => MonsterCompiler.LoadFromJson(json);

        load.Should().Throw<InvalidDataException>("attack kinds are parsed by enum name").WithMessage("monsters.json*");
    }

    [Fact]
    public void FromJson_MissingLootTable_ThrowsArgumentException()
    {
        string json = CreatureTestData.MonstersJson.Replace("\"lootTableId\": \"golem\"", "\"lootTableId\": \"\"", StringComparison.Ordinal);

        Action load = () => MonsterCompiler.LoadFromJson(json);

        load.Should().Throw<InvalidDataException>().WithMessage("monsters.json: *rock_golem*lootTableId*");
    }

    [Fact]
    public void FromJson_ShippedMonstersJson_DeclaresBehaviorPerArchetype()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();

        catalog.GetDefinition(catalog.GetIndex("skeleton_archer")).Behavior.Role.Should().Be(MonsterRole.Ranged);
        catalog.GetDefinition(catalog.GetIndex("orc_shaman")).Behavior.Role.Should().Be(MonsterRole.Caster);
        catalog.GetDefinition(catalog.GetIndex("rock_golem")).Behavior.SurroundRadius.Should().BePositive();
        catalog.GetPackId(catalog.GetIndex("wild_slime")).Should().NotBe(0)
            .And.Be(catalog.GetPackId(catalog.GetIndex("slime_king")), "the slime king leads the slime pack");
        catalog.GetPackId(catalog.GetIndex("rock_golem")).Should().NotBe(catalog.GetPackId(catalog.GetIndex("wild_slime")));
        catalog.GetPackId(catalog.GetIndex("crimson_demon")).Should().Be(0, "demons hunt alone");
        catalog.GetPreferredRange(catalog.GetIndex("skeleton_archer")).Should().Be(170f);
    }

    [Theory]
    [InlineData("thornback_boar")]
    [InlineData("moss_warden")]
    [InlineData("bog_lurker")]
    [InlineData("dune_scorpion")]
    [InlineData("shade_panther")]
    [InlineData("bloom_moth")]
    [InlineData("cinder_salamander")]
    public void FromJson_ShippedSignatureMonster_HasAnEliteOnlyAttack(string id)
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();

        catalog.GetDefinition(catalog.GetIndex(id)).Attacks.Should().Contain(
            a => a.RequiredRank >= (byte)MonsterRank.Elite,
            "elite and higher ranks of every biome signature monster get an extra move");
    }

    [Fact]
    public void FromJson_ShippedLandMonsters_LeashWithinPressureBand()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();

        foreach (MonsterDefinition def in catalog.Definitions)
        {
            if (def.IsBoss || def.Habitat is not null || def.Behavior.FleeHealthFraction > 0f)
            {
                continue;
            }

            def.LeashRange.Should().BeLessThanOrEqualTo(420f, $"{def.Id} must not let a player reset a fight only by walking far away");
        }
    }

    [Theory]
    [InlineData("\"surroundRadius\": 20,", "\"surroundRadius\": 40,", "*rock_golem*surroundRadius*")]
    [InlineData("\"preferredRange\": 170,", "\"preferredRange\": 90,", "*skeleton_archer*preferredRange*")]
    [InlineData("\"fleeTicks\": 75,", "\"fleeTicks\": 0,", "*frost_wolf*flee*")]
    [InlineData("\"pack\": \"golem\",", "", "*rock_golem*assistRadius*pack*")]
    public void FromJson_InvalidBehavior_ThrowsArgumentException(string find, string replace, string message)
    {
        string json = CreatureTestData.MonstersJson.Replace(find, replace, StringComparison.Ordinal);
        json.Should().NotBe(CreatureTestData.MonstersJson, "the test must actually mutate the shipped file");

        Action load = () => MonsterCompiler.LoadFromJson(json);

        load.Should().Throw<InvalidDataException>().WithMessage(message);
    }

    [Fact]
    public void FromJson_ShippedSpawningJson_TablesReferenceMonstersThatPreferTheBiome()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        SpawningConfig config = CreatureTestData.LoadSpawning();

        config.SpawnTables.Should().NotBeEmpty();
        config.SpawnTables.Select(t => t.Biome).Should().NotContain([BiomeKind.DeepOcean, BiomeKind.ShallowWater]);
        foreach (SpawnTable table in config.SpawnTables)
        {
            foreach (SpawnTableEntry entry in table.Entries)
            {
                catalog.TryGetIndex(entry.Monster, out ushort index).Should().BeTrue($"'{entry.Monster}' must exist");
                catalog.GetDefinition(index).PreferredBiomes.Should().Contain(table.Biome, $"'{entry.Monster}' spawns in {table.Biome}");
            }
        }
    }

    [Fact]
    public void MonsterCatalog_EveryLandBiome_HasAtLeastThreeMonsters()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        SpawningConfig config = CreatureTestData.LoadSpawning();

        foreach (BiomeKind biome in LandBiomes())
        {
            SpawnTable? table = config.SpawnTables.FirstOrDefault(t => t.Biome == biome);
            table.Should().NotBeNull($"{biome} needs a spawn table");
            IEnumerable<SpawnTableEntry> lake = biome == BiomeKind.SeaOfFire ? config.Underworld!.Lake!.Entries : [];
            string[] roster = [.. table!.Entries.Concat(lake).Select(e => e.Monster).Distinct(StringComparer.Ordinal)];
            // A region of the underworld has two species of its own (ADR-227 D10).
            int fewest = BiomeLand.IsDeep(biome) ? 2 : 3;
            roster.Should().HaveCountGreaterThanOrEqualTo(fewest, $"{biome} must not feel empty ({string.Join(", ", roster)})");
            foreach (string id in roster)
            {
                catalog.TryGetIndex(id, out _).Should().BeTrue($"{biome} only spawns known monsters ('{id}')");
            }
        }
    }

    [Fact]
    public void MonsterCatalog_SkyAbyss_IsMonsterFree()
    {
        // SkyAbyss is the solid void around the Skyhaven TownHub safe zone (ADR-050); monsters never spawn there.
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        SpawningConfig config = CreatureTestData.LoadSpawning();

        catalog.Definitions.ToArray().Where(d => d.PreferredBiomes.Contains(BiomeKind.SkyAbyss)).Select(d => d.Id)
            .Should().BeEmpty("SkyAbyss surrounds a safe-zone town hub and is intentionally monster-free");
        config.SpawnTables.Should().NotContain(t => t.Biome == BiomeKind.SkyAbyss);
    }

    [Fact]
    public void SpawnWeights_RedMesa_SignatureMonstersOutweighGolem()
    {
        SpawningConfig config = CreatureTestData.LoadSpawning();
        SpawnTable table = config.SpawnTables.Single(t => t.Biome == BiomeKind.RedMesa);

        float Weight(string id) => table.Entries.Single(e => e.Monster == id).Weight;

        Weight("dune_scorpion").Should().Be(45);
        Weight("cinder_salamander").Should().Be(30);
        Weight("rock_golem").Should().Be(25);
        Weight("dune_scorpion").Should().BeGreaterThan(Weight("rock_golem"));
        Weight("cinder_salamander").Should().BeGreaterThan(Weight("rock_golem"));
    }

    [Fact]
    public void MonsterCatalog_EveryMonster_HasRigAndLootTable()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        HashSet<string> lootTables = CreatureTestData.LoadLootTableIds();
        string artRoot = Path.Combine(RepositoryPaths.Root, "resources", "art");
        using JsonDocument art = JsonDocument.Parse(File.ReadAllText(Path.Combine(artRoot, "catalog.cvg.json")));
        Dictionary<int, string> rigFiles = art.RootElement.GetProperty("monsters").EnumerateArray()
            .ToDictionary(m => m.GetProperty("archetypeId").GetInt32(), m => m.GetProperty("file").GetString()!);

        foreach (MonsterDefinition def in catalog.Definitions)
        {
            lootTables.Should().Contain(def.LootTableId, $"'{def.Id}' drops from its loot.json table");
            rigFiles.Should().ContainKey(def.ArchetypeId, $"'{def.Id}' needs a catalog.cvg.json monster entry");
            File.Exists(Path.Combine(artRoot, rigFiles[def.ArchetypeId])).Should().BeTrue($"'{def.Id}' rig file must exist");
        }
    }

    [Fact]
    public void LootTables_NewMaterials_AreDroppedBySomeMonster()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        HashSet<string> monsterTables = [.. catalog.Definitions.ToArray().Select(d => d.LootTableId)];
        using JsonDocument items = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile("items.json")));
        string[] newMaterials = [.. items.RootElement.GetProperty("items").EnumerateArray()
            .Where(i => i.GetProperty("id").GetInt32() is >= 231 and <= 246)
            .Select(i => i.GetProperty("code").GetString()!)];
        newMaterials.Should().HaveCount(16, "prompt #12 adds materials 231-246");

        HashSet<string> dropped = new(StringComparer.Ordinal);
        using JsonDocument loot = JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile("loot.json")));
        foreach (JsonElement table in loot.RootElement.GetProperty("tables").EnumerateArray())
        {
            if (!monsterTables.Contains(table.GetProperty("id").GetString()!))
            {
                continue;
            }

            foreach (JsonElement entry in table.GetProperty("guaranteed").EnumerateArray().Concat(table.GetProperty("entries").EnumerateArray()))
            {
                dropped.Add(entry.GetProperty("item").GetString()!);
            }
        }

        newMaterials.Should().OnlyContain(code => dropped.Contains(code), "every new material drops from a monster's loot table");
    }

    // The lands of the underworld have no monsters yet (ADR-227; they come with their own prompt). The mines have had theirs
    // all along, so the cavern stays in.
    private static IEnumerable<BiomeKind> LandBiomes() =>
        Enum.GetValues<BiomeKind>()
            .Where(b => b is not (BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.SkyAbyss) && !BiomeLand.IsUnderground(b))
            .Append(BiomeKind.Cavern);
}
