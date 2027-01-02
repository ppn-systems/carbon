// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Actors;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compilation.Rigs;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering.Rigs;
using Carbon.App.VectorArt.Rendering.Shapes;
using Carbon.Contracts.Entities.Presence;
using Carbon.App.Scenes.InWorld;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The redraw of the creatures (prompt 150): seven monsters are species of their own, the villagers only idle and walk,
/// and rank and rage are worn on the body instead of circles around it.
/// </summary>
public sealed class CreatureRedrawTests
{
    private static readonly Lazy<string> s_artRoot = new(() =>
        VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources) ?? throw new InvalidOperationException("art root not found"));

    [Theory]
    [InlineData("tidecaller_hydra", 87, "-9.5,-31.4 9.5,-31.4", "mire_matriarch")]
    [InlineData("reef_siren", 68, "-1.7,-20.2 1.7,-20.2", "bloom_moth")]
    [InlineData("tundra_yeti", 68, "-3,-29.4 3,-29.4", "moss_warden")]
    [InlineData("sun_scarab_pharaoh", 52, "-2.6,-35.8 2.6,-35.8", "crimson_overlord")]
    [InlineData("gnoll_raider", 46, "-2.2,-24 2.2,-24", "orc_warlord")]
    [InlineData("gnoll_trapper", 41, "-2.2,-24 2.2,-24", "orc_shaman")]
    [InlineData("gnoll_warchief", 46, "-2.2,-24 2.2,-24", "orc_warlord")]
    public void RedrawnMonster_OwnsItsClips_AndKeepsEyesTimingAndShapeBudget(string id, int shapeBudget, string eyes, string formerDonor)
    {
        using JsonDocument rig = Read($"monsters/{id}.cvg.json");
        using JsonDocument donor = Read($"monsters/{formerDonor}.cvg.json");

        string? donorFile = rig.RootElement.TryGetProperty("animationsFrom", out JsonElement from) ? from.GetString() : null;
        donorFile?.Should().StartWith(Family(id), "clips are only shared inside one family");

        using JsonDocument own = Read("monsters/" + (donorFile ?? (id + ".cvg.json")));
        CompiledVectorRig figure = RigCompiler.Compile(Path.Combine(s_artRoot.Value, "monsters", id + ".cvg.json"), "t", 1, "#FFFFFF");
        Enum.GetValues<RigView>().Max(view => figure.Shapes.Count(s => s.IsSeenFrom(view)))
            .Should().BeLessThanOrEqualTo(shapeBudget, "no view of the calm figure draws more than it may");

        string.Join(' ', rig.RootElement.GetProperty("markers").GetProperty("eyes").EnumerateArray()
                .Select(static e => FormattableString.Invariant($"{e.GetProperty("x").GetDouble():G},{e.GetProperty("y").GetDouble():G}")))
            .Should().Be(eyes, "the night glow and the name anchor stay where they were");

        JsonElement clips = own.RootElement.GetProperty("animations");
        foreach (JsonProperty clip in donor.RootElement.GetProperty("animations").EnumerateObject())
        {
            if (clip.Value.TryGetProperty("phaseMarks", out JsonElement marks))
            {
                JsonElement mine = clips.GetProperty(clip.Name);
                mine.GetProperty("phaseMarks").GetRawText().Replace(" ", "", StringComparison.Ordinal).ReplaceLineEndings("")
                    .Should().Be(marks.GetRawText().Replace(" ", "", StringComparison.Ordinal).ReplaceLineEndings(""), $"{clip.Name} is timed by the server");
                mine.GetProperty("duration").GetDouble().Should().Be(clip.Value.GetProperty("duration").GetDouble());
            }
        }
    }

    [Fact]
    public void EveryBoss_ChangesItsOwnBodyInPhaseTwoAndInRage()
    {
        // The keeper of the Root Fire is drawn ahead of its entry in monsters.json.
        string[] bosses = [.. BossRigFiles().Append(Path.Combine(s_artRoot.Value, "monsters", "root_fire_keeper.cvg.json")).Distinct()];
        bosses.Should().HaveCountGreaterThanOrEqualTo(11);

        foreach (string file in bosses)
        {
            CompiledVectorRig rig = RigCompiler.Compile(file, "t", 1, "#FFFFFF");
            string name = Path.GetFileName(file);

            rig.SecondPhaseArt.Should().NotBeNull(name);
            rig.RageArt.Should().NotBeNull(name);
            rig.SecondPhaseArt!.EyeGlow.Should().Be(new ColorRgba(255, 176, 32, 255), name);
            rig.RageArt!.EyeGlow.Should().Be(new ColorRgba(255, 59, 48, 255), name);
            rig.RageArt.Shapes.Length.Should().BeGreaterThan(rig.Shapes.Length, $"cracks and spines appear on {name}");
            rig.RageArt.LowShapes.Should().HaveCount(rig.Shapes.Length, $"Low swaps the palette of {name} and adds no shapes");
        }
    }

    [Fact]
    public void TheKeeperOfTheRootFire_StandsAtLeastTwiceAsHighAsTheHero()
    {
        using JsonDocument keeper = Read("monsters/root_fire_keeper.cvg.json");
        using JsonDocument hero = Read("characters/base_hero.cvg.json");

        keeper.RootElement.GetProperty("worldHeight").GetDouble()
            .Should().BeGreaterThanOrEqualTo(2 * hero.RootElement.GetProperty("worldHeight").GetDouble());
    }

    [Theory]
    [InlineData("\"tag\": \"phase3\"", null)]
    [InlineData(null, "\"calm\": {}")]
    public void RigWithAnUnknownPhaseTagOrKey_IsRejected(string? shapeTag, string? paletteKey)
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".cvg.json");
        string tag = shapeTag is null ? "" : ", " + shapeTag;
        File.WriteAllText(path, $$"""
            {
              "schemaVersion": 1, "id": "t", "designHeight": 10, "worldHeight": 10, "headTopOffset": 9, "accentColor": "#FFFFFF",
              "bonePivots": { "root": { "x": 0, "y": 0 } },
              "palette": {},
              "phasePalettes": { {{paletteKey}} },
              "shapes": [ { "kind": "rect", "bone": "root", "x": 0, "y": 0, "w": 2, "h": 2, "color": "#FFFFFF"{{tag}} } ],
              "animations": { "idle": { "duration": 1, "loop": true, "tracks": [ { "t": 0, "bones": {} } ] } }
            }
            """);
        try
        {
            Action compile = () => RigCompiler.Compile(path, "t", 1, "#FFFFFF");

            compile.Should().Throw<InvalidDataException>().WithMessage(shapeTag is null ? "*phasePalettes key*" : "*shape tag*");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(MonsterRank.Veteran, RigOverlay.Veteran, false)]
    [InlineData(MonsterRank.Elite, RigOverlay.Elite | RigOverlay.EliteCrown, true)]
    [InlineData(MonsterRank.Champion, RigOverlay.Champion, true)]
    [InlineData(MonsterRank.Mythic, RigOverlay.Mythic, true)]
    [InlineData(MonsterRank.Normal, RigOverlay.None, false)]
    public void Rank_IsWornOnTheBody(MonsterRank rank, object expected, bool headTaken)
    {
        RigRankLook.RankOverlays(rank, eliteRig: false).Should().Be((RigOverlay)expected);
        RigRankLook.IsRankMarked(rank).Should().Be(headTaken, "an event hat may not sit on a marked head");
    }

    [Theory]
    [InlineData(RigOverlay.Veteran, 18, 47, 73)]
    [InlineData(RigOverlay.Elite, 110, 73, 19)]
    [InlineData(RigOverlay.Champion, 76, 38, 125)]
    [InlineData(RigOverlay.Mythic, 115, 23, 45)]
    [InlineData(RigOverlay.EliteCrown, 0, 0, 0)]
    public void RankInk_MixesSixtyPercentIntoTheOutline(object overlays, byte r, byte g, byte b) =>
        RigRankLook.InkOutline(new ColorRgba(0, 0, 0, 255), (RigOverlay)overlays).Should().Be(new ColorRgba(r, g, b, 255));

    [Theory]
    [InlineData(100f, false, RigOverlay.EliteCrown)]
    [InlineData(60f, false, RigOverlay.EliteCrown | RigOverlay.BossPhaseTwo)]
    [InlineData(30f, false, RigOverlay.EliteCrown | RigOverlay.Rage)]
    [InlineData(0f, true, RigOverlay.EliteCrown | RigOverlay.Rage | RigOverlay.Fallen)]
    public void Boss_KeepsItsPhaseLook_AlsoWhileItFalls(float health, bool fallen, object expected) =>
        RigRankLook.Lasting(MonsterRank.Boss, eliteRig: false, health, 100f, fallen).Should().Be((RigOverlay)expected);

    [Fact]
    public void Flames_AreTenSquareTonguesInThreeClusters_WideAtTheFoot()
    {
        for (int frame = 0; frame < RageFlames.Frames; frame++)
        {
            FlameTongue[] tongues = [.. Enumerable.Range(0, RageFlames.Count).Select(i => RageFlames.Tongue(i, frame))];

            tongues.Should().HaveCount(10);
            tongues.Select(static t => t.Cluster).Distinct().Should().BeEquivalentTo([-1, 0, 1]);
            foreach (FlameTongue tongue in tongues)
            {
                tongue.Height.Should().BeInRange(2, 6);
                tongue.Width.Should().BeInRange(3, 4);
                RageFlames.RowWidth(in tongue, 0).Should().Be(tongue.Width);
                RageFlames.RowWidth(in tongue, tongue.Height - 1).Should().Be(1);
            }
        }

        RageFlames.Tongue(0, 0).Height.Should().NotBe(RageFlames.Tongue(0, 1).Height, "the flames flicker");
    }

    [Theory]
    [InlineData(0f, false, 0)]
    [InlineData(0.1f, false, 1)]
    [InlineData(0.2f, false, 2)]
    [InlineData(0.28f, false, 0)]
    [InlineData(0.1f, true, 0)]
    public void Flames_ChangeEveryNinetyMilliseconds_UnlessHeldStill(float time, bool still, int frame) =>
        RageFlames.FrameAt(time, still).Should().Be(frame);

    [Theory]
    [InlineData(RigOverlay.Rage, false, true)]
    [InlineData(RigOverlay.Rage, true, false)]
    [InlineData(RigOverlay.Rage | RigOverlay.Fallen, false, false)]
    [InlineData(RigOverlay.BossPhaseTwo, false, false)]
    public void Flames_BurnOnlyOnALivingRage_AboveLow(object overlays, bool low, bool burns) =>
        RageFlames.Burns((RigOverlay)overlays, low).Should().Be(burns);

    [Theory]
    [InlineData(RigOverlay.Champion, false, "Horns")]
    [InlineData(RigOverlay.Champion, true, "None")]
    [InlineData(RigOverlay.Mythic, false, "Shards")]
    [InlineData(RigOverlay.Mythic, true, "None")]
    [InlineData(RigOverlay.Elite | RigOverlay.EliteCrown, true, "Crown")]
    public void Low_DrawsNeitherHornsNorShards(object overlays, bool low, string mark) =>
        RigRankLook.HeadMark((RigOverlay)overlays, low).ToString().Should().Be(mark);

    [Fact]
    public void Shards_BobSixTenthsOfAUnit_AndStandWhenStill()
    {
        RigRankLook.ShardBob(0.3f, still: false).Should().BeApproximately(0.6f, 0.001f);
        RigRankLook.ShardBob(0.9f, still: false).Should().BeApproximately(-0.6f, 0.001f);
        RigRankLook.ShardBob(0.3f, still: true).Should().Be(0f);
    }

    [Theory]
    [InlineData("tidecaller_hydra")]
    [InlineData("reef_siren")]
    [InlineData("tundra_yeti")]
    [InlineData("sun_scarab_pharaoh")]
    [InlineData("gnoll_raider")]
    [InlineData("gnoll_trapper")]
    [InlineData("gnoll_warchief")]
    public void HeadMarks_StandAboveEverythingTheBodyDraws(string id)
    {
        CompiledVectorRig rig = RigCompiler.Compile(
            Path.Combine(s_artRoot.Value, "monsters", id + ".cvg.json"), "t", 1, "#FFFFFF");
        using JsonDocument doc = Read($"monsters/{id}.cvg.json");
        float highest = doc.RootElement.GetProperty("shapes").EnumerateArray()
            .Where(static s => s.GetProperty("bone").GetString() is "head" or "headgear" or "body" or "cape")
            .Min(static s => Top(s));

        // The horns reach one unit below their anchor, lower than the crown and the shards do.
        (RigRankLook.MarkAnchor(rig.Markers.Crown, rig.DrawnTop).Y + 1f).Should().BeLessThanOrEqualTo(highest + 0.001f);
    }

    [Fact]
    public void RageAndPhaseTwo_PickTheirArt()
    {
        RigOverlayPainter.PhaseOf(RigOverlay.Rage | RigOverlay.BossPhaseTwo).Should().Be(RigPhase.Rage);
        RigOverlayPainter.PhaseOf(RigOverlay.BossPhaseTwo).Should().Be(RigPhase.Second);
        RigOverlayPainter.PhaseOf(RigOverlay.Champion).Should().Be(RigPhase.Calm);
    }

    [Theory]
    [InlineData("magma_tortoise")]
    [InlineData("kiln_hound")]
    [InlineData("shard_stag")]
    [InlineData("prism_weaver")]
    public void WhatGlowed_HasGoneOut_WhenItDies(string id)
    {
        CompiledVectorRig rig = RigCompiler.Compile(
            Path.Combine(s_artRoot.Value, "monsters", id + ".cvg.json"), "t", 1, "#FFFFFF");

        RigOverlayPainter.PhaseOf(RigOverlay.Fallen).Should().Be(RigPhase.Fallen);
        RigPhaseArt dead = rig.ArtFor(RigPhase.Fallen)!;
        dead.Shapes.Should().HaveSameCount(rig.Shapes);
        dead.Shapes.Select(static s => s.Color).Should().NotEqual(rig.Shapes.Select(static s => s.Color));
    }

    [Theory]
    [InlineData("magma_tortoise", (int)RigPhase.Fallen)]
    [InlineData("abyss_leviathan", (int)RigPhase.Rage)]
    public void OneThatDiesEnraged_WearsItsFallenArtWhereItHasOne(string id, int expected)
    {
        CompiledVectorRig rig = RigCompiler.Compile(
            Path.Combine(s_artRoot.Value, "monsters", id + ".cvg.json"), "t", 1, "#FFFFFF");
        RigOverlay dead = RigOverlay.Rage | RigOverlay.BossPhaseTwo | RigOverlay.Fallen;

        RigOverlayPainter.PhaseOf(dead, rig).Should().Be((RigPhase)expected);
        RigShapeChoice.Of(rig, dead, full: true).Should().BeSameAs(rig.ArtFor((RigPhase)expected)!.Shapes);
    }

    [Theory]
    [InlineData(false, false, RigOverlay.None)]
    [InlineData(true, false, RigOverlay.Still)]
    [InlineData(false, true, RigOverlay.Still)]
    public void ReducedFlashesOrMotion_HoldFlamesAndShardsStill(bool reduceFlashes, bool reduceMotion, object expected)
    {
        ImpactFeelOptions feel = new(ScreenShake: true, reduceFlashes, reduceMotion);

        WorldActorRenderer.StillOverlay(feel).Should().Be((RigOverlay)expected);
    }

    private static string ShippedConfig(string file)
    {
        for (string? dir = AppContext.BaseDirectory; dir is not null; dir = Directory.GetParent(dir)?.FullName)
        {
            string candidate = Path.Combine(dir, "resources", "config", file);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException(file);
    }

    private static string Family(string? id) => id is null ? "" : id[..(id.IndexOf('_', StringComparison.Ordinal) + 1)];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReduceMotionSetting_HoldsIdleFlamesAndShards(bool reduceMotion)
    {
        string path = Path.GetTempFileName();
        try
        {
            SettingsFiles.Write(path, s => s.Display.ReduceMotion = reduceMotion);
            ImpactFeelOptions feel = WorldPicture.FeelOf(SettingsFiles.Load(path));
            bool still = (WorldActorRenderer.StillOverlay(feel) & RigOverlay.Still) != 0;

            WorldActorRenderer.IdleTime(feel, "idle", 1.3f).Should().Be(reduceMotion ? 0f : 1.3f);
            WorldActorRenderer.IdleTime(feel, "walk", 1.3f).Should().Be(1.3f, "walking still reads as walking");
            RageFlames.FrameAt(0.1f, still).Should().Be(reduceMotion ? 0 : 1);
            RigRankLook.ShardBob(0.3f, still).Should().BeApproximately(reduceMotion ? 0f : 0.6f, 0.001f);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static float Top(JsonElement shape)
    {
        if (shape.TryGetProperty("points", out JsonElement points))
        {
            return points.EnumerateArray().Min(static p => p[1].GetSingle());
        }

        float y = shape.GetProperty("y").GetSingle();
        return shape.GetProperty("kind").GetString() switch
        {
            "ellipse" or "ring" => y - shape.GetProperty("ry").GetSingle(),
            "line" or "capsule" => MathF.Min(y, shape.GetProperty("y2").GetSingle()) - (shape.GetProperty("thickness").GetSingle() * 0.5f),
            _ => y,
        };
    }

    private static string[] BossRigFiles()
    {
        using JsonDocument config = JsonDocument.Parse(File.ReadAllText(ShippedConfig("monsters.json")));
        using JsonDocument catalog = Read("catalog.cvg.json");
        HashSet<int> bosses = [.. config.RootElement.GetProperty("monsters").EnumerateArray()
            .Where(static m => m.TryGetProperty("isBoss", out JsonElement boss) && boss.GetBoolean())
            .Select(static m => m.GetProperty("archetypeId").GetInt32())];

        return [.. catalog.RootElement.GetProperty("monsters").EnumerateArray()
            .Where(m => bosses.Contains(m.GetProperty("archetypeId").GetInt32()))
            .Select(static m => Path.Combine(s_artRoot.Value, m.GetProperty("file").GetString()!))];
    }

    private static JsonDocument Read(string relativePath) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(s_artRoot.Value, relativePath)));
}
