// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Item icons are told apart by shape, not by colour alone (prompt 145).</summary>
public sealed class ItemArtShapeTests
{
    // From this likeness on a player cannot tell two icons apart without their colour (prompt 310).
    private const float TooAlike = 0.95f;

    private const int MostShapes = 24;

    // Files drawn before the limit of shapes. This list may only get shorter.
    private static readonly string[] s_overTheLimit =
    [
        "brown_horse", "christmas_tree", "forest_stag", "grey_wolf", "kumquat_tree", "lion_head", "mooncake", "peach_blossom",
        "roc_galeforce_bow", "scroll_whirlwind", "star_lantern", "stormcaller_bow", "wolf_pelt", "yule_log",
    ];

    // Where the far end of each weapon drawn again by prompt 310 lay from the grip before: the distance in design units
    // and the angle in degrees. Sparkles and the trail follow that point.
    private static readonly (string Id, float Reach, float Angle)[] s_farEndBefore =
    [
        ("wood_sword", 17.61f, -45f),
        ("copper_sword", 17.61f, -45f),
        ("ember_blade", 17.2f, -45f),
        ("wood_axe", 16.79f, -29.8f),
        ("stone_axe", 16.79f, -29.8f),
        ("chitin_war_axe", 16.43f, -31.6f),
        ("wood_pickaxe", 14.74f, -52.8f),
        ("crystal_pickaxe", 14.93f, -52.7f),
        ("silverthorn_pickaxe", 14.93f, -52.7f),
        ("emberite_pickaxe", 14.93f, -52.7f),
        ("iron_hammer", 15.31f, -62.5f),
        ("bone_bow", 11.46f, -99.5f),
        ("crystal_bow", 11.46f, -99.5f),
        ("heartwood_longbow", 11.56f, -99.6f),
    ];

    // Rings cut into wood: they lie inside the fill, which has its own outline.
    private static readonly string[] s_growthRings = ["wood_log", "wood_plank"];

    private static readonly VectorArtLibrary s_art =
        VectorArtLibrary.LoadOrDefault() ?? throw new InvalidOperationException("resources/art must be available");

    [Fact]
    public void No_two_items_share_a_silhouette()
    {
        using GeometryCapture capture = new();
        ItemRules rules = ItemRules.LoadShippedDefaults();
        List<(string Id, bool[] Cells)> icons = [];
        foreach (ItemArchetype item in rules.Items.All)
        {
            s_art.TryGetItem(item.Id, out CompiledItemVectorArt? art).Should().BeTrue(item.Code);
            icons.Add((item.Code, ItemSilhouette.Of(capture, art!)));
        }

        string[] twins =
        [
            .. from i in Enumerable.Range(0, icons.Count)
               from j in Enumerable.Range(i + 1, icons.Count - i - 1)
               where ItemSilhouette.Likeness(icons[i].Cells, icons[j].Cells) >= TooAlike
               select icons[i].Id + " " + icons[j].Id,
        ];

        twins.Should().BeEmpty("an item is told apart by its shape without its colour");
    }

    [Theory]
    [InlineData("ruby")]
    [InlineData("emerald")]
    [InlineData("sapphire")]
    [InlineData("topaz")]
    [InlineData("amethyst")]
    public void A_gem_shows_its_grade_in_black(string cut)
    {
        using GeometryCapture capture = new();
        ItemRules rules = ItemRules.LoadShippedDefaults();
        for (int grade = 1; grade <= 3; grade++)
        {
            string id = string.Create(CultureInfo.InvariantCulture, $"{cut}_{grade}");
            s_art.TryGetItem(rules.ItemCatalog.ResolveId(id), out CompiledItemVectorArt? art).Should().BeTrue(id);

            ItemSilhouette.Pieces(ItemSilhouette.Of(capture, art!)).Should().Be(grade, "{0} counts its grade in stones", id);
        }
    }

    [Fact]
    public void An_icon_has_at_most_twenty_four_shapes()
    {
        string[] over =
        [
            .. Directory.GetFiles(ItemDirectory(), "*.cvg.json")
                .Where(file => Shapes(file).Length > MostShapes)
                .Select(Id)
                .Order(StringComparer.Ordinal),
        ];

        over.Should().BeEquivalentTo(s_overTheLimit, "a drawing has a limit; a file brought under it leaves the list");
    }

