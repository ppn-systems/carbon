// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Item icons are told apart by shape, not by colour alone (prompt 145).</summary>
public sealed class ItemArtShapeTests
{
    // Families that share one drawing and differ by colour only. This list may only get shorter.
    private static readonly string[] s_intendedTwins =
    [
        "ancient_treasure_map old_treasure_map silver_treasure_map",
        "beast_pelt boar_hide gnoll_hide lurker_hide shade_pelt",
        "carrot_seed moonflower_seed potato_seed pumpkin_seed tomato_seed wheat_seed",
        "chitin_greaves crystal_leggings stormscale_legguards",
        "chitin_plate reaver_shell siren_scale",
        "copper_ingot gold_ingot iron_ingot steel_ingot",
        "crystal_pickaxe emberite_pickaxe silverthorn_pickaxe",
        "crystal_treads stormscale_striders wildhide_boots",
        "djinn_ember ember_shard",
        "gold_ore iron_ore",
        "hound_fang wolf_fang",
        "hydra_fang matriarch_gland",
        "iron_rod wood_rod",
        "mothwing_pendant stormeye_pendant",
        "pharaoh_ankh tempest_plume",
        "pumpkin_soup tomato_soup",
        "rootwarden_heart warchief_banner",
        "salamander_scale wyrm_scale",
        "scroll_arcane_focus scroll_axe_mastery scroll_blade_mastery scroll_bow_mastery scroll_pickaxe_mastery scroll_unarmed_mastery scroll_whirlwind",
        "wolf_pelt yeti_fur",
    ];

    private static readonly string[] s_geometry = ["kind", "points", "x", "y", "x2", "y2", "rx", "ry", "width", "height", "thickness", "radius", "rotDeg"];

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
    public void ItemFiles_SameShapeGeometry_OnlyForTheIntendedFamilies()
    {
        string[] twins =
        [
            .. Directory.GetFiles(ItemDirectory(), "*.cvg.json")
                .GroupBy(Signature, StringComparer.Ordinal)
                .Where(g => g.Count() > 1)
                .Select(g => string.Join(' ', g.Select(Id).Order(StringComparer.Ordinal)))
                .Order(StringComparer.Ordinal),
        ];

        twins.Should().BeEquivalentTo(s_intendedTwins, "a new twin needs its own shape; a removed one leaves the list");
    }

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

    private static string Signature(string file)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
        return string.Join(
            ';',
            doc.RootElement.GetProperty("shapes").EnumerateArray().Select(shape => string.Join(
                ',',
                s_geometry.Select(name => shape.TryGetProperty(name, out JsonElement value) ? name + "=" + value.ToString().Replace(" ", string.Empty, StringComparison.Ordinal).Replace("\n", string.Empty, StringComparison.Ordinal) : string.Empty))));
    }

    private static string Id(string file) => Path.GetFileName(file)[..^".cvg.json".Length];

    private static string ItemDirectory() =>
        Path.Combine(DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory), "resources", "art", "items");
}
