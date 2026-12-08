// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using Xunit;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Items.Catalog.Actors;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Compilation;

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
    [InlineData(WorldActorCatalog.WildSlime, AttackKind.Leap, "attack_leap")]
    [InlineData(WorldActorCatalog.WildSlime, AttackKind.Melee, "attack")]
    [InlineData(WorldActorCatalog.FrostWolf, AttackKind.Leap, "attack_leap")]
    [InlineData(WorldActorCatalog.SkeletonArcher, AttackKind.Projectile, "attack_bow")]
    [InlineData(WorldActorCatalog.RockGolem, AttackKind.Melee, "attack_slam")]
    [InlineData(WorldActorCatalog.AshWraith, AttackKind.Spell, "attack_spell")]
    [InlineData(WorldActorCatalog.AshWraith, AttackKind.Projectile, "attack_cast")]
    [InlineData(WorldActorCatalog.OrcShaman, AttackKind.Spell, "attack_spell")]
    [InlineData(WorldActorCatalog.OrcShaman, AttackKind.Projectile, "attack_cast")]
    [InlineData(WorldActorCatalog.CrimsonDemon, AttackKind.Leap, "attack_leap")]
    [InlineData(WorldActorCatalog.CrimsonDemon, AttackKind.Melee, "attack_slam")]
    [InlineData(WorldActorCatalog.OrcWarlord, AttackKind.Melee, "attack_slam")]
    [InlineData(WorldActorCatalog.CrimsonOverlord, AttackKind.Melee, "attack_slam")]
    [InlineData(WorldActorCatalog.GlacialTitan, AttackKind.Melee, "attack_slam")]
    [InlineData(WorldActorCatalog.OrcWarlord, AttackKind.Leap, "attack_leap")]
    [InlineData(WorldActorCatalog.SlimeKing, AttackKind.Leap, "attack_leap")]
    [InlineData(ThornbackBoar, AttackKind.Leap, "attack_leap")]
    [InlineData(ThornbackBoar, AttackKind.Melee, "attack")]
    [InlineData(MossWarden, AttackKind.Spell, "attack_spell")]
    [InlineData(BogLurker, AttackKind.Leap, "attack_leap")]
    [InlineData(DuneScorpion, AttackKind.Projectile, "attack_cast")]
    [InlineData(ShadePanther, AttackKind.Leap, "attack_leap")]
    [InlineData(BloomMoth, AttackKind.Spell, "attack_spell")]
    [InlineData(BloomMoth, AttackKind.Projectile, "attack_cast")]
    [InlineData(CinderSalamander, AttackKind.Spell, "attack_spell")]
    [InlineData(StormHarpy, AttackKind.Projectile, "attack_cast")]
    [InlineData(StormHarpy, AttackKind.Leap, "attack_leap")]
    [InlineData(ElderRootwarden, AttackKind.Spell, "attack_spell")]
    [InlineData(ElderRootwarden, AttackKind.Projectile, "attack_cast")]
    [InlineData(ElderRootwarden, AttackKind.Leap, "attack_leap")]
    [InlineData(ElderRootwarden, AttackKind.Melee, "attack")]
    [InlineData(MireMatriarch, AttackKind.Spell, "attack_spell")]
    [InlineData(MireMatriarch, AttackKind.Leap, "attack_leap")]
    [InlineData(MireMatriarch, AttackKind.Melee, "attack")]
    [InlineData(TempestRoc, AttackKind.Spell, "attack_spell")]
    [InlineData(TempestRoc, AttackKind.Projectile, "attack_cast")]
    [InlineData(TempestRoc, AttackKind.Leap, "attack_leap")]
    public void ResolveClip_ShippedRigs_UseDistinctClipPerAttackKind(ushort archetype, AttackKind kind, string expected)
    {
        CompiledVectorRig rig = LoadRig(archetype);

        MonsterAttackAnimator.ResolveClip(rig, kind).Should().Be(expected);
    }

    [Fact]
    public void ShippedRigs_AttackClips_DeclarePhaseMarksAndDifferBetweenKinds()
    {
        foreach (ushort archetype in s_monsters)
        {
            CompiledVectorRig rig = LoadRig(archetype);
            HashSet<string> clips = [];
            for (AttackKind kind = AttackKind.Melee; kind <= AttackKind.Leap; kind++)
            {
                string clip = MonsterAttackAnimator.ResolveClip(rig, kind);
                rig.TryGetAnimation(clip, out CompiledVectorAnimation? anim).Should().BeTrue();
                anim!.PhaseMarks.Should().NotBe(AttackPhaseMarks.Default, $"{archetype}/{clip} must declare phaseMarks aligned to its key poses");
                anim.Keyframes.Length.Should().BeGreaterThanOrEqualTo(4, $"{archetype}/{clip} needs windup, release/impact and recovery poses");
                clips.Add(clip);
            }

            clips.Count.Should().BeGreaterThanOrEqualTo(2, $"archetype {archetype} must not reuse one clip for every attack kind");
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
        string artRoot = VectorArtValidator.TryFindArtRootDirectory() ?? throw new InvalidOperationException("art root not found");
        VectorArtLibrary lib = VectorArtLibrary.LoadFromDirectory(artRoot);
        lib.TryGetMonster(archetype, out CompiledVectorRig? rig).Should().BeTrue();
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
            CompiledVectorRig.SampleClip(clip!, clip!.PhaseMarks.WindupEnd, isNormalized: true, pose);
            pose[(int)VectorBoneId.Body].ScaleY.Should().BeLessThan(0.95f, $"{archetype} crouches into its telegraph");
        }
    }
}
