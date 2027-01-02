// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Carbon.App.Ui.Skin.Panels;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Biomes;
using Carbon.App.VectorArt.Compiled;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Progression.Races;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class VectorArtCatalogTests
{
    [Fact]
    public void ExternalVectorArtCatalog_ShouldValidateAllRigsItemsAndContainZeroRasterImages()
    {
        string? artRoot = VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources);
        artRoot.Should().NotBeNull("resources/art/catalog.cvg.json must exist in repository or build output");

        string repoRoot = DesktopTestPaths.FindRepoRoot(artRoot!);
        Directory.Exists(Path.Combine(repoRoot, "resources", "sprites")).Should().BeFalse("deprecated PNG sprite folder must be absent");
        Directory.Exists(Path.Combine(repoRoot, "resources", "vector-art")).Should().BeFalse("duplicate vector-art folder must not exist");

        VectorArtValidationSummary summary = VectorArtValidator.ValidateDirectory(artRoot!);
        int bodyRigs = RaceCatalog.LoadShippedDefaults().Races.SelectMany(r => r.Bodies).Select(b => b.Rig).Distinct(StringComparer.Ordinal).Count();
        summary.CharactersValidated.Should().Be(bodyRigs, "catalog.cvg.json lists each body rig races.json names, once, keyed by file (ADR-042)");
        using JsonDocument monsters = JsonDocument.Parse(File.ReadAllText(Path.Combine(repoRoot, "resources", "config", "monsters.json")));
        // Archetypes 146-154 (prompt #463) are drawn ahead of their entries in monsters.json.
        int monsterArchetypes = monsters.RootElement.GetProperty("monsters").EnumerateArray()
            .Select(m => (int)m.GetProperty("archetypeId").GetUInt16()).Union(Enumerable.Range(146, 9)).Count();
        summary.MonstersValidated.Should().Be(monsterArchetypes, "every monsters.json archetype and every rig drawn ahead has a rig");
        summary.NpcsValidated.Should().Be(17, "guard, shrine keeper, blacksmith, village merchant, general trader, ore broker, provisioner, scroll merchant, fortune teller, auctioneer, wandering trader, tower keeper, rift keeper, elder, festival keeper, innkeeper, old angler");
        summary.ItemsValidated.Should().Be(ItemRules.LoadShippedDefaults().ItemCatalog.Count, "every items.json item has art");
        // The land below is drawn ahead of the enums that will name it (prompt 464); LandBelowArtTests holds it by number.
        int propsAhead = LandBelowArtTests.Props.Count(n => !Enum.IsDefined((MapPropKind)n));
        int biomesAhead = LandBelowArtTests.Biomes.Count(n => !Enum.IsDefined((BiomeKind)n));
        int structuresAhead = LandBelowArtTests.Structures.Count(n => !Enum.IsDefined((StructureKind)n));
        summary.PropsValidated.Should().Be(Enum.GetValues<MapPropKind>().Length - 1 + propsAhead, "every non-None prop type has art");
        summary.BiomesValidated.Should().Be(Enum.GetValues<BiomeKind>().Length + biomesAhead);
        summary.StructuresValidated.Should().Be(Enum.GetValues<StructureKind>().Length - 1 + structuresAhead, "every non-None structure type has art");
        summary.RasterImagesFound.Should().Be(0, "declarative vector pipeline uses zero PNG/JPG images");

        string? uiPanelDir = PanelPictureSource.TryFindPanelDirectory(TestMachine.Resources);
        uiPanelDir.Should().NotBeNull("standardized 9-slice UI panels must exist under resources/ui/panels/");
        File.Exists(Path.Combine(uiPanelDir!, "ornate_window.png")).Should().BeTrue();
        File.Exists(Path.Combine(uiPanelDir!, "ornate_highlight.png")).Should().BeTrue();
        File.Exists(Path.Combine(uiPanelDir!, "bevel_panel.png")).Should().BeTrue();

        VectorArtLibrary lib = VectorArtLibrary.LoadFromDirectory(artRoot!);

        foreach (MapPropKind propType in Enum.GetValues<MapPropKind>())
        {
            if (propType == MapPropKind.None)
            {
                continue;
            }

            lib.TryGetProp((byte)propType, out CompiledPropArt? propArt).Should().BeTrue($"prop {propType} must exist in props/*.cvg.json");
            propArt!.GroundBodies[0].Length.Should().BeGreaterThanOrEqualTo(1);
            if (propArt.HasCanopy)
            {
                propArt.CanopyCrowns[0][0].Length.Should().BeGreaterThan(0);
            }

            if (MapProp.IsTree(propType))
            {
                // ADR-040: a stump draws the tree's remnant shapes.
                propArt.RemnantVariants.Should().OnlyContain(v => v.Length > 0, $"tree {propType} needs stump art (remnantShapes)");
            }
        }

        lib.TryGetTreeSapling(out CompiledPropArt? sapling).Should().BeTrue("the sapling growth stage has its own vector art");
        sapling!.GroundBodies[0].Should().NotBeEmpty();
        sapling.GroundBodies[0][0].Should().NotBeEmpty();

        foreach (BiomeKind biome in Enum.GetValues<BiomeKind>())
        {
            lib.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt).Should().BeTrue($"biome {biome} must exist in biomes/*.cvg.json");
            biomeArt!.DisplayName.Should().NotBeNullOrWhiteSpace();
            biomeArt.Details.Variants.Length.Should().BeGreaterThanOrEqualTo(3, $"every biome ({biome}) should define surface micro-detail variants");
        }

        foreach (StructureKind structType in Enum.GetValues<StructureKind>())
        {
            if (structType == StructureKind.None)
            {
                continue;
            }

            lib.TryGetStructure((byte)structType, out CompiledStructureArt? structArt).Should().BeTrue($"structure {structType} must exist in structures/*.cvg.json");
            structArt!.Shapes.Length.Should().BeGreaterThan(0);
            if (structType is StructureKind.WoodDoor or StructureKind.StoneDoor)
            {
                structArt.OpenShapes.Length.Should().BeGreaterThan(0);
            }
        }
    }

    [Fact]
    public void All_CvgJson_Art_Polygons_Are_Convex_And_All_Items_And_Monster_Animations_Exist()
    {
        string repoRoot = DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory);
        string artRoot = Path.Combine(repoRoot, "resources", "art");
        string[] allCvgFiles = Directory.GetFiles(artRoot, "*.cvg.json", SearchOption.AllDirectories);
        allCvgFiles.Should().NotBeEmpty();

        foreach (string file in allCvgFiles)
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
            foreach (JsonElement polygon in Polygons(doc.RootElement))
            {
                ShouldBeConvex(polygon, Path.GetFileName(file));
            }
        }

        VectorArtLibrary? lib = VectorArtLibrary.LoadFromDirectory(artRoot);
        lib.Should().NotBeNull();

        foreach (ItemArchetype item in ItemRules.LoadShippedDefaults().Items.All)
        {
            lib!.TryGetItem(item.Id, out CompiledItemVectorArt? itemArt).Should().BeTrue($"item {item.Id} ({item.DisplayName}) must have compiled cvg.json art");
            itemArt.Should().NotBeNull();
            if ((item.Capabilities & ToolCapabilities.RangedBow) != 0)
            {
                itemArt!.IsHeldVisible.Should().BeTrue($"bow '{item.DisplayName}' must be visible when held");
                itemArt.Shapes.Count(s => s.Kind == VectorShapeKind.Capsule).Should().BeGreaterThanOrEqualTo(3, $"bow '{item.DisplayName}' must define upper, riser, and lower capsule limbs");
                itemArt.Shapes.Should().NotContain(s => s.Kind == VectorShapeKind.Ring, $"bow '{item.DisplayName}' must not use a ring placeholder");
            }
        }

        lib!.TryGetUiIcon("coin", out CompiledItemVectorArt? coinIcon).Should().BeTrue("the wallet HUD needs a gold coin icon");
        lib.TryGetUiIcon("diamond", out CompiledItemVectorArt? diamondIcon).Should().BeTrue("the wallet HUD needs a diamond icon");
        coinIcon!.Shapes.Length.Should().BePositive();
        diamondIcon!.Shapes.Length.Should().BePositive();

        // ADR-029: every status effect in the shipped config has its vector icon.
        foreach (StatusEffectDefinition effect in StatusEffectLoader.ShippedDefaults().Effects)
        {
            lib.TryGetUiIcon(effect.Icon, out CompiledItemVectorArt? statusIcon).Should().BeTrue($"status effect '{effect.Key}' needs its '{effect.Icon}' icon");
            statusIcon!.Shapes.Length.Should().BePositive();
        }

        string[] expectedMonsterClips =
        [
            "skeleton_archer.cvg.json:attack_bow",
            "ash_wraith.cvg.json:attack_cast",
            "orc_shaman.cvg.json:attack_cast",
            "rock_golem.cvg.json:attack_slam",
            "crimson_demon.cvg.json:attack_slam",
        ];

        foreach (string spec in expectedMonsterClips)
        {
            string[] parts = spec.Split(':');
            using JsonDocument mDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(artRoot, "monsters", parts[0])));
            JsonElement anims = mDoc.RootElement.GetProperty("animations");
            anims.TryGetProperty("attack", out _).Should().BeTrue();
            anims.TryGetProperty(parts[1], out JsonElement clip).Should().BeTrue($"{parts[0]} must define {parts[1]}");
            clip.GetProperty("tracks").GetArrayLength().Should().BeGreaterThanOrEqualTo(4);
        }
    }

    // Every polygon of a file, wherever it sits: views, clips, open shapes, stages, remnants and decals.
    private static IEnumerable<JsonElement> Polygons(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Array)
        {
            return node.EnumerateArray().SelectMany(Polygons);
        }

        if (node.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        bool isPolygon = node.TryGetProperty("kind", out JsonElement kind)
            && kind.ValueKind == JsonValueKind.String
            && string.Equals(kind.GetString(), "polygon", StringComparison.OrdinalIgnoreCase);
        return isPolygon ? [node] : node.EnumerateObject().SelectMany(property => Polygons(property.Value));
    }

    private static void ShouldBeConvex(JsonElement polygon, string file)
    {
        Vector2[] points = [.. polygon.GetProperty("points").EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle()))];
        points.Length.Should().BeInRange(3, 12, $"polygon in {file} must have 3..12 vertices");

        int sign = 0;
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[(i + 1) % points.Length];
            Vector2 c = points[(i + 2) % points.Length];
            float cross = ((b.X - a.X) * (c.Y - b.Y)) - ((b.Y - a.Y) * (c.X - b.X));
            if (MathF.Abs(cross) > 1e-4f)
            {
                int s = cross > 0f ? 1 : -1;
                if (sign == 0)
                {
                    sign = s;
                }
                else
                {
                    sign.Should().Be(s, $"polygon in {file} must be convex: {polygon.GetProperty("points").GetRawText()}");
                }
            }
        }

        sign.Should().NotBe(0, $"polygon in {file} must be non-degenerate");
    }

    [Fact]
    public void A_boulder_has_three_shapes()
    {
        VectorArtLibrary art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources)!);
        art.TryGetProp((byte)MapPropKind.Boulder, out CompiledPropArt? boulder).Should().BeTrue();

        boulder!.GroundBodies.Should().HaveCount(3);
        Enumerable.Range(0, 64).Select(i => boulder.SelectBodyIndex((uint)i * 2654435761u)).Distinct().Should().HaveCount(3, "the hash of a prop picks among all of them");
    }

    [Fact]
    public void The_foot_of_a_cactus_is_its_origin()
    {
        VectorArtLibrary art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources)!);
        art.TryGetProp((byte)MapPropKind.Cactus, out CompiledPropArt? cactus).Should().BeTrue();

        // Everything that stands, the shadow aside, ends within a few units of the origin.
        float lowest = cactus!.GroundBodies[0][0]
            .Skip(1)
            .Max(s => s.Kind == VectorShapeKind.Capsule ? MathF.Max(s.P0.Y, s.P1.Y) + (s.Thickness * 0.5f) : s.P0.Y);

        lowest.Should().BeInRange(-4f, 2f);
    }

    [Fact]
    public void Every_ore_node_is_told_apart_in_solid_black()
    {
        VectorArtLibrary art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources)!);
        MapPropKind[] ores =
        [
            MapPropKind.CopperVein, MapPropKind.IronVein, MapPropKind.CoalDeposit, MapPropKind.SilverVein,
            MapPropKind.GoldVein, MapPropKind.EmberiteVein, MapPropKind.StarfallVein,
        ];
        HashSet<(int, int)>[] shapes = [.. ores.Select(ore =>
        {
            art.TryGetProp((byte)ore, out CompiledPropArt? prop).Should().BeTrue();
            return SolidCells(prop!.GroundBodies[0][0]);
        })];

        for (int i = 0; i < ores.Length; i++)
        {
            for (int j = i + 1; j < ores.Length; j++)
            {
                int shared = shapes[i].Count(shapes[j].Contains);
                int either = shapes[i].Count + shapes[j].Count - shared;

                (either - shared).Should().BeGreaterThan(either / 8, "{0} and {1} would be one rock in black", ores[i], ores[j]);
            }
        }
    }

    // The half units a solid polygon of a prop covers: what is left of it with no colour to go by.
    private static HashSet<(int, int)> SolidCells(CompiledVectorShape[] shapes)
    {
        HashSet<(int, int)> cells = [];
        foreach (CompiledVectorShape shape in shapes)
        {
            if (shape.Kind != VectorShapeKind.Polygon || shape.Color.A != byte.MaxValue || shape.PolygonPoints is not { } points)
            {
                continue;
            }

            for (int x = -40; x <= 40; x++)
            {
                for (int y = -40; y <= 40; y++)
                {
                    Vector2 at = new((x * 0.5f) + 0.25f, (y * 0.5f) + 0.25f);
                    int turns = 0;
                    for (int i = 0; i < points.Length; i++)
                    {
                        Vector2 edge = points[(i + 1) % points.Length] - points[i];
                        Vector2 to = at - points[i];
                        turns += (edge.X * to.Y) - (edge.Y * to.X) > 0f ? 1 : -1;
                    }

                    if (Math.Abs(turns) == points.Length)
                    {
                        _ = cells.Add((x, y));
                    }
                }
            }
        }

        return cells;
    }
}
