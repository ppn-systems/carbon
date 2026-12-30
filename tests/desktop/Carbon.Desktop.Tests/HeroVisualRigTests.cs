// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Progression.Races;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class HeroVisualRigTests
{
    [Fact]
    public void CharacterBodyRigs_ShouldHaveValidPivotsAndRequiredActionClips()
    {
        string? artRoot = VectorArtValidator.TryFindArtRootDirectory();
        artRoot.Should().NotBeNull("resources/art/catalog.cvg.json must exist in repository or build output");

        VectorArtLibrary lib = VectorArtLibrary.LoadFromDirectory(artRoot!);
        Span<BonePose> pose = stackalloc BonePose[(int)VectorBoneId.Count];
        foreach (RaceDefinition race in RaceCatalog.LoadShippedDefaults().Races)
        {
            foreach (BodyTypeDefinition body in race.Bodies)
            {
                lib.TryGetCharacterRig(body.Rig, out CompiledVectorRig? rig).Should().BeTrue($"races.json body '{race.Code}/{body.Code}' names a rig the art catalog declares");
                rig!.GetBonePivot(VectorBoneId.ArmFront).Y.Should().BeLessThan(0f, "shoulder pivot must sit in upper body");
                rig.GetBonePivot(VectorBoneId.LegLeft).Y.Should().BeLessThan(0f, "hip pivot must sit above boots");
                rig.ClipNames.Should().Contain(["idle", "walk", "slash", "chop", "mine", "cast"]);
                rig.EvaluatePose("chop", "idle", 0.42f, isNormalized: true, pose);
                rig.EvaluatePose("mine", "idle", 0.40f, isNormalized: true, pose);
                rig.EvaluatePose("slash", "idle", 0.35f, isNormalized: true, pose);
                rig.EvaluatePose("cast", "idle", 0.45f, isNormalized: true, pose);
            }
        }
    }

    [Fact]
    public void MonsterRigs_UseOnlyKnownBones()
    {
        // An unknown bone name falls back to the body, so its shapes and keyframes would silently move with the body.
        string[] known = ["root", "cape", "tail", "legleft", "legright", "body", "armback", "head", "headgear", "armfront", "aura"];
        string artRoot = VectorArtValidator.TryFindArtRootDirectory()!;
        foreach (string file in Directory.GetFiles(Path.Combine(artRoot, "monsters"), "*.cvg.json"))
        {
            using JsonDocument rig = JsonDocument.Parse(File.ReadAllText(file));
            string name = Path.GetFileName(file);
            foreach (JsonProperty pivot in rig.RootElement.GetProperty("bonePivots").EnumerateObject())
            {
                known.Should().Contain(pivot.Name.ToLowerInvariant(), $"{name} pivot '{pivot.Name}' must be a rig bone");
            }

            foreach (JsonElement shape in rig.RootElement.GetProperty("shapes").EnumerateArray())
            {
                known.Should().Contain(shape.GetProperty("bone").GetString()!.ToLowerInvariant(), $"{name} shapes must use rig bones");
            }

            if (!rig.RootElement.TryGetProperty("animations", out JsonElement animations))
            {
                continue; // borrows its clips through animationsFrom; the source rig is checked on its own
            }

            foreach (JsonProperty clip in animations.EnumerateObject())
            {
                foreach (JsonElement key in clip.Value.GetProperty("tracks").EnumerateArray())
                {
                    foreach (JsonProperty bone in key.GetProperty("bones").EnumerateObject())
                    {
                        known.Should().Contain(bone.Name.ToLowerInvariant(), $"{name} clip '{clip.Name}' must animate rig bones");
                    }
                }
            }
        }
    }
}
