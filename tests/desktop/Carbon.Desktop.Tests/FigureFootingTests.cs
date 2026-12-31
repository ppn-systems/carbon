// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Rendering.World.Actors.Motion;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Simulation.ECS.Systems;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Desktop.Tests;

/// <summary>Builds, feet and running (prompt 340, ADR-179).</summary>
public sealed class FigureFootingTests(ITestOutputHelper output)
{
    private const float MostGround = 3.2f;
    private const float HeroMostGround = 4.2f;
    private const float MostLoops = 2.6f;

    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory()!);
    private static readonly MonsterCatalog s_monsters = MonsterCompiler.LoadFromJson(File.ReadAllText(RepositoryPaths.ConfigFile("monsters.json")));

    [Theory]
    [InlineData(null, "*monsters/frost_wolf*names no build*")]
    [InlineData("centaur", "*build 'centaur' is none of*frost_wolf*")]
    public void Every_hero_and_monster_names_a_build_and_an_unknown_one_is_refused(string? word, string refusal)
    {
        foreach (MonsterDefinition monster in s_monsters.Definitions)
        {
            s_art.TryGetMonster(monster.ArchetypeId, out CompiledVectorRig? rig).Should().BeTrue();
            rig!.Build.Should().NotBeNull(monster.Id);
        }

        s_art.DefaultCharacterRig!.Build!.Kind.Should().Be(BuildKind.Person);
        string copy = Path.Combine(Path.GetTempPath(), "carbon-builds-" + Path.GetRandomFileName());
        try
        {
            CopyArt(VectorArtValidator.TryFindArtRootDirectory()!, copy);
            string wolf = Path.Combine(copy, "monsters", "frost_wolf.cvg.json");
            string line = word is null ? string.Empty : $"\"build\": \"{word}\",";
            File.WriteAllText(wolf, File.ReadAllText(wolf).Replace("\"build\": \"beast\",", line, StringComparison.Ordinal));

            Action load = () => VectorArtLibrary.LoadFromDirectory(copy);

            load.Should().Throw<InvalidDataException>().WithMessage(refusal);
        }
        finally
        {
            Directory.Delete(copy, recursive: true);
        }
    }

    [Theory]
    [InlineData("\"legLeft\",", "\"legLft\",", "legLft")]
    [InlineData("\"headgear\":", "\"headgaer\":", "headgaer")]
    public void AMistypedBoneInABuild_IsRefused(string written, string mistyped, string word)
    {
        string copy = Path.Combine(Path.GetTempPath(), "carbon-builds-" + Path.GetRandomFileName());
        try
        {
            CopyArt(VectorArtValidator.TryFindArtRootDirectory()!, copy);
            string person = Path.Combine(copy, "builds", "person.cvg.json");
            string text = File.ReadAllText(person);
            text.Should().Contain(written);
            File.WriteAllText(person, text.Replace(written, mistyped, StringComparison.Ordinal));

            Action load = () => VectorArtLibrary.LoadFromDirectory(copy);

            load.Should().Throw<InvalidDataException>().WithMessage($"*names no bone '{word}'*person.cvg.json*");
        }
        finally
        {
            Directory.Delete(copy, recursive: true);
        }
    }

    [Fact]
    public void The_feet_of_every_legged_rig_hold_at_patrol_pace()
    {
        StringBuilder table = new();
        List<string> misses = [];
        foreach (MonsterDefinition monster in s_monsters.Definitions)
        {
            _ = s_art.TryGetMonster(monster.ArchetypeId, out CompiledVectorRig? rig);
            Check(monster.Id, rig!, monster.Stats.Speed * PatrolPaces.Share, MostGround, table, misses);
        }

        Check("hero", s_art.DefaultCharacterRig!, MovementSystem.BaseWalkSpeed, HeroMostGround, table, misses);
        output.WriteLine(table.ToString());

        misses.Should().BeEmpty();
    }

    [Fact]
    public void A_small_pet_takes_small_steps()
    {
        _ = s_art.TryGetMonster(103, out CompiledVectorRig? wolf);
        FigureAnimator motion = new();
        float wild = wolf!.WorldHeight;

        float grown = Walked(motion, 1UL, wolf, 40f, new Gait(wild));
        float pup = Walked(motion, 8UL, wolf, 40f, new Gait(wild * 0.65f));

        pup.Should().BeApproximately(grown / 0.65f, 0.02f, "a figure 0.65 as tall covers 0.65 of the ground a step");
    }

    [Fact]
    public void A_patrol_walks_and_a_chase_runs_for_every_species()
    {
        foreach (MonsterDefinition monster in s_monsters.Definitions)
        {
            _ = s_art.TryGetMonster(monster.ArchetypeId, out CompiledVectorRig? rig);
            FigureAnimator motion = new();
            Gait gait = motion.GaitOf(s_monsters, monster.ArchetypeId, rig!.WorldHeight);
            float patrol = monster.Stats.Speed * PatrolPaces.Share;

            LocomotionSample strolling = Settled(motion, 1UL, rig, patrol, gait);
            LocomotionSample chasing = Settled(motion, 2UL, rig, monster.Stats.Speed, gait);

            (strolling.Clip, strolling.RunLean, strolling.LegSwing).Should().Be(("walk", 0f, 1f), monster.Id);
            if (rig.TryGetAnimation("run", out _))
            {
                chasing.Clip.Should().Be("run", monster.Id);
            }
            else
            {
                chasing.LegSwing.Should().Be(Stride.RunWidth, monster.Id);
                chasing.RunLean.Should().BeGreaterThan(0.5f, monster.Id);
            }
        }
    }

    [Theory]
    [InlineData(103)]
    [InlineData(118)]
    [InlineData(122)]
    [InlineData(131)]
    public void TheBeastsThatHunt_GallopWithTheirOwnRunClip(int archetype)
    {
        _ = s_art.TryGetMonster((ushort)archetype, out CompiledVectorRig? rig);

        rig!.TryGetAnimation("run", out CompiledVectorAnimation? run).Should().BeTrue();
        run!.StrideLength.Should().BeGreaterThan(Stride.Of(Walk(rig), rig));
    }

    private static CompiledVectorAnimation Walk(CompiledVectorRig rig)
    {
        _ = rig.TryGetAnimation("walk", out CompiledVectorAnimation? walk);
        return walk!;
    }

    // How far the phase moved, in loops, over ten frames at a speed: the steps taken for the same ground.
    private static float Walked(FigureAnimator motion, ulong key, CompiledVectorRig rig, float speed, Gait gait)
    {
        LocomotionSample first = motion.Walk(key, rig, new Vector2(speed, 0f), 0f, in gait);
        LocomotionSample last = first;
        float loops = 0f;
        for (int frame = 1; frame <= 10; frame++)
        {
            LocomotionSample next = motion.Walk(key, rig, new Vector2(speed, 0f), frame / 60f, in gait);
            float step = (next.Time - last.Time) / Walk(rig).Duration;
            loops += step < 0f ? step + 1f : step;
            last = next;
        }

        return loops;
    }

    private static LocomotionSample Settled(FigureAnimator motion, ulong key, CompiledVectorRig rig, float speed, Gait gait)
    {
        LocomotionSample sample = default;
        for (int frame = 0; frame < 30; frame++)
        {
            sample = motion.Walk(key, rig, new Vector2(speed, 0f), frame / 60f, in gait);
        }

        return sample;
    }

    // Ground covered in a loop over twice the sweep of a foot, and loops in a second, at the pace given.
    private static void Check(string name, CompiledVectorRig rig, float pace, float mostGround, StringBuilder table, List<string> misses)
    {
        CompiledBuild build = rig.Build!;
        if (build.Kind is BuildKind.Flyer or BuildKind.Swimmer or BuildKind.Ooze)
        {
            return; // judged by eye
        }

        CompiledVectorAnimation walk = Walk(rig);
        float stride = Stride.Of(walk, rig, rig.WorldHeight);
        float sweep = 0f;
        foreach (VectorBoneId leg in build.Legs)
        {
            float reach = -rig.GetBonePivot(leg).Y;
            (float low, float high) = (float.MaxValue, float.MinValue);
            foreach (CompiledKeyframe key in walk.Keyframes)
            {
                BonePose pose = key.Bones[(int)leg];
                float x = pose.Dx + (reach * MathF.Sin(pose.RotRad));
                (low, high) = (MathF.Min(low, x), MathF.Max(high, x));
            }

            sweep = MathF.Max(sweep, (high - low) * rig.WorldHeight / rig.DesignHeight);
        }

        float ground = stride / (2f * sweep);
        float loops = pace / stride;
        _ = table.AppendLine(CultureInfo.InvariantCulture, $"{name,-24} {build.Kind,-8} ground {ground,6:F2} loops {loops,5:F2}");
        if (ground > mostGround + 0.005f || loops > MostLoops + 0.005f)
        {
            misses.Add(string.Create(CultureInfo.InvariantCulture, $"{name}: ground {ground:F2}, loops {loops:F2}"));
        }
    }

    private static void CopyArt(string from, string to)
    {
        foreach (string file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(to, Path.GetRelativePath(from, file));
            _ = Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}
