// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Rendering.VectorArt;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Rig detail pass (prompt #10): monster and hero rigs carry face, material and volume detail shapes, and that detail is
/// purely additive — bones (name and pivot) and clip names stay exactly as they were on master before the pass.
/// </summary>
public sealed class RigDetailTests
{
    // Captured from master before the detail pass: "bone@x,y ..." in file order, and sorted clip names
    // ("<path" when the rig borrows its clips through animationsFrom).
    private static readonly Dictionary<string, (string Bones, string Clips)> s_baseline = new(StringComparer.Ordinal)
    {
        ["monsters/abyss_eel.cvg.json"] = ("root@0,0 tail@-4,-5 body@0,-6 head@6,-8 headgear@6,-13 aura@4.6,-19.4", "attack attack_leap idle walk"),
        ["monsters/abyss_leviathan.cvg.json"] = ("root@0,0 tail@-14,-10 armBack@-6,-6 armFront@6,-6 body@0,-12 head@10,-16 headgear@10,-22 aura@2,-16", "attack attack_leap attack_spell idle walk"),
        ["monsters/ash_wraith.cvg.json"] = ("root@0,0 cape@0,-20 body@0,-18 armBack@-8,-22 armFront@8,-22 head@0,-29 headgear@0,-33 aura@0,-16", "attack attack_cast attack_spell idle walk"),
        ["monsters/crimson_demon.cvg.json"] = ("root@0,0 cape@0,-22 legLeft@-3.8,-10.5 legRight@3.8,-10.5 body@0,-16.5 armBack@-7.4,-21 armFront@7.6,-21 head@0,-25 headgear@0,-30 aura@0,-24", "attack attack_leap attack_slam idle walk"),
        ["monsters/crimson_overlord.cvg.json"] = ("root@0,0 cape@0,-28 legLeft@-5.4,-13.5 legRight@5.4,-13.5 body@0,-22 armBack@-11.5,-29 armFront@11.5,-29 head@0,-34 headgear@0,-39 aura@0,-26", "attack attack_leap attack_slam attack_spell idle walk"),
        ["monsters/death_knight.cvg.json"] = ("root@0,0 cape@0,-20 legLeft@-2.8,-9.8 legRight@2.8,-9.8 body@0,-14.5 armBack@-5.6,-18.5 armFront@5.8,-18.5 head@0,-22 headgear@0,-27 aura@0,-22", "attack attack_cast attack_slam idle walk"),
        ["monsters/drift_jelly.cvg.json"] = ("root@0,0 cape@0,-14 body@0,-14 head@0,-17 headgear@0,-27 aura@0,-18", "attack attack_spell idle walk"),
        ["monsters/frost_wolf.cvg.json"] = ("root@0,0 tail@-8.8,-13 legLeft@-6.5,-10 legRight@5.5,-10 body@0,-13.5 armBack@-4.2,-10 armFront@4.2,-10 head@3,-17.5 headgear@3,-23", "attack attack_leap idle walk"),
        ["monsters/glacial_titan.cvg.json"] = ("root@0,0 cape@0,-28 legLeft@-6,-13.5 legRight@6,-13.5 body@0,-22 armBack@-12.5,-29 armFront@12.5,-29 head@0,-34.5 headgear@0,-39.5 aura@0,-25", "attack attack_leap attack_slam attack_spell idle walk"),
        ["monsters/orc_shaman.cvg.json"] = ("root@0,0 cape@0,-20 legLeft@-3.2,-9.5 legRight@3.2,-9.5 body@0,-14.8 armBack@-6.2,-18.5 armFront@6.4,-18.5 head@0,-22.8 headgear@0,-28 aura@0,-22.5", "attack attack_cast attack_spell idle walk"),
        ["monsters/orc_warlord.cvg.json"] = ("root@0,0 cape@0,-20 legLeft@-3.2,-9.5 legRight@3.2,-9.5 body@0,-14.8 armBack@-6.2,-18.5 armFront@6.4,-18.5 head@0,-22.8 headgear@0,-28 aura@0,-22.5", "attack attack_leap attack_slam idle walk"),
        ["monsters/piranha_slime.cvg.json"] = ("root@0,0 body@0,-1.5 head@0,-8 headgear@0,-15 aura@0,-9", "attack attack_leap idle walk"),
        ["monsters/rock_golem.cvg.json"] = ("root@0,0 legLeft@-6.2,-13 legRight@6.2,-13 body@0,-22 armBack@-12,-28 armFront@12,-28 head@0,-33.5 aura@0,-22", "attack attack_slam idle walk"),
        ["monsters/shore_crab.cvg.json"] = ("root@0,0 legLeft@0,-4 body@0,-6 armBack@-8,-6 armFront@8,-6 head@0,-11 headgear@0,-18 aura@0,-8", "attack idle walk"),
        ["monsters/skeleton_archer.cvg.json"] = ("root@0,0 cape@0,-20 legLeft@-2.8,-9.8 legRight@2.8,-9.8 body@0,-14.5 armBack@-5.6,-18.5 armFront@5.8,-18.5 head@0,-22 headgear@0,-27 aura@0,-22", "attack attack_bow idle walk"),
        ["monsters/slime_king.cvg.json"] = ("root@0,0 body@0,-1.5 head@0,-10 headgear@0,-17.5 aura@0,-10", "attack attack_leap idle walk"),
        ["monsters/wild_slime.cvg.json"] = ("root@0,0 body@0,-1.5 head@0,-10 headgear@0,-17.5 aura@0,-10", "attack attack_leap idle walk"),
        ["characters/base_hero.cvg.json"] = ("root@0,0 cape@0,-21 legLeft@-3,-10.4 legRight@3,-10.4 body@0,-15 armBack@-6.2,-19.5 armFront@6.2,-19.5 head@0,-22.5 headgear@0,-28 aura@0,-24", "attack bow_shot cast chop dive downed hook idle jab mine overhead sit slash slash_back slash_fore sleep staff_cast swim thrust walk"),
        ["characters/human_female.cvg.json"] = ("root@0,0 cape@0,-21 legLeft@-3,-10.4 legRight@3,-10.4 body@0,-15 armBack@-5.3,-19.5 armFront@5.3,-19.5 head@0,-22.5 headgear@0,-28 aura@0,-24", "<base_hero.cvg.json"),
    };

