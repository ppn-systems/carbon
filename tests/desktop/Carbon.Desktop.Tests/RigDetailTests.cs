// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Rendering.VectorArt;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Rig detail pass (prompt #10): monster and hero rigs carry face, material and volume detail shapes, and that detail is
/// purely additive. Bones (name and pivot), clips, keyframes and rig sizes stay exactly as they were before the pass.
/// </summary>
public sealed class RigDetailTests
{
    // Captured from master at 28c042f (before the detail pass) by reading each rig file:
    //  - Bones: "bone@x,y" for every bonePivots entry, in file order.
    //  - Clips: sorted animation names, or "<path" when the rig borrows its clips through animationsFrom.
    //  - Size:  "designHeight/worldHeight".
    //  - Keyframes: first 16 hex chars of SHA-256 over the raw "animations" JSON text ("-" when borrowed), so any
    //    keyframe edit (time, bone delta, rotation, scale, easing) fails the test.
    // The biome signature rigs (archetypes 118-125, prompt #12) and the world boss rigs (126-128, prompt #14) were captured
    // when they were added. The round 4 animation pass (ADR-062: stride lengths, gaits, attack body mechanics, new clips)
    // re-captured Keyframes and Clips on purpose; bones and sizes are unchanged.
    private static readonly Dictionary<string, RigBaseline> s_baseline = new(StringComparer.Ordinal)
    {
        ["monsters/abyss_eel.cvg.json"] = new("root@0,0 tail@-4,-5 body@0,-6 head@6,-8 headgear@6,-13 aura@4.6,-19.4", "attack attack_leap idle walk", "22/26", "4B3B3FC0F38F7E17"),
        ["monsters/abyss_leviathan.cvg.json"] = new("root@0,0 tail@-14,-10 armBack@-6,-6 armFront@6,-6 body@0,-12 head@10,-16 headgear@10,-22 aura@2,-16", "attack attack_leap attack_spell idle walk", "40/64", "1B835510BC3456F1"),
        ["monsters/ash_wraith.cvg.json"] = new("root@0,0 cape@0,-20 body@0,-18 armBack@-8,-22 armFront@8,-22 head@0,-29 headgear@0,-33 aura@0,-16", "attack attack_cast attack_spell idle walk", "38/42", "9640AAB61773E2F0"),
        ["monsters/bloom_moth.cvg.json"] = new("root@0,0 tail@0,-12 body@0,-15 armBack@-1.5,-17 armFront@1.5,-17 head@0,-20 headgear@0,-23 aura@0,-15", "attack attack_cast attack_spell idle walk", "31/30", "426ADA8778E58E15"),
        ["monsters/bog_lurker.cvg.json"] = new("root@0,0 tail@-10,-6 legLeft@-7,-4.5 legRight@-5,-4.5 body@0,-6.5 armBack@5,-4.5 armFront@7,-4.5 head@8,-7.5 headgear@8,-11", "attack attack_leap idle walk", "20/24", "0289E6A1A8892C3E"),
        ["monsters/cinder_salamander.cvg.json"] = new("root@0,0 tail@-9.5,-7.5 legLeft@-6,-5.5 legRight@-4,-5.5 body@0,-8 armBack@5,-5.5 armFront@7,-5.5 head@8.5,-9 headgear@7,-12.5", "attack attack_spell idle walk", "22/28", "89258B413F8A3E3D"),
        ["monsters/crimson_demon.cvg.json"] = new("root@0,0 cape@0,-22 legLeft@-3.8,-10.5 legRight@3.8,-10.5 body@0,-16.5 armBack@-7.4,-21 armFront@7.6,-21 head@0,-25 headgear@0,-30 aura@0,-24", "attack attack_leap attack_slam idle walk", "36/39", "84320A0F76AA5D12"),
        ["monsters/crimson_overlord.cvg.json"] = new("root@0,0 cape@0,-28 legLeft@-5.4,-13.5 legRight@5.4,-13.5 body@0,-22 armBack@-11.5,-29 armFront@11.5,-29 head@0,-34 headgear@0,-39 aura@0,-26", "attack attack_leap attack_slam attack_spell idle walk", "48/62", "C5B2C19EF2CDEE3A"),
        ["monsters/death_knight.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-2.8,-9.8 legRight@2.8,-9.8 body@0,-14.5 armBack@-5.6,-18.5 armFront@5.8,-18.5 head@0,-22 headgear@0,-27 aura@0,-22", "attack attack_cast attack_slam idle walk", "32/36", "869240D75B05338A"),
        ["monsters/drift_jelly.cvg.json"] = new("root@0,0 cape@0,-14 body@0,-14 head@0,-17 headgear@0,-27 aura@0,-18", "attack attack_spell idle walk", "28/30", "B39597C962122C51"),
        ["monsters/dune_scorpion.cvg.json"] = new("root@0,0 tail@-7,-8 legLeft@-2,-5 legRight@1,-5 body@0,-7 armBack@5,-8 armFront@6,-7 head@6,-8 headgear@6,-11", "attack attack_cast idle walk", "26/30", "BE84334DE7CA474E"),
        ["monsters/elder_rootwarden.cvg.json"] = new("root@0,0 cape@0,-52 legLeft@-8,-18 legRight@8,-18 body@0,-28 armBack@-11.5,-38 armFront@11.5,-38 head@0,-46 headgear@0,-52 aura@0,-30", "attack attack_cast attack_leap attack_spell idle walk", "62/74", "16101A243B53596F"),
        ["monsters/frost_wolf.cvg.json"] = new("root@0,0 tail@-8.8,-13 legLeft@-6.5,-10 legRight@5.5,-10 body@0,-13.5 armBack@-4.2,-10 armFront@4.2,-10 head@3,-17.5 headgear@3,-23", "attack attack_leap idle walk", "32/35", "4F0754E48C6308F1"),
        ["monsters/glacial_titan.cvg.json"] = new("root@0,0 cape@0,-28 legLeft@-6,-13.5 legRight@6,-13.5 body@0,-22 armBack@-12.5,-29 armFront@12.5,-29 head@0,-34.5 headgear@0,-39.5 aura@0,-25", "attack attack_leap attack_slam attack_spell idle walk", "48/64", "D6C03D026F9B001A"),
        ["monsters/mire_matriarch.cvg.json"] = new("root@0,0 cape@0,-30 tail@19,-17.5 legLeft@-15,-9 legRight@15,-9 body@0,-17 armBack@-10,-9 armFront@10,-9 head@0,-25 headgear@0,-31 aura@0,-18", "attack attack_leap attack_spell idle walk", "44/60", "E16B6F913CE976B7"),
        ["monsters/moss_warden.cvg.json"] = new("root@0,0 legLeft@-4,-10 legRight@4,-10 body@0,-18 armBack@-8.5,-26 armFront@8.5,-26 head@0,-30 headgear@0,-35 aura@0,-19", "attack attack_spell idle walk", "42/46", "5FEDBEDA694157D9"),
        ["monsters/orc_shaman.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-3.2,-9.5 legRight@3.2,-9.5 body@0,-14.8 armBack@-6.2,-18.5 armFront@6.4,-18.5 head@0,-22.8 headgear@0,-28 aura@0,-22.5", "attack attack_cast attack_spell idle walk", "33/35", "219D0F03F72F1B31"),
        ["monsters/orc_warlord.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-3.2,-9.5 legRight@3.2,-9.5 body@0,-14.8 armBack@-6.2,-18.5 armFront@6.4,-18.5 head@0,-22.8 headgear@0,-28 aura@0,-22.5", "attack attack_leap attack_slam idle walk", "33/46", "58F031CBF2CF6292"),
        ["monsters/piranha_slime.cvg.json"] = new("root@0,0 body@0,-1.5 head@0,-8 headgear@0,-15 aura@0,-9", "attack attack_leap idle walk", "22/24", "251D32487B9BB10C"),
        ["monsters/rock_golem.cvg.json"] = new("root@0,0 legLeft@-6.2,-13 legRight@6.2,-13 body@0,-22 armBack@-12,-28 armFront@12,-28 head@0,-33.5 aura@0,-22", "attack attack_slam idle walk", "42/46", "A5AC0A5B21CC5C4F"),
        ["monsters/shade_panther.cvg.json"] = new("root@0,0 tail@-10.5,-13 legLeft@-7,-10 legRight@-5,-10 body@0,-12.5 armBack@5,-10 armFront@7,-10 head@8,-16 headgear@8,-21", "attack attack_leap idle walk", "27/32", "A8C37893C08C8398"),
        ["monsters/shore_crab.cvg.json"] = new("root@0,0 legLeft@0,-4 body@0,-6 armBack@-8,-6 armFront@8,-6 head@0,-11 headgear@0,-18 aura@0,-8", "attack idle walk", "20/22", "15296498D237A15D"),
        ["monsters/skeleton_archer.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-2.8,-9.8 legRight@2.8,-9.8 body@0,-14.5 armBack@-5.6,-18.5 armFront@5.8,-18.5 head@0,-22 headgear@0,-27 aura@0,-22", "attack attack_bow idle walk", "32/33", "8A882BD4502A109B"),
        ["monsters/slime_king.cvg.json"] = new("root@0,0 body@0,-1.5 head@0,-10 headgear@0,-17.5 aura@0,-10", "attack attack_leap idle walk", "24/40", "5A35C9D7CC4624A7"),
        ["monsters/storm_harpy.cvg.json"] = new("root@0,0 tail@0,-11 legLeft@-2.6,-11 legRight@2.6,-11 body@0,-17 armBack@-4.6,-22 armFront@4.6,-22 head@0,-25 headgear@0,-29.5 aura@0,-20", "attack attack_cast attack_leap idle walk", "36/38", "FB75A442CF1DF447"),
        ["monsters/tempest_roc.cvg.json"] = new("root@0,0 cape@0,-30 tail@0,-16 legLeft@-5,-14 legRight@5,-14 body@0,-25 armBack@-8,-33 armFront@8,-33 head@0,-40 headgear@0,-46 aura@0,-28", "attack attack_cast attack_leap attack_spell idle walk", "58/76", "CDCC7B9C5DA98F03"),
        ["monsters/thornback_boar.cvg.json"] = new("root@0,0 tail@-10.5,-13 legLeft@-6,-7 legRight@-4.5,-7 body@0,-11 armBack@5,-7 armFront@6.8,-7 head@7,-12 headgear@7,-17", "attack attack_leap idle walk", "26/30", "6976842DC308E0EE"),
        ["monsters/wild_slime.cvg.json"] = new("root@0,0 body@0,-1.5 head@0,-10 headgear@0,-17.5 aura@0,-10", "attack attack_leap idle walk", "24/25", "14AEF1C254AAD35A"),
        ["characters/base_hero.cvg.json"] = new("root@0,0 cape@0,-21 legLeft@-3,-10.4 legRight@3,-10.4 body@0,-15 armBack@-6.2,-19.5 armFront@6.2,-19.5 head@0,-22.5 headgear@0,-28 aura@0,-24", "attack bow_shot cast chop dive downed hook idle jab mine overhead run sit slash slash_back slash_fore sleep staff_cast swim thrust walk", "34/35", "0AE12FE40F590516"),
        ["characters/human_female.cvg.json"] = new("root@0,0 cape@0,-21 legLeft@-3,-10.4 legRight@3,-10.4 body@0,-15 armBack@-5.3,-19.5 armFront@5.3,-19.5 head@0,-22.5 headgear@0,-28 aura@0,-24", "<base_hero.cvg.json", "34/35", "-"),
    };

