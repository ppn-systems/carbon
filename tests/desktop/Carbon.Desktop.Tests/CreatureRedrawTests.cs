// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Rendering;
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
        VectorArtValidator.TryFindArtRootDirectory() ?? throw new InvalidOperationException("art root not found"));

    [Theory]
    [InlineData("tidecaller_hydra", 192, "-9.5,-31.4 9.5,-31.4", "mire_matriarch")]
    [InlineData("reef_siren", 68, "-1.7,-20.2 1.7,-20.2", "bloom_moth")]
    [InlineData("tundra_yeti", 68, "-3,-29.4 3,-29.4", "moss_warden")]
    [InlineData("sun_scarab_pharaoh", 42, "-2.6,-35.8 2.6,-35.8", "crimson_overlord")]
    [InlineData("gnoll_raider", 46, "-2.2,-24 2.2,-24", "orc_warlord")]
    [InlineData("gnoll_trapper", 39, "-2.2,-24 2.2,-24", "orc_shaman")]
    [InlineData("gnoll_warchief", 46, "-2.2,-24 2.2,-24", "orc_warlord")]
    public void RedrawnMonster_OwnsItsClips_AndKeepsEyesTimingAndShapeBudget(string id, int shapeBudget, string eyes, string formerDonor)
    {
        using JsonDocument rig = Read($"monsters/{id}.cvg.json");
        using JsonDocument donor = Read($"monsters/{formerDonor}.cvg.json");

        rig.RootElement.TryGetProperty("animationsFrom", out _).Should().BeFalse($"{id} is not another family redressed");
        rig.RootElement.GetProperty("shapes").EnumerateArray()
            .Count(static s => !s.TryGetProperty("tag", out JsonElement tag) || tag.GetString() == "intact")
            .Should().BeLessThanOrEqualTo(shapeBudget, "the calm figure draws no more than it did");

        string.Join(' ', rig.RootElement.GetProperty("markers").GetProperty("eyes").EnumerateArray()
                .Select(static e => FormattableString.Invariant($"{e.GetProperty("x").GetDouble():G},{e.GetProperty("y").GetDouble():G}")))
            .Should().Be(eyes, "the night glow and the name anchor stay where they were");

        JsonElement clips = rig.RootElement.GetProperty("animations");
        foreach (JsonProperty clip in donor.RootElement.GetProperty("animations").EnumerateObject())
        {
            if (clip.Value.TryGetProperty("phaseMarks", out JsonElement marks))
            {
                JsonElement own = clips.GetProperty(clip.Name);
                own.GetProperty("phaseMarks").GetRawText().Replace(" ", "", StringComparison.Ordinal).ReplaceLineEndings("")
                    .Should().Be(marks.GetRawText().Replace(" ", "", StringComparison.Ordinal).ReplaceLineEndings(""), $"{clip.Name} is timed by the server");
                own.GetProperty("duration").GetDouble().Should().Be(clip.Value.GetProperty("duration").GetDouble());
            }
        }
    }

    [Theory]
    [InlineData("elder", 65)]
    [InlineData("master_blacksmith", 16)]
    [InlineData("village_guard", 64)]
    [InlineData("fortune_teller", 58)]
    [InlineData("auctioneer", 64)]
    public void Villager_OnlyIdlesAndWalks(string id, int shapeBudget)
    {
        using JsonDocument rig = Read($"npcs/{id}.cvg.json");

        rig.RootElement.GetProperty("animations").EnumerateObject().Select(static p => p.Name)
            .Should().BeEquivalentTo(["idle", "walk"], "villagers never fight");
        rig.RootElement.GetProperty("shapes").GetArrayLength().Should().BeLessThanOrEqualTo(shapeBudget);
    }

    [Theory]
    [InlineData("crimson_overlord")]
    [InlineData("glacial_titan")]
    [InlineData("elder_rootwarden")]
    [InlineData("mire_matriarch")]
    [InlineData("tempest_roc")]
    [InlineData("crypt_warden")]
    [InlineData("tidecaller_hydra")]
    [InlineData("sun_scarab_pharaoh")]
    [InlineData("gnoll_warchief")]
    public void PhasedBoss_ChangesItsOwnBodyInPhaseTwoAndInRage(string id)
    {
        CompiledVectorRig rig = CvgBlueprintCompiler.CompileRig(
            Path.Combine(s_artRoot.Value, "monsters", id + ".cvg.json"), "t", 1, "#FFFFFF");

        rig.SecondPhaseArt.Should().NotBeNull();
        rig.RageArt.Should().NotBeNull();
        rig.SecondPhaseArt!.EyeGlow.Should().Be(new ColorRgba(255, 176, 32, 255));
        rig.RageArt!.EyeGlow.Should().Be(new ColorRgba(255, 59, 48, 255));
        rig.RageArt.Shapes.Length.Should().BeGreaterThan(rig.Shapes.Length, "cracks and spines appear");
        rig.RageArt.LowShapes.Should().HaveCount(rig.Shapes.Length, "Low swaps the palette and adds no shapes");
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
            Action compile = () => CvgBlueprintCompiler.CompileRig(path, "t", 1, "#FFFFFF");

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
        RigOverlayPainter.RankOverlays(rank, eliteRig: false).Should().Be((RigOverlay)expected);
        RigOverlayPainter.IsRankMarked(rank).Should().Be(headTaken, "an event hat may not sit on a marked head");
    }

    [Fact]
    public void RankInk_MixesSixtyPercentIntoTheOutline_AndLeavesPlainRigsAlone()
    {
        ColorRgba black = new(0, 0, 0, 255);

        RigOverlayPainter.InkOutline(black, RigOverlay.Champion).Should().Be(new ColorRgba(76, 38, 125, 255));
        RigOverlayPainter.InkOutline(black, RigOverlay.EliteCrown).Should().Be(black);
    }

    [Fact]
    public void RageAndPhaseTwo_PickTheirArt()
    {
        RigOverlayPainter.PhaseOf(RigOverlay.Rage | RigOverlay.BossPhaseTwo).Should().Be(RigPhase.Rage);
        RigOverlayPainter.PhaseOf(RigOverlay.BossPhaseTwo).Should().Be(RigPhase.Second);
        RigOverlayPainter.PhaseOf(RigOverlay.Champion).Should().Be(RigPhase.Calm);
    }

    [Theory]
    [InlineData(false, false, RigOverlay.None)]
    [InlineData(true, false, RigOverlay.Still)]
    [InlineData(false, true, RigOverlay.Still)]
    public void ReducedFlashesOrMotion_HoldFlamesAndShardsStill(bool reduceFlashes, bool reduceMotion, object expected)
    {
        ImpactFeelOptions feel = new() { ReduceFlashes = reduceFlashes, ReduceMotion = reduceMotion };

        WorldActorRenderer.StillOverlay(feel).Should().Be((RigOverlay)expected);
    }

    private static JsonDocument Read(string relativePath) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(s_artRoot.Value, relativePath)));
}