    private static readonly Lazy<string> s_artRoot = new(() =>
        VectorArtValidator.TryFindArtRootDirectory() ?? throw new InvalidOperationException("art root not found"));

    [Fact]
    public void AllMonsterRigs_HaveAtLeast30Shapes()
    {
        string[] files = Directory.GetFiles(Path.Combine(s_artRoot.Value, "monsters"), "*.cvg.json");
        files.Should().HaveCount(17, "every shipped monster rig is part of the detail pass");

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

        foreach ((string rig, (string bones, string clips)) in s_baseline)
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(s_artRoot.Value, rig)));
            JsonElement root = doc.RootElement;

            string actualBones = string.Join(' ', root.GetProperty("bonePivots").EnumerateObject().Select(p => string.Create(
                CultureInfo.InvariantCulture,
                $"{p.Name}@{p.Value.GetProperty("x").GetDouble():G},{p.Value.GetProperty("y").GetDouble():G}")));
            actualBones.Should().Be(bones, $"{rig} bones are the attachment points of clips, gear and held items");

            string actualClips = root.TryGetProperty("animations", out JsonElement animations)
                ? string.Join(' ', animations.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal))
                : "<" + root.GetProperty("animationsFrom").GetString();
            actualClips.Should().Be(clips, $"{rig} must keep every clip");
        }
    }

    private static int ShapeCount(string file)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
        return doc.RootElement.GetProperty("shapes").GetArrayLength();
    }
}
