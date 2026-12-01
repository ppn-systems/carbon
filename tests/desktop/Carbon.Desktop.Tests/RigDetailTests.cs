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
    // when they were added.
    private static readonly Dictionary<string, RigBaseline> s_baseline = new(StringComparer.Ordinal)
    {
        ["monsters/abyss_eel.cvg.json"] = new("root@0,0 tail@-4,-5 body@0,-6 head@6,-8 headgear@6,-13 aura@4.6,-19.4", "attack attack_leap idle walk", "22/26", "326350D90E9BE903"),
        ["monsters/abyss_leviathan.cvg.json"] = new("root@0,0 tail@-14,-10 armBack@-6,-6 armFront@6,-6 body@0,-12 head@10,-16 headgear@10,-22 aura@2,-16", "attack attack_leap attack_spell idle walk", "40/64", "C484E3E48D0DD5C6"),
        ["monsters/ash_wraith.cvg.json"] = new("root@0,0 cape@0,-20 body@0,-18 armBack@-8,-22 armFront@8,-22 head@0,-29 headgear@0,-33 aura@0,-16", "attack attack_cast attack_spell idle walk", "38/42", "7D9A2EFD1E5BB761"),
        ["monsters/bloom_moth.cvg.json"] = new("root@0,0 tail@0,-12 body@0,-15 armBack@-1.5,-17 armFront@1.5,-17 head@0,-20 headgear@0,-23 aura@0,-15", "attack attack_cast attack_spell idle walk", "31/30", "35101707D2D2A4CA"),
        ["monsters/bog_lurker.cvg.json"] = new("root@0,0 tail@-10,-6 legLeft@-7,-4.5 legRight@-5,-4.5 body@0,-6.5 armBack@5,-4.5 armFront@7,-4.5 head@8,-7.5 headgear@8,-11", "attack attack_leap idle walk", "20/24", "D75F863ACED04D6B"),
        ["monsters/cinder_salamander.cvg.json"] = new("root@0,0 tail@-9.5,-7.5 legLeft@-6,-5.5 legRight@-4,-5.5 body@0,-8 armBack@5,-5.5 armFront@7,-5.5 head@8.5,-9 headgear@7,-12.5", "attack attack_spell idle walk", "22/28", "90142BF10BD4403D"),
        ["monsters/crimson_demon.cvg.json"] = new("root@0,0 cape@0,-22 legLeft@-3.8,-10.5 legRight@3.8,-10.5 body@0,-16.5 armBack@-7.4,-21 armFront@7.6,-21 head@0,-25 headgear@0,-30 aura@0,-24", "attack attack_leap attack_slam idle walk", "36/39", "514B17B4101CE1E2"),
        ["monsters/crimson_overlord.cvg.json"] = new("root@0,0 cape@0,-28 legLeft@-5.4,-13.5 legRight@5.4,-13.5 body@0,-22 armBack@-11.5,-29 armFront@11.5,-29 head@0,-34 headgear@0,-39 aura@0,-26", "attack attack_leap attack_slam attack_spell idle walk", "48/62", "4F1433310D16A8EB"),
        ["monsters/death_knight.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-2.8,-9.8 legRight@2.8,-9.8 body@0,-14.5 armBack@-5.6,-18.5 armFront@5.8,-18.5 head@0,-22 headgear@0,-27 aura@0,-22", "attack attack_cast attack_slam idle walk", "32/36", "C53945040DBA09C0"),
        ["monsters/drift_jelly.cvg.json"] = new("root@0,0 cape@0,-14 body@0,-14 head@0,-17 headgear@0,-27 aura@0,-18", "attack attack_spell idle walk", "28/30", "BE626023FF74469A"),
        ["monsters/dune_scorpion.cvg.json"] = new("root@0,0 tail@-7,-8 legLeft@-2,-5 legRight@1,-5 body@0,-7 armBack@5,-8 armFront@6,-7 head@6,-8 headgear@6,-11", "attack attack_cast idle walk", "26/30", "0D3905428274EB4D"),
        ["monsters/elder_rootwarden.cvg.json"] = new("root@0,0 cape@0,-52 legLeft@-8,-18 legRight@8,-18 body@0,-28 armBack@-11.5,-38 armFront@11.5,-38 head@0,-46 headgear@0,-52 aura@0,-30", "attack attack_cast attack_leap attack_spell idle walk", "62/74", "9570A8482C6EB4E4"),
        ["monsters/frost_wolf.cvg.json"] = new("root@0,0 tail@-8.8,-13 legLeft@-6.5,-10 legRight@5.5,-10 body@0,-13.5 armBack@-4.2,-10 armFront@4.2,-10 head@3,-17.5 headgear@3,-23", "attack attack_leap idle walk", "32/35", "407A1EB901D0A901"),
        ["monsters/glacial_titan.cvg.json"] = new("root@0,0 cape@0,-28 legLeft@-6,-13.5 legRight@6,-13.5 body@0,-22 armBack@-12.5,-29 armFront@12.5,-29 head@0,-34.5 headgear@0,-39.5 aura@0,-25", "attack attack_leap attack_slam attack_spell idle walk", "48/64", "201727209F1BFF19"),
        ["monsters/mire_matriarch.cvg.json"] = new("root@0,0 cape@0,-30 tail@19,-17.5 legLeft@-15,-9 legRight@15,-9 body@0,-17 armBack@-10,-9 armFront@10,-9 head@0,-25 headgear@0,-31 aura@0,-18", "attack attack_leap attack_spell idle walk", "44/60", "8EFDA00F817517B1"),
        ["monsters/moss_warden.cvg.json"] = new("root@0,0 legLeft@-4,-10 legRight@4,-10 body@0,-18 armBack@-8.5,-26 armFront@8.5,-26 head@0,-30 headgear@0,-35 aura@0,-19", "attack attack_spell idle walk", "42/46", "62D1C0ECB2CAEA39"),
        ["monsters/orc_shaman.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-3.2,-9.5 legRight@3.2,-9.5 body@0,-14.8 armBack@-6.2,-18.5 armFront@6.4,-18.5 head@0,-22.8 headgear@0,-28 aura@0,-22.5", "attack attack_cast attack_spell idle walk", "33/35", "EDC9B5D89034A748"),
        ["monsters/orc_warlord.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-3.2,-9.5 legRight@3.2,-9.5 body@0,-14.8 armBack@-6.2,-18.5 armFront@6.4,-18.5 head@0,-22.8 headgear@0,-28 aura@0,-22.5", "attack attack_leap attack_slam idle walk", "33/46", "219ED5C7F0F74FA4"),
        ["monsters/piranha_slime.cvg.json"] = new("root@0,0 body@0,-1.5 head@0,-8 headgear@0,-15 aura@0,-9", "attack attack_leap idle walk", "22/24", "7C73DEC34C45C2FF"),
        ["monsters/rock_golem.cvg.json"] = new("root@0,0 legLeft@-6.2,-13 legRight@6.2,-13 body@0,-22 armBack@-12,-28 armFront@12,-28 head@0,-33.5 aura@0,-22", "attack attack_slam idle walk", "42/46", "E96CCC80BA9BF827"),
        ["monsters/shade_panther.cvg.json"] = new("root@0,0 tail@-10.5,-13 legLeft@-7,-10 legRight@-5,-10 body@0,-12.5 armBack@5,-10 armFront@7,-10 head@8,-16 headgear@8,-21", "attack attack_leap idle walk", "27/32", "BC9205D6DA3EA940"),
        ["monsters/shore_crab.cvg.json"] = new("root@0,0 legLeft@0,-4 body@0,-6 armBack@-8,-6 armFront@8,-6 head@0,-11 headgear@0,-18 aura@0,-8", "attack idle walk", "20/22", "0A0199E89B6A4316"),
        ["monsters/skeleton_archer.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-2.8,-9.8 legRight@2.8,-9.8 body@0,-14.5 armBack@-5.6,-18.5 armFront@5.8,-18.5 head@0,-22 headgear@0,-27 aura@0,-22", "attack attack_bow idle walk", "32/33", "0E42D386C38929A1"),
        ["monsters/slime_king.cvg.json"] = new("root@0,0 body@0,-1.5 head@0,-10 headgear@0,-17.5 aura@0,-10", "attack attack_leap idle walk", "24/40", "B99FCA9A19073159"),
        ["monsters/storm_harpy.cvg.json"] = new("root@0,0 tail@0,-11 legLeft@-2.6,-11 legRight@2.6,-11 body@0,-17 armBack@-4.6,-22 armFront@4.6,-22 head@0,-25 headgear@0,-29.5 aura@0,-20", "attack attack_cast attack_leap idle walk", "36/38", "DE7757D78C7BD118"),
        ["monsters/tempest_roc.cvg.json"] = new("root@0,0 cape@0,-30 tail@0,-16 legLeft@-5,-14 legRight@5,-14 body@0,-25 armBack@-8,-33 armFront@8,-33 head@0,-40 headgear@0,-46 aura@0,-28", "attack attack_cast attack_leap attack_spell idle walk", "58/76", "5C3C2CA0F802D436"),
        ["monsters/thornback_boar.cvg.json"] = new("root@0,0 tail@-10.5,-13 legLeft@-6,-7 legRight@-4.5,-7 body@0,-11 armBack@5,-7 armFront@6.8,-7 head@7,-12 headgear@7,-17", "attack attack_leap idle walk", "26/30", "4430599EA788A933"),
        ["monsters/wild_slime.cvg.json"] = new("root@0,0 body@0,-1.5 head@0,-10 headgear@0,-17.5 aura@0,-10", "attack attack_leap idle walk", "24/25", "B99FCA9A19073159"),
        ["characters/base_hero.cvg.json"] = new("root@0,0 cape@0,-21 legLeft@-3,-10.4 legRight@3,-10.4 body@0,-15 armBack@-6.2,-19.5 armFront@6.2,-19.5 head@0,-22.5 headgear@0,-28 aura@0,-24", "attack bow_shot cast chop dive downed hook idle jab mine overhead sit slash slash_back slash_fore sleep staff_cast swim thrust walk", "34/35", "9021BD977B0AD572"),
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