    [Fact]
    public void A_redrawn_weapon_keeps_its_far_end()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        foreach ((string id, float reach, float angle) in s_farEndBefore)
        {
            s_art.TryGetItem(rules.ItemCatalog.ResolveId(id), out CompiledItemVectorArt? art).Should().BeTrue(id);
            Vector2 end = art!.InHand.TipPoint - art.InHand.GripPoint;

            end.Length().Should().BeApproximately(reach, 1.5f, id);
            float.RadiansToDegrees(MathF.Atan2(end.Y, end.X)).Should().BeApproximately(angle, 8f, id);
        }
    }

    [Fact]
    public void Every_ring_and_cord_has_a_dark_edge()
    {
        List<string> bare = [];
        foreach (string file in Directory.GetFiles(ItemDirectory(), "*.cvg.json").Where(f => !s_growthRings.Contains(Id(f))))
        {
            JsonElement[] shapes = Shapes(file);
            for (int i = 0; i < shapes.Length; i++)
            {
                if (IsRing(shapes[i]) && !IsEdge(shapes[i]) && !shapes.Take(i).Any(under => IsEdge(under) && Covers(under, shapes[i])))
                {
                    bare.Add(Id(file));
                }
            }
        }

        bare.Should().BeEmpty("a ring cannot carry an outline, so a wider dark ring lies under it");
    }

    // The festival and mount icons of prompt 145, drawn by the README rules.
    private static readonly string[] s_festival =
    [
        "christmas_tree", "snowman", "peach_blossom", "kumquat_tree", "bronze_drum", "star_lantern", "lion_head", "jack_o_lantern",
        "banh_chung", "banh_day", "mooncake", "pumpkin_cake", "yule_log",
        "token_tet", "token_hung_kings", "token_mid_autumn", "token_halloween", "token_christmas",
        "firework_tet", "firework_hung_kings", "firework_mid_autumn", "firework_halloween", "firework_christmas",
        "brown_horse", "grey_wolf", "forest_stag",
    ];

    [Fact]
    public void FestivalIcons_FillTheDesignBoxAndCarryTheDarkOutline()
    {
        foreach (string id in s_festival)
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(ItemDirectory(), id + ".cvg.json")));
            JsonElement shapes = doc.RootElement.GetProperty("shapes");
            ItemArtBounds bounds = ItemArtBounds.Measure(shapes);

            MathF.Max(bounds.Width, bounds.Height).Should().BeGreaterThanOrEqualTo(0.87f * 20f, id);
            (bounds.MinX >= -10f && bounds.MinY >= -10f && bounds.MaxX <= 10f && bounds.MaxY <= 10f).Should().BeTrue("{0} stays in the box: {1}", id, bounds);
            string[] outlines = [.. shapes.EnumerateArray().Where(s => s.TryGetProperty("outlineColor", out _)).Select(s => s.GetProperty("outlineColor").GetString()!)];
            outlines.Should().NotBeEmpty(id).And.OnlyContain(c => c == "#0F172A", id);
        }
    }

    private static JsonElement[] Shapes(string file)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
        return [.. doc.RootElement.GetProperty("shapes").EnumerateArray().Select(shape => shape.Clone())];
    }

    private static bool IsRing(JsonElement shape) => shape.GetProperty("kind").GetString() == "ring";

    private static bool IsEdge(JsonElement shape) => IsRing(shape) && shape.GetProperty("color").GetString() == "#0F172A";

    // Whether the dark ring shows beyond the band on both sides.
    private static bool Covers(JsonElement edge, JsonElement band)
    {
        const float Show = 0.4f;
        return Number(edge, "x") == Number(band, "x") && Number(edge, "y") == Number(band, "y")
            && Number(edge, "rotDeg") == Number(band, "rotDeg")
            && Number(edge, "rx") + (Number(edge, "thickness") * 0.5f) >= Number(band, "rx") + (Number(band, "thickness") * 0.5f) + Show
            && Number(edge, "rx") - (Number(edge, "thickness") * 0.5f) <= Number(band, "rx") - (Number(band, "thickness") * 0.5f) - Show
            && Number(edge, "ry") + (Number(edge, "thickness") * 0.5f) >= Number(band, "ry") + (Number(band, "thickness") * 0.5f) + Show
            && Number(edge, "ry") - (Number(edge, "thickness") * 0.5f) <= Number(band, "ry") - (Number(band, "thickness") * 0.5f) - Show;
    }

    private static float Number(JsonElement shape, string name) => shape.TryGetProperty(name, out JsonElement value) ? value.GetSingle() : 0f;

    private static string Id(string file) => Path.GetFileName(file)[..^".cvg.json".Length];

    private static string ItemDirectory() =>
        Path.Combine(DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory), "resources", "art", "items");
}