    private static readonly Lazy<string> s_artRoot = new(() =>
        VectorArtValidator.TryFindArtRootDirectory() ?? throw new InvalidOperationException("art root not found"));

    [Fact]
    public void AllMonsterRigs_HaveAtLeast30Shapes()
    {
        string[] files = Directory.GetFiles(Path.Combine(s_artRoot.Value, "monsters"), "*.cvg.json");
        files.Should().HaveCount(28, "every shipped monster rig is part of the detail pass");

        foreach (string file in files)
        {
            ShapeCount(file).Should().BeGreaterThanOrEqualTo(30, $"{Path.GetFileName(file)} needs face, material and volume detail");
        }
    }

    [Theory]
    [InlineData("characters/base_hero.cvg.json")]
    [InlineData("characters/human_female.cvg.json")]
    public void HeroRigs_HaveAtLeast48Shapes(string rig) =>
        ShapeCount(Path.Combine(s_artRoot.Value, rig)).Should().BeGreaterThanOrEqualTo(48, $"{rig} needs face, belt, boot and fold detail");

    [Fact]
    public void AllRigs_BonesAndClipsUnchangedFromBaseline()
    {
        string[] shipped = [.. Directory.GetFiles(Path.Combine(s_artRoot.Value, "monsters"), "*.cvg.json")
            .Select(f => "monsters/" + Path.GetFileName(f))
            .Concat(["characters/base_hero.cvg.json", "characters/human_female.cvg.json"])];
        shipped.Should().BeEquivalentTo(s_baseline.Keys, "the baseline covers every detailed rig");

        foreach ((string rig, RigBaseline expected) in s_baseline)
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(s_artRoot.Value, rig)));
            Describe(doc.RootElement).Should().Be(expected, $"{rig} detail must be additive: bones, clips, keyframes and size are fixed");
        }
    }

    private static RigBaseline Describe(JsonElement root)
    {
        string bones = string.Join(' ', root.GetProperty("bonePivots").EnumerateObject().Select(p => string.Create(
            CultureInfo.InvariantCulture,
            $"{p.Name}@{p.Value.GetProperty("x").GetDouble():G},{p.Value.GetProperty("y").GetDouble():G}")));
        string size = string.Create(
            CultureInfo.InvariantCulture,
            $"{root.GetProperty("designHeight").GetDouble():G}/{root.GetProperty("worldHeight").GetDouble():G}");

        if (!root.TryGetProperty("animations", out JsonElement animations))
        {
            return new RigBaseline(bones, "<" + root.GetProperty("animationsFrom").GetString(), size, "-");
        }

        string clips = string.Join(' ', animations.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        string keyframes = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(animations.GetRawText())))[..16];
        return new RigBaseline(bones, clips, size, keyframes);
    }

    private static int ShapeCount(string file)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
        return doc.RootElement.GetProperty("shapes").GetArrayLength();
    }

    private readonly record struct RigBaseline(string Bones, string Clips, string Size, string Keyframes);
}
