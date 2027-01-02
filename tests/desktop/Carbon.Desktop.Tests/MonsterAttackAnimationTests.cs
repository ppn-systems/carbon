// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Animation.Poses;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Progression.Actors;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class MonsterAttackAnimationTests
{
    // Biome signature monsters (prompt #12) are data-only archetypes in monsters.json.
    private const ushort ThornbackBoar = 118;
    private const ushort MossWarden = 119;
    private const ushort BogLurker = 120;
    private const ushort DuneScorpion = 121;
    private const ushort ShadePanther = 122;
    private const ushort BloomMoth = 123;
    private const ushort CinderSalamander = 124;
    private const ushort StormHarpy = 125;

    // Prompt #14 land world bosses.
    private const ushort ElderRootwarden = 126;
    private const ushort MireMatriarch = 127;
    private const ushort TempestRoc = 128;

    // Prompt #463's underworld species.
    private const ushort GlowcapBrute = 146;
    private const ushort SporeDrifter = 147;
    private const ushort GloomSnapper = 148;
    private const ushort PaleWader = 149;
    private const ushort ShardStag = 150;
    private const ushort PrismWeaver = 151;
    private const ushort MagmaTortoise = 152;
    private const ushort KilnHound = 153;
    private const ushort RootFireKeeper = 154;

    // The ways they were drawn for; they are not in monsters.json yet.
    private static readonly (ushort Archetype, BlowWay[] Ways)[] s_underworld =
    [
        (GlowcapBrute, [BlowWay.Swing, BlowWay.Slam]),
        (SporeDrifter, [BlowWay.Swing, BlowWay.Shot]),
        (GloomSnapper, [BlowWay.Swing]),
        (PaleWader, [BlowWay.Swing]),
        (ShardStag, [BlowWay.Swing, BlowWay.Leap]),
        (PrismWeaver, [BlowWay.Swing, BlowWay.Shot]),
        (MagmaTortoise, [BlowWay.Swing, BlowWay.Slam]),
        (KilnHound, [BlowWay.Swing, BlowWay.Leap]),
        (RootFireKeeper, [BlowWay.Swing, BlowWay.Slam, BlowWay.Spell]),
    ];

    private static readonly ushort[] s_monsters =
    [
        WorldActorCatalog.WildSlime,
        WorldActorCatalog.RockGolem,
        WorldActorCatalog.FrostWolf,
        WorldActorCatalog.AshWraith,
        WorldActorCatalog.SkeletonArcher,
        WorldActorCatalog.OrcShaman,
        WorldActorCatalog.CrimsonDemon,
        WorldActorCatalog.OrcWarlord,
        WorldActorCatalog.SlimeKing,
        ThornbackBoar,
        MossWarden,
        BogLurker,
        DuneScorpion,
        ShadePanther,
        BloomMoth,
        CinderSalamander,
        StormHarpy,
        ElderRootwarden,
        MireMatriarch,
        TempestRoc,
    ];

    [Theory]
    [InlineData(WorldActorCatalog.WildSlime, BlowWay.Leap, "attack_leap")]
    [InlineData(WorldActorCatalog.WildSlime, BlowWay.Swing, "attack")]
    [InlineData(WorldActorCatalog.FrostWolf, BlowWay.Leap, "attack_leap")]
    [InlineData(WorldActorCatalog.SkeletonArcher, BlowWay.Shot, "attack_bow")]
    [InlineData(WorldActorCatalog.RockGolem, BlowWay.Slam, "attack_slam")]
    [InlineData(WorldActorCatalog.RockGolem, BlowWay.Swing, "attack")]
    [InlineData(WorldActorCatalog.AshWraith, BlowWay.Spell, "attack_spell")]
    [InlineData(WorldActorCatalog.AshWraith, BlowWay.Shot, "attack_cast")]
    [InlineData(WorldActorCatalog.OrcShaman, BlowWay.Spell, "attack_spell")]
    [InlineData(WorldActorCatalog.OrcShaman, BlowWay.Shot, "attack_cast")]
    [InlineData(WorldActorCatalog.CrimsonDemon, BlowWay.Leap, "attack_leap")]
    [InlineData(WorldActorCatalog.CrimsonDemon, BlowWay.Swing, "attack_slam")]
    [InlineData(WorldActorCatalog.OrcWarlord, BlowWay.Swing, "attack")]
    [InlineData(WorldActorCatalog.OrcWarlord, BlowWay.Slam, "attack_slam")]
    [InlineData(WorldActorCatalog.CrimsonOverlord, BlowWay.Swing, "attack_slam")]
    [InlineData(WorldActorCatalog.GlacialTitan, BlowWay.Swing, "attack_slam")]
    [InlineData(WorldActorCatalog.OrcWarlord, BlowWay.Leap, "attack_leap")]
    [InlineData(WorldActorCatalog.SlimeKing, BlowWay.Leap, "attack_leap")]
    [InlineData(ThornbackBoar, BlowWay.Leap, "attack_leap")]
    [InlineData(ThornbackBoar, BlowWay.Swing, "attack")]
    [InlineData(MossWarden, BlowWay.Slam, "attack_slam")]
    [InlineData(BogLurker, BlowWay.Leap, "attack_leap")]
    [InlineData(DuneScorpion, BlowWay.Shot, "attack_cast")]
    [InlineData(ShadePanther, BlowWay.Leap, "attack_leap")]
    [InlineData(BloomMoth, BlowWay.Spell, "attack_spell")]
    [InlineData(BloomMoth, BlowWay.Shot, "attack_cast")]
    [InlineData(CinderSalamander, BlowWay.Spell, "attack_spell")]
    [InlineData(StormHarpy, BlowWay.Shot, "attack_cast")]
    [InlineData(StormHarpy, BlowWay.Leap, "attack_leap")]
    [InlineData(ElderRootwarden, BlowWay.Spell, "attack_spell")]
    [InlineData(ElderRootwarden, BlowWay.Shot, "attack_cast")]
    [InlineData(ElderRootwarden, BlowWay.Leap, "attack_leap")]
    [InlineData(ElderRootwarden, BlowWay.Swing, "attack")]
    [InlineData(MireMatriarch, BlowWay.Spell, "attack_spell")]
    [InlineData(MireMatriarch, BlowWay.Leap, "attack_leap")]
    [InlineData(MireMatriarch, BlowWay.Swing, "attack")]
    [InlineData(TempestRoc, BlowWay.Spell, "attack_spell")]
    [InlineData(TempestRoc, BlowWay.Shot, "attack_cast")]
    [InlineData(TempestRoc, BlowWay.Leap, "attack_leap")]
    [InlineData(GlowcapBrute, BlowWay.Slam, "attack_slam")]
    [InlineData(SporeDrifter, BlowWay.Shot, "attack_cast")]
    [InlineData(ShardStag, BlowWay.Leap, "attack_leap")]
    [InlineData(PrismWeaver, BlowWay.Shot, "attack_cast")]
    [InlineData(MagmaTortoise, BlowWay.Slam, "attack_slam")]
    [InlineData(KilnHound, BlowWay.Leap, "attack_leap")]
    [InlineData(RootFireKeeper, BlowWay.Swing, "attack")]
    [InlineData(RootFireKeeper, BlowWay.Slam, "attack_slam")]
    [InlineData(RootFireKeeper, BlowWay.Spell, "attack_spell")]
    public void ResolveClip_ShippedRigs_UseTheClipOfTheWay(ushort archetype, BlowWay way, string expected)
    {
        CompiledVectorRig rig = LoadRig(archetype);

        MonsterAttackAnimator.ResolveClip(rig, way).Should().Be(expected);
    }

    [Fact]
    public void Every_shipped_monster_has_a_pose_for_each_way_it_strikes()
    {
        foreach ((string id, CompiledVectorRig rig, BlowWay[] ways) in ShippedBlows())
        {
            foreach (BlowWay way in ways)
            {
                string clip = MonsterAttackAnimator.ResolveClip(rig, way);
                if (way != BlowWay.Swing)
                {
                    clip.Should().NotBe(MonsterAttackAnimator.FallbackClip, $"{id} has no pose of its own for its {way}");
                }

                rig.TryGetAnimation(clip, out CompiledVectorAnimation? anim).Should().BeTrue($"{id} plays {clip} for its {way}");
                anim!.PhaseMarks.Should().NotBe(AttackPhaseMarks.Default, $"{id}/{clip} must declare phaseMarks aligned to its key poses");
                anim.Keyframes.Length.Should().BeGreaterThanOrEqualTo(4, $"{id}/{clip} needs windup, release/impact and recovery poses");
            }
        }
    }

    [Fact]
    public void The_poses_of_two_ways_differ_in_every_monster()
    {
        foreach ((string id, CompiledVectorRig rig, BlowWay[] ways) in ShippedBlows())
        {
            List<(BlowWay Way, CompiledVectorAnimation Pose)> poses = [];
            foreach (BlowWay way in ways)
            {
                rig.TryGetAnimation(MonsterAttackAnimator.ResolveClip(rig, way), out CompiledVectorAnimation? pose).Should().BeTrue();
                foreach ((BlowWay other, CompiledVectorAnimation earlier) in poses)
                {
                    Apart(pose!, earlier).Should().BeTrue($"the {way} and the {other} of {id} must not look the same while they are wound up");
                }

                poses.Add((way, pose!));
            }
        }
    }

    // Two clips look apart when, at the end of their wind-ups, some bone stands clearly elsewhere.
    private static bool Apart(CompiledVectorAnimation left, CompiledVectorAnimation right)
    {
        Span<BonePose> one = stackalloc BonePose[(int)VectorBoneId.Count];
        Span<BonePose> other = stackalloc BonePose[(int)VectorBoneId.Count];
        left.Sample(left.PhaseMarks.WindupEnd, isNormalized: true, one);
        right.Sample(right.PhaseMarks.WindupEnd, isNormalized: true, other);
        for (int bone = 0; bone < one.Length; bone++)
        {
            BonePose a = one[bone];
            BonePose b = other[bone];
            if (MathF.Abs(a.Dx - b.Dx) >= 2f || MathF.Abs(a.Dy - b.Dy) >= 2f || MathF.Abs(a.RotRad - b.RotRad) >= 0.35f
                || MathF.Abs(a.ScaleX - b.ScaleX) >= 0.15f || MathF.Abs(a.ScaleY - b.ScaleY) >= 0.15f)
            {
                return true;
            }
        }

        return false;
    }

    [Fact]
    public void GloomSnapper_LiesHiddenWithNothingButItsFinShowing_ThenComesOut()
    {
        CompiledVectorRig rig = LoadRig(GloomSnapper);
        Span<BonePose> pose = stackalloc BonePose[(int)VectorBoneId.Count];

        rig.TryGetAnimation("hidden", out CompiledVectorAnimation? hidden).Should().BeTrue();
        hidden!.Loop.Should().BeTrue("it waits as long as nothing comes near");
        hidden.Sample(0.5f, isNormalized: true, pose);
        pose[(int)VectorBoneId.Body].ScaleX.Should().Be(0f);
        pose[(int)VectorBoneId.Head].ScaleX.Should().Be(0f);
        pose[(int)VectorBoneId.Tail].ScaleX.Should().NotBe(0f, "the fin stays above the silt");

        rig.TryGetAnimation("emerge", out CompiledVectorAnimation? emerge).Should().BeTrue();
        emerge!.Loop.Should().BeFalse();
        emerge.Sample(1f, isNormalized: true, pose);
        pose[(int)VectorBoneId.Body].ScaleX.Should().Be(1f);
        pose[(int)VectorBoneId.Head].ScaleX.Should().Be(1f);
    }

    [Fact]
    public void UnderworldRigs_ThatGiveLight_AreSeenInTheDark()
    {
        foreach (ushort archetype in new ushort[] { GlowcapBrute, SporeDrifter, ShardStag, PrismWeaver, MagmaTortoise, KilnHound, RootFireKeeper })
        {
            CompiledVectorRig rig = LoadRig(archetype);
            rig.Lights.Should().NotBeEmpty($"{rig.Id} gives light");
        }
    }

    // Every monster of monsters.json with the ways its attacks are announced as, and the rigs drawn ahead of it.
    private static IEnumerable<(string Id, CompiledVectorRig Rig, BlowWay[] Ways)> ShippedBlows()
    {
        using JsonDocument monsters = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "monsters.json")));
        foreach (JsonElement monster in monsters.RootElement.GetProperty("monsters").EnumerateArray())
        {
            string id = monster.GetProperty("id").GetString()!;
            HashSet<BlowWay> ways = [];
            foreach (JsonElement attack in monster.GetProperty("attacks").EnumerateArray())
            {
                AttackKind kind = Enum.Parse<AttackKind>(attack.GetProperty("kind").GetString()!);
                bool allRound = attack.TryGetProperty("halfAngleDegrees", out JsonElement half) && half.GetSingle() >= 180f;
                ways.Add(new AttackPhaseView(kind, AttackPhase.Windup, 0f, default, default, 1f, allRound ? MathF.PI : 0.5f,
                    AttackAreaShape.Circle).Way);
            }

            yield return (id, LoadRig(monster.GetProperty("archetypeId").GetUInt16()), [.. ways]);
        }

        foreach ((ushort archetype, BlowWay[] ways) in s_underworld)
        {
            CompiledVectorRig rig = LoadRig(archetype);
            yield return (rig.Id, rig, ways);
        }
    }

    [Fact]
    public void ShippedRigs_EliteFlagsAndOverlayAnchors_AreDeclared()
    {
        foreach (ushort archetype in s_monsters)
        {
            CompiledVectorRig rig = LoadRig(archetype);
            bool expectElite = archetype is WorldActorCatalog.OrcWarlord or WorldActorCatalog.SlimeKing;
            rig.IsElite.Should().Be(expectElite, $"catalog elite flag for {rig.Id}");
            rig.Markers.Eyes.Should().HaveCountGreaterThanOrEqualTo(2, $"{rig.Id} needs south-facing eye anchors for the night glow");
            rig.Markers.EyesSide.Should().NotBeEmpty($"{rig.Id} needs a profile eye anchor");
            rig.Markers.EyesFor(isSide: false, isNorth: true).IsEmpty.Should().BeTrue("eyes are hidden when facing away");
            rig.Markers.Crown.Y.Should().BeLessThan(0f).And.BeGreaterThanOrEqualTo(-rig.DesignHeight * 1.3f, $"{rig.Id} crown sits near the head top");
        }

        LoadRig(WorldActorCatalog.SlimeKing).WorldHeight.Should().BeGreaterThan(LoadRig(WorldActorCatalog.WildSlime).WorldHeight, "elites read bigger");
        LoadRig(WorldActorCatalog.OrcWarlord).WorldHeight.Should().BeGreaterThan(LoadRig(WorldActorCatalog.OrcShaman).WorldHeight);
    }

    [Fact]
    public void ToClipTime_PhasesInOrder_IsMonotonicAndHitsMarkers()
    {
        AttackPhaseMarks marks = AttackPhaseMarks.Create(0.4f, 0.6f, 0.8f);
        float previous = -1f;
        for (AttackPhase phase = AttackPhase.Windup; phase <= AttackPhase.Recovery; phase++)
        {
            for (float p = 0f; p <= 1f; p += 0.125f)
            {
                float t = MonsterAttackAnimator.ToClipTime(phase, p, in marks);
                t.Should().BeGreaterThanOrEqualTo(previous);
                previous = t;
            }
        }

        MonsterAttackAnimator.ToClipTime(AttackPhase.Windup, 1f, in marks).Should().BeApproximately(0.4f, 1e-6f);
        MonsterAttackAnimator.ToClipTime(AttackPhase.Active, 0f, in marks).Should().BeApproximately(0.6f, 1e-6f);
        MonsterAttackAnimator.ToClipTime(AttackPhase.Recovery, 1f, in marks).Should().Be(1f);
        MonsterAttackAnimator.ToClipTime(AttackPhase.Active, float.NaN, in marks).Should().BeApproximately(0.6f, 1e-6f);
    }

    private static CompiledVectorRig LoadRig(ushort archetype)
    {
        string artRoot = VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources) ?? throw new InvalidOperationException("art root not found");
        VectorArtLibrary lib = VectorArtLibrary.LoadFromDirectory(artRoot);
        lib.TryGetMonster(archetype, out CompiledVectorRig? rig).Should().BeTrue();
        (rig!.Id == "wild_slime").Should().Be(archetype == WorldActorCatalog.WildSlime, $"archetype {archetype} has a rig of its own, not the stand-in");
        return rig!;
    }

    [Fact]
    public void ResolveFacing_ActiveAttackAfterBackingOff_FacesAimNotMovement()
    {
        Vector2 backingOff = new(-1f, 0f);
        AttackPhaseView aiming = new(AttackKind.Projectile, AttackPhase.Windup, 0.3f, new Vector2(200f, 0f), new Vector2(3f, 0f), 0f, 0f, AttackAreaShape.Circle);

        MonsterAttackAnimator.ResolveFacing(aiming, backingOff).Should().Be(Vector2.UnitX, "an archer turns to its target while it draws");
        MonsterAttackAnimator.ResolveFacing(default, backingOff).Should().Be(backingOff, "without an attack the rig keeps its movement facing");
    }

    [Fact]
    public void KeyframeEasing_Back_OvershootsThenLandsOnTheKey()
    {
        KeyframeEasing.Apply(KeyframeEase.Back, 0f).Should().BeApproximately(0f, 1e-5f);
        KeyframeEasing.Apply(KeyframeEase.Back, 1f).Should().BeApproximately(1f, 1e-5f);
        KeyframeEasing.Apply(KeyframeEase.Back, 0.6f).Should().BeGreaterThan(1.05f, "the strike passes the impact pose before settling");
        KeyframeEasing.Parse("back").Should().Be(KeyframeEase.Back);
    }

    [Fact]
    public void KeyframeEasing_Hold_KeepsThePoseUntilTheNextKey()
    {
        KeyframeEasing.Apply(KeyframeEase.Hold, 0.99f).Should().Be(0f);
        KeyframeEasing.Apply(KeyframeEase.Hold, 1f).Should().Be(1f);
        KeyframeEasing.Parse("HOLD").Should().Be(KeyframeEase.Hold);
    }

    [Fact]
    public void WindupTrembleOffset_OnlyAtTheEndOfTheWindup()
    {
        AttackPhaseView early = new(AttackKind.Melee, AttackPhase.Windup, 0.5f, Vector2.Zero, Vector2.UnitX, 10f, 0.5f, AttackAreaShape.Cone);
        AttackPhaseView late = early with { PhaseProgress = 0.95f };
        AttackPhaseView active = late with { Phase = AttackPhase.Active };

        MonsterAttackAnimator.WindupTrembleOffset(0.8f, early, 0.013f).Should().Be(0f);
        MonsterAttackAnimator.WindupTrembleOffset(0.8f, active, 0.013f).Should().Be(0f, "the strike itself does not shake");
        MonsterAttackAnimator.WindupTrembleOffset(0f, late, 0.013f).Should().Be(0f, "rigs without windupTremble stay still");
        MathF.Abs(MonsterAttackAnimator.WindupTrembleOffset(0.8f, late, 0.013f)).Should().BeGreaterThan(0f).And.BeLessThanOrEqualTo(0.8f);
    }

    [Fact]
    public void ShippedBossRigs_WindupEndPose_SquashesTheBody()
    {
        Span<BonePose> pose = stackalloc BonePose[(int)VectorBoneId.Count];
        foreach (ushort archetype in new ushort[] { ElderRootwarden, TempestRoc })
        {
            CompiledVectorRig rig = LoadRig(archetype);
            rig.WindupTremble.Should().BeGreaterThan(0f);
            rig.TryGetAnimation("attack_spell", out CompiledVectorAnimation? clip).Should().BeTrue();
            clip!.Sample(clip!.PhaseMarks.WindupEnd, isNormalized: true, pose);
            pose[(int)VectorBoneId.Body].ScaleY.Should().BeLessThan(0.95f, $"{archetype} crouches into its telegraph");
        }
    }
}
