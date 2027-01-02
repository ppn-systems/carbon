// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Carbon.App.VectorArt;
using FluentAssertions;
using Nalix.Codec.Security.Hashing;
using Xunit;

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
    //  - Keyframes: first 16 hex chars of Keccak-256 over the raw "animations" JSON text ("-" when borrowed), so any
    //    keyframe edit (time, bone delta, rotation, scale, easing) fails the test.
    // The biome signature rigs (archetypes 118-125, prompt #12) and the world boss rigs (126-128, prompt #14) were captured
    // when they were added. The round 4 animation pass (ADR-063: stride lengths, gaits, attack body mechanics, new clips)
    // re-captured Keyframes and Clips on purpose; bones and sizes are unchanged.
    // The round 4 monsters and bosses (archetypes 129-140) borrow the clips of the rig they were drawn from (animationsFrom),
    // except the seven that prompt 150 redrew as species of their own: hydra, siren (which gained a cape bone for her
    // hair), yeti, pharaoh and the gnolls have their own clips; the warchief borrows those of the raider.
    // ADR-158 (a pose for each way a monster strikes) re-captured Clips and Keyframes of the rigs it drew poses for.
    // ADR-179 (bodies that move well) re-captured Keyframes of the rigs whose walk it retuned so that the feet hold, and
    // Clips of the three that gained a gallop.
    // The underworld species (archetypes 146-154, prompt #463) were captured when they were drawn.
    private static readonly Dictionary<string, RigBaseline> s_baseline = new(StringComparer.Ordinal)
    {
        ["monsters/abyss_eel.cvg.json"] = new("root@0,0 tail@-4,-5 body@0,-6 head@6,-8 headgear@6,-13 aura@4.6,-19.4", "attack attack_leap attack_spell idle walk", "22/26", "BE05DE73FFC2196B"),
        ["monsters/abyss_leviathan.cvg.json"] = new("root@0,0 tail@-14,-10 armBack@-6,-6 armFront@6,-6 body@0,-12 head@10,-16 headgear@10,-22 aura@2,-16", "attack attack_leap attack_spell idle walk", "40/64", "2DC5CD3DC78FD343"),
        ["monsters/ash_wraith.cvg.json"] = new("root@0,0 cape@0,-20 body@0,-18 armBack@-8,-22 armFront@8,-22 head@0,-29 headgear@0,-33 aura@0,-16", "attack attack_cast attack_spell idle walk", "38/42", "A6C0DE2E8A091BB8"),
        ["monsters/bloom_moth.cvg.json"] = new("root@0,0 tail@0,-12 body@0,-15 armBack@-1.5,-17 armFront@1.5,-17 head@0,-20 headgear@0,-23 aura@0,-15", "attack attack_cast attack_spell idle rest shake walk", "31/30", "161575574A4A74D6"),
        ["monsters/bog_lurker.cvg.json"] = new("root@0,0 tail@-10,-6 legLeft@-7,-4.5 legRight@-5,-4.5 body@0,-6.5 armBack@5,-4.5 armFront@7,-4.5 head@8,-7.5 headgear@8,-11", "attack attack_leap idle walk", "20/24", "D037E4D20B6AFD25"),
        ["monsters/cinder_salamander.cvg.json"] = new("root@0,0 tail@-9.5,-7.5 legLeft@-6,-5.5 legRight@-4,-5.5 body@0,-8 armBack@5,-5.5 armFront@7,-5.5 head@8.5,-9 headgear@7,-12.5", "attack attack_spell idle walk", "22/28", "4906F98CBAC1B25A"),
        ["monsters/crimson_demon.cvg.json"] = new("root@0,0 cape@0,-22 legLeft@-3.8,-10.5 legRight@3.8,-10.5 body@0,-16.5 armBack@-7.4,-21 armFront@7.6,-21 head@0,-25 headgear@0,-30 aura@0,-24", "attack attack_leap attack_slam attack_spell idle walk", "36/39", "A3B65D2A359C7C02"),
        ["monsters/crimson_overlord.cvg.json"] = new("root@0,0 cape@0,-28 legLeft@-5.4,-13.5 legRight@5.4,-13.5 body@0,-22 armBack@-11.5,-29 armFront@11.5,-29 head@0,-34 headgear@0,-39 aura@0,-26", "attack attack_cast attack_leap attack_slam attack_spell idle walk", "48/62", "C443036ECA79F390"),
        ["monsters/death_knight.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-2.8,-9.8 legRight@2.8,-9.8 body@0,-14.5 armBack@-5.6,-18.5 armFront@5.8,-18.5 head@0,-22 headgear@0,-27 aura@0,-22", "attack attack_slam attack_spell idle walk", "32/36", "D00F641281FCA090"),
        ["monsters/drift_jelly.cvg.json"] = new("root@0,0 cape@0,-14 body@0,-14 head@0,-17 headgear@0,-27 aura@0,-18", "attack attack_slam attack_spell idle walk", "28/30", "6E3FF63514424A4D"),
        ["monsters/dune_scorpion.cvg.json"] = new("root@0,0 tail@-7,-8 legLeft@-2,-5 legRight@1,-5 body@0,-7 armBack@5,-8 armFront@6,-7 head@6,-8 headgear@6,-11", "attack attack_cast idle walk", "26/30", "0BF77CC653B05470"),
        ["monsters/elder_rootwarden.cvg.json"] = new("root@0,0 cape@0,-52 legLeft@-8,-18 legRight@8,-18 body@0,-28 armBack@-11.5,-38 armFront@11.5,-38 head@0,-46 headgear@0,-52 aura@0,-30", "attack attack_cast attack_leap attack_spell idle walk", "62/74", "E0F6A87D64B3A76D"),
        ["monsters/frost_wolf.cvg.json"] = new("root@0,0 tail@-8.8,-13 legLeft@-6.5,-10 legRight@5.5,-10 body@0,-13.5 armBack@-4.2,-10 armFront@4.2,-10 head@3,-17.5 headgear@3,-23", "attack attack_leap attack_spell idle rest rest_side run shake walk", "32/35", "64F37DD4BC7FC760"),
        ["monsters/glacial_titan.cvg.json"] = new("root@0,0 cape@0,-28 legLeft@-6,-13.5 legRight@6,-13.5 body@0,-22 armBack@-12.5,-29 armFront@12.5,-29 head@0,-34.5 headgear@0,-39.5 aura@0,-25", "attack attack_cast attack_leap attack_slam attack_spell idle walk", "48/64", "926022A137FC4CBF"),
        ["monsters/mire_matriarch.cvg.json"] = new("root@0,0 cape@0,-30 tail@19,-17.5 legLeft@-15,-9 legRight@15,-9 body@0,-17 armBack@-10,-9 armFront@10,-9 head@0,-25 headgear@0,-31 aura@0,-18", "attack attack_leap attack_spell idle walk", "44/60", "3E786FAB7B61F395"),
        ["monsters/moss_warden.cvg.json"] = new("root@0,0 legLeft@-4,-10 legRight@4,-10 body@0,-18 armBack@-8.5,-26 armFront@8.5,-26 head@0,-30 headgear@0,-35 aura@0,-19", "attack attack_slam idle walk", "42/46", "86A579BE47DE83A2"),
        ["monsters/orc_shaman.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-3.2,-9.5 legRight@3.2,-9.5 body@0,-14.8 armBack@-6.2,-18.5 armFront@6.4,-18.5 head@0,-22.8 headgear@0,-28 aura@0,-22.5", "attack attack_cast attack_spell idle walk", "33/35", "2AFB969C8762146C"),
        ["monsters/orc_warlord.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-3.2,-9.5 legRight@3.2,-9.5 body@0,-14.8 armBack@-6.2,-18.5 armFront@6.4,-18.5 head@0,-22.8 headgear@0,-28 aura@0,-22.5", "attack attack_leap attack_slam attack_spell idle walk", "33/46", "EA596E145543D752"),
        ["monsters/piranha_slime.cvg.json"] = new("root@0,0 body@0,-1.5 head@0,-8 headgear@0,-15 aura@0,-9", "attack attack_leap idle walk", "22/24", "1B5D63169F896CE7"),
        ["monsters/rock_golem.cvg.json"] = new("root@0,0 legLeft@-6.2,-13 legRight@6.2,-13 body@0,-22 armBack@-12,-28 armFront@12,-28 head@0,-33.5 aura@0,-22", "attack attack_slam idle rest shake walk", "42/46", "8330B066835489C9"),
        ["monsters/shade_panther.cvg.json"] = new("root@0,0 tail@-10.5,-13 legLeft@-7,-10 legRight@-5,-10 body@0,-12.5 armBack@5,-10 armFront@7,-10 head@8,-16 headgear@8,-21", "attack attack_leap idle run walk", "27/32", "F585D7951F9EC7AB"),
        ["monsters/shore_crab.cvg.json"] = new("root@0,0 legLeft@0,-4 body@0,-6 armBack@-8,-6 armFront@8,-6 head@0,-11 headgear@0,-18 aura@0,-8", "attack attack_cast idle walk", "20/22", "4BC781F176365B64"),
        ["monsters/skeleton_archer.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-2.8,-9.8 legRight@2.8,-9.8 body@0,-14.5 armBack@-5.6,-18.5 armFront@5.8,-18.5 head@0,-22 headgear@0,-27 aura@0,-22", "attack attack_bow idle walk", "32/33", "807BD946F61D7BC0"),
        ["monsters/slime_king.cvg.json"] = new("root@0,0 body@0,-1.5 head@0,-10 headgear@0,-17.5 aura@0,-10", "attack attack_leap attack_spell idle walk", "24/40", "9464ED2CF4D90570"),
        ["monsters/storm_harpy.cvg.json"] = new("root@0,0 tail@0,-11 legLeft@-2.6,-11 legRight@2.6,-11 body@0,-17 armBack@-4.6,-22 armFront@4.6,-22 head@0,-25 headgear@0,-29.5 aura@0,-20", "attack attack_cast attack_leap idle walk", "36/38", "83CB129E77BBC5EC"),
        ["monsters/tempest_roc.cvg.json"] = new("root@0,0 cape@0,-30 tail@0,-16 legLeft@-5,-14 legRight@5,-14 body@0,-25 armBack@-8,-33 armFront@8,-33 head@0,-40 headgear@0,-46 aura@0,-28", "attack attack_cast attack_leap attack_spell idle walk", "58/76", "E97B38D1EA87BABC"),
        ["monsters/thornback_boar.cvg.json"] = new("root@0,0 tail@-10.5,-13 legLeft@-6,-7 legRight@-4.5,-7 body@0,-11 armBack@5,-7 armFront@6.8,-7 head@7,-12 headgear@7,-17", "attack attack_leap idle rest rest_side run shake walk", "26/30", "F5B8BA7BF7FA2105"),
        ["monsters/wild_slime.cvg.json"] = new("root@0,0 body@0,-1.5 head@0,-10 headgear@0,-17.5 aura@0,-10", "attack attack_leap attack_spell idle rest shake walk", "24/25", "C806C2A4FFAEAC6B"),
        // The one that follows (ADR-231) was captured when it was drawn.
        ["monsters/gloam_stalker.cvg.json"] = new("root@0,0 cape@0,-22 body@0,-14 tail@-8,-17 head@0,-23 headgear@0,-15.2 legLeft@-3,-14 legRight@3,-14 armBack@-4.8,-22.5 armFront@4.8,-22.5 aura@0,-22", "attack attack_leap death idle run walk", "36/46", "AB2EEE9FDE8C9FCD"),
        ["monsters/tide_reaver.cvg.json"] = new("root@0,0 tail@-10,-6 legLeft@-7,-4.5 legRight@-5,-4.5 body@0,-6.5 armBack@5,-4.5 armFront@7,-4.5 head@8,-7.5 headgear@8,-11", "<bog_lurker.cvg.json", "20/25.2", "-"),
        ["monsters/sand_crawler_hatchling.cvg.json"] = new("root@0,0 legLeft@0,-4 body@0,-6 armBack@-8,-6 armFront@8,-6 head@0,-11 headgear@0,-18 aura@0,-8", "walk", "20/17.6", "8829A17F0D30283E"),
        ["monsters/plains_stalker_hound.cvg.json"] = new("root@0,0 tail@-8.8,-13 legLeft@-6.5,-10 legRight@5.5,-10 body@0,-13.5 armBack@-4.2,-10 armFront@4.2,-10 head@3,-17.5 headgear@3,-23", "walk", "32/31.5", "9F5B132192CA04FE"),
        ["monsters/gnoll_raider.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-3.2,-9.5 legRight@3.2,-9.5 body@0,-14.8 armBack@-6.2,-18.5 armFront@6.4,-18.5 head@0,-22.8 headgear@0,-28 aura@0,-22.5", "attack attack_leap attack_slam attack_spell idle walk", "33/46", "291E8AAF8CBD12B1"),
        ["monsters/gnoll_trapper.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-3.2,-9.5 legRight@3.2,-9.5 body@0,-14.8 armBack@-6.2,-18.5 armFront@6.4,-18.5 head@0,-22.8 headgear@0,-28 aura@0,-22.5", "attack attack_cast attack_spell idle walk", "33/33.2", "15969497536E109C"),
        ["monsters/dust_djinn.cvg.json"] = new("root@0,0 cape@0,-20 body@0,-18 armBack@-8,-22 armFront@8,-22 head@0,-29 headgear@0,-33 aura@0,-16", "<ash_wraith.cvg.json", "38/44.1", "-"),
        ["monsters/sand_wyrm.cvg.json"] = new("root@0,0 tail@-4,-5 body@0,-6 head@6,-8 headgear@6,-13 aura@4.6,-19.4", "<abyss_eel.cvg.json", "22/41.6", "-"),
        ["monsters/tundra_yeti.cvg.json"] = new("root@0,0 legLeft@-4,-10 legRight@4,-10 body@0,-18 armBack@-8.5,-26 armFront@8.5,-26 head@0,-30 headgear@0,-35 aura@0,-19", "attack attack_slam idle walk", "42/46", "55FF8B6C3D0B3134"),
        ["monsters/reef_siren.cvg.json"] = new("root@0,0 tail@0,-12 body@0,-15 armBack@-1.5,-17 armFront@1.5,-17 head@0,-20 headgear@0,-23 aura@0,-15 cape@0,-24", "attack attack_cast attack_slam attack_spell idle walk", "31/30", "867B804A3C1AB6D7"),
        ["monsters/sun_scarab_pharaoh.cvg.json"] = new("root@0,0 cape@0,-28 legLeft@-5.4,-13.5 legRight@5.4,-13.5 body@0,-22 armBack@-11.5,-29 armFront@11.5,-29 head@0,-34 headgear@0,-39 aura@0,-26", "attack attack_cast attack_leap attack_slam attack_spell idle walk", "48/62", "9D12C3C039B8D028"),
        ["monsters/tidecaller_hydra.cvg.json"] = new("root@0,0 cape@0,-30 tail@19,-17.5 legLeft@-15,-9 legRight@15,-9 body@0,-17 armBack@-10,-9 armFront@10,-9 head@0,-25 headgear@0,-31 aura@0,-18", "attack attack_leap attack_spell idle walk", "44/60", "8FA8CB7D12F81267"),
        ["monsters/gnoll_warchief.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-3.2,-9.5 legRight@3.2,-9.5 body@0,-14.8 armBack@-6.2,-18.5 armFront@6.4,-18.5 head@0,-22.8 headgear@0,-28 aura@0,-22.5", "<gnoll_raider.cvg.json", "33/62.1", "-"),
        ["monsters/blood_bat.cvg.json"] = new("root@0,0 tail@0,-12 body@0,-15 armBack@-1.5,-17 armFront@1.5,-17 head@0,-20 headgear@0,-23 aura@0,-15", "<bloom_moth.cvg.json", "31/26", "-"),
        ["monsters/crypt_spider.cvg.json"] = new("root@0,0 legLeft@0,-4 body@0,-6 armBack@-8,-6 armFront@8,-6 head@0,-11 headgear@0,-18 aura@0,-8", "walk", "20/25", "E3B63565A5C1B097"),
        ["monsters/bone_stalker.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-3.2,-9.5 legRight@3.2,-9.5 body@0,-14.8 armBack@-6.2,-18.5 armFront@6.4,-18.5 head@0,-22.8 headgear@0,-28 aura@0,-22.5", "walk", "33/39", "950C693FAAFB30F8"),
        ["monsters/abyss_gazer.cvg.json"] = new("root@0,0 cape@0,-20 body@0,-18 armBack@-8,-22 armFront@8,-22 head@0,-29 headgear@0,-33 aura@0,-16", "<ash_wraith.cvg.json", "38/41", "-"),
        ["monsters/crypt_warden.cvg.json"] = new("root@0,0 cape@0,-20 legLeft@-2.8,-9.8 legRight@2.8,-9.8 body@0,-14.5 armBack@-5.6,-18.5 armFront@5.8,-18.5 head@0,-22 headgear@0,-27 aura@0,-22", "<death_knight.cvg.json", "32/54", "-"),
        ["monsters/glowcap_brute.cvg.json"] = new("root@0,0 legLeft@-6,-12 legRight@6,-12 body@0,-18 armBack@-12,-28 armFront@12,-28 head@0,-28 headgear@0,-34 cape@0,-28 tail@0,-28 aura@0,-26", "attack attack_slam fallen_back fallen_front give_up glad hurt_back hurt_front idle look_round notice roll_shoulders walk weary", "52/58", "D2160E7ABEAA1968"),
        ["monsters/spore_drifter.cvg.json"] = new("root@0,0 body@0,-25 head@0,-24 headgear@0,-41 armBack@-8,-27 armFront@8,-27 legLeft@-5,-17 legRight@5,-17 tail@0,-16 aura@0,-25 cape@0,-28", "attack attack_cast fallen_back fallen_front fold_wing give_up glad hurt_back hurt_front idle look_round notice walk weary", "46/50", "BFF5DCC6A47B245C"),
        ["monsters/gloom_snapper.cvg.json"] = new("root@0,0 legLeft@-16,-6 legRight@16,-6 body@0,-10 head@0,-8 headgear@0,-18 armBack@-13,-13 armFront@-13,-10 tail@-2,-28 cape@0,0 aura@0,-14", "attack emerge fallen_back fallen_front give_up glad hidden hurt_back hurt_front idle notice sniff stretch walk weary", "34/36", "FFA12956306AD7D5"),
        ["monsters/pale_wader.cvg.json"] = new("root@0,0 legLeft@-4,-28 legRight@4,-28 body@0,-32 head@0,-38 headgear@0,-50 armFront@4,-36 armBack@8,-52 cape@3,-36 tail@-6,-32 aura@0,-36", "attack fallen_back fallen_front give_up glad hurt_back hurt_front idle look_round notice shift_weight walk weary", "56/60", "D360D3A718E7BB3B"),
        ["monsters/shard_stag.cvg.json"] = new("root@0,0 legLeft@-7,-17 legRight@7,-17 body@0,-20 armBack@-4,-17 armFront@4,-17 head@0,-28 headgear@0,-20 cape@7,-24 tail@-14,-24 aura@0,-30", "attack attack_leap fallen_back fallen_front give_up glad hurt_back hurt_front idle notice sniff stretch walk weary", "52/54", "7C215B0D7C9BAB9E"),
        ["monsters/prism_weaver.cvg.json"] = new("root@0,0 legLeft@-7,-13 legRight@7,-13 body@0,-20 head@0,-12 headgear@0,-28 armBack@-5,-12 armFront@5,-12 aura@0,-24 cape@0,-14 tail@-9,-18", "attack attack_cast fallen_back fallen_front give_up glad hurt_back hurt_front idle notice sidle snap_claws walk weary", "38/42", "6DBEC6EC22D01F6B"),
        ["monsters/magma_tortoise.cvg.json"] = new("root@0,0 legLeft@-14,-12 legRight@14,-12 body@0,-12 armBack@-19,-14 armFront@19,-14 head@0,-14 headgear@0,-30 cape@0,-2 tail@0,-14 aura@0,-34", "attack attack_slam emerge fallen_back fallen_front give_up glad hidden hurt_back hurt_front idle notice sniff stretch walk weary", "42/46", "E74415333A865D28"),
        ["monsters/kiln_hound.cvg.json"] = new("root@0,0 legLeft@-6,-15 legRight@6,-15 body@0,-18 armBack@-5,-15 armFront@5,-15 head@0,-24 headgear@0,-24 cape@0,-18 tail@0,-22 aura@0,-28", "attack attack_leap fallen_back fallen_front give_up glad hurt_back hurt_front idle notice sniff stretch walk weary", "36/38", "5EB106640DC3CB6F"),
        ["monsters/root_fire_keeper.cvg.json"] = new("root@0,0 legLeft@-7,-28 legRight@7,-28 body@0,-30 armBack@-16,-52 armFront@16,-52 head@0,-58 headgear@0,-62 tail@0,-38 cape@0,-1 aura@0,-1", "attack attack_slam attack_spell fallen_back fallen_front give_up glad hurt_back hurt_front idle look_round notice roll_shoulders walk weary", "80/86", "39613567892431A2"),
        ["characters/base_hero.cvg.json"] = new("root@0,0 cape@0,-21 legLeft@-3,-10.4 legRight@3,-10.4 body@0,-15 armBack@-6.2,-19.5 armFront@6.2,-19.5 head@0,-22.5 headgear@0,-28 aura@0,-24", "abed attack bow_shot cast chop dig dig_side dive downed drink drink_side earth_slam eat fell fell_side fish fish_hold fish_side flame_burst guard_aegis hammer hammer_quick hammer_quick_side hammer_side hook idle jab kneel kneel_side lightning_strike mine overhead overhead_pick pluck pluck_side pour pour_side reach reach_both reach_both_side reach_side ride ride_side row row_side run shadow_dash sit slash slash_back slash_fore sleep sow sow_side spin_slash staff_cast steer steer_side swim thrust till till_side volley walk", "34/35", "2FF03F5BCC227CF2"),
        ["characters/human_female.cvg.json"] = new("root@0,0 cape@0,-21 legLeft@-3,-10.4 legRight@3,-10.4 body@0,-15 armBack@-5.3,-19.5 armFront@5.3,-19.5 head@0,-22.5 headgear@0,-28 aura@0,-24", "<base_hero.cvg.json", "34/35", "-"),
    };

    private static readonly Lazy<string> s_artRoot = new(() =>
        VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources) ?? throw new InvalidOperationException("art root not found"));

    [Fact]
    public void AllMonsterRigs_HaveAtLeast30Shapes()
    {
        string[] files = Directory.GetFiles(Path.Combine(s_artRoot.Value, "monsters"), "*.cvg.json");
        files.Should().HaveCount(55, "every shipped monster rig is part of the detail pass");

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
        string keyframes = Convert.ToHexString(Keccak256.HashData(Encoding.UTF8.GetBytes(animations.GetRawText())))[..16];
        return new RigBaseline(bones, clips, size, keyframes);
    }

    private static int ShapeCount(string file)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(file));
        return doc.RootElement.GetProperty("shapes").GetArrayLength();
    }

    private readonly record struct RigBaseline(string Bones, string Clips, string Size, string Keyframes);
}
