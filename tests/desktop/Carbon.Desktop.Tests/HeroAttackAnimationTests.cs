// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Attacks;
using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Compilation;

namespace Carbon.Desktop.Tests;

/// <summary>Hero attack clips, timing and combos (docs/art/combat-animation.md §3).</summary>
public sealed class HeroAttackAnimationTests
{
    private static readonly Lazy<CompiledVectorRig> s_hero = new(() =>
    {
        string artRoot = VectorArtValidator.TryFindArtRootDirectory() ?? throw new InvalidOperationException("art root not found");
        VectorArtLibrary lib = VectorArtLibrary.LoadFromDirectory(artRoot);
        return lib.DefaultCharacterRig ?? throw new InvalidOperationException("base_hero missing");
    });

    public static TheoryData<HeroAttackStyle> Styles() =>
    [
        HeroAttackStyle.Jab,
        HeroAttackStyle.Hook,
        HeroAttackStyle.SlashForehand,
        HeroAttackStyle.SlashBackhand,
        HeroAttackStyle.Thrust,
        HeroAttackStyle.Overhead,
        HeroAttackStyle.BowShot,
        HeroAttackStyle.StaffCast,
    ];

    [Theory]
    [MemberData(nameof(Styles))]
    public void Timing_ActiveWindow_OverlapsServerDamageTick(HeroAttackStyle style)
    {
        HeroAttackTiming timing = HeroAttackTiming.For(style);
        const float NominalRoundTrip = 0.15f;

        foreach (int tickRate in new[] { 20, 30 })
        {
            // The server damages in the tick that processes the swing (PlayerActionService.Attack): one tick after the
            // input on LAN, later by the round trip online.
            float tick = 1f / tickRate;
            float activeStart = timing.Anticipation;
            float activeEnd = timing.Anticipation + timing.Active;
            activeStart.Should().BeLessThanOrEqualTo(tick + NominalRoundTrip, $"{style} at {tickRate} Hz must make contact before a typical confirmed hit");
            activeEnd.Should().BeGreaterThanOrEqualTo(tick, $"{style} at {tickRate} Hz must still be live when a LAN hit lands");

            // Base swing cooldown, PlayerActionService.GetAttackCooldownTicks: max(10, tickRate / 2) ticks.
            float cooldown = Math.Max(10, tickRate / 2) / (float)tickRate;
            timing.Total.Should().BeLessThan(cooldown, $"{style} must finish before the server allows the next swing at {tickRate} Hz");
        }

        timing.Anticipation.Should().BeLessThanOrEqualTo(HeroAttackTiming.MaxAnticipationSeconds, "a confirmed hit's feedback waits ");
        (HeroAttackPose.ImpactFraction(in timing) * timing.Total).Should().BeLessThanOrEqualTo(HeroAttackTiming.MaxContactSeconds, "the dying are kept at least this long");
        timing.Active.Should().BePositive();
        timing.Recovery.Should().BeGreaterThan(timing.Active, "recovery is the longest phase (end pose readable)");
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void HeroClip_KeysSitOnTimingBoundaries(HeroAttackStyle style)
    {
        HeroAttackTiming timing = HeroAttackTiming.For(style);
        string clip = HeroAttackPose.ClipName(style)!;

        s_hero.Value.TryGetAnimation(clip, out CompiledVectorAnimation? anim).Should().BeTrue($"base_hero.cvg.json must define '{clip}'");
        anim!.Loop.Should().BeFalse();
        anim.Duration.Should().BeApproximately(timing.Total, 1e-3f, "the clip lasts the attack's timing");
        anim.PhaseMarks.WindupEnd.Should().BeApproximately(timing.ContactFraction, 1e-3f);
        anim.PhaseMarks.ActiveEnd.Should().BeApproximately(timing.ActiveEndFraction, 1e-3f);

        CompiledKeyframe cock = FindKey(anim, timing.ContactFraction);
        cock.Ease.Should().Be(KeyframeEase.Out, "the strike leaves the cocked pose at full speed");
        _ = FindKey(anim, HeroAttackPose.ImpactFraction(in timing));
        _ = FindKey(anim, timing.ActiveEndFraction);
        anim.Keyframes[^1].Time.Should().Be(1f);
    }

    [Theory]
    [MemberData(nameof(Styles))]
    public void HeroClip_AtImpact_StrikingHandIsInFrontOfShoulder(HeroAttackStyle style)
    {
        HeroAttackTiming timing = HeroAttackTiming.For(style);
        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];

        s_hero.Value.EvaluatePose(HeroAttackPose.ClipName(style)!, "idle", HeroAttackPose.ImpactFraction(in timing), isNormalized: true, bones);

        // A hanging arm rotated by r puts the hand at x = -sin(r) * length (rig space, facing +x): forward means r in (-180°, 0°).
        float handForward = -MathF.Sin(bones[(int)VectorBoneId.ArmFront].RotRad);
        handForward.Should().BePositive($"{style} must strike toward the target, not behind the hero");
        bones[(int)VectorBoneId.Body].RotRad.Should().BeGreaterThan(-0.2f, $"{style} must not lean away at impact");
    }

    [Theory]
    [InlineData(ActionAnimationKind.Punch, new[] { HeroAttackStyle.Jab, HeroAttackStyle.Hook, HeroAttackStyle.Jab, HeroAttackStyle.Hook })]
    [InlineData(ActionAnimationKind.SwordSlash, new[] { HeroAttackStyle.SlashForehand, HeroAttackStyle.SlashBackhand, HeroAttackStyle.Thrust, HeroAttackStyle.SlashForehand })]
    [InlineData(ActionAnimationKind.AxeChop, new[] { HeroAttackStyle.Overhead, HeroAttackStyle.Overhead, HeroAttackStyle.Overhead, HeroAttackStyle.Overhead })]
    public void StyleOf_ConsecutiveSwings_Alternate(ActionAnimationKind kind, HeroAttackStyle[] expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        AttackComboCounter combo = default;
        List<HeroAttackStyle> styles = [];
        for (int i = 0; i < expected.Length; i++)
        {
            styles.Add(HeroAttackTiming.StyleOf(kind, combo.Next(kind, nowSeconds: i * 0.5f)));
        }

        styles.Should().Equal(expected);
    }

    [Fact]
    public void ComboCounter_PauseOrKindChange_RestartsAtFirstStep()
    {
        AttackComboCounter combo = default;

        combo.Next(ActionAnimationKind.SwordSlash, 0f).Should().Be(0);
        combo.Next(ActionAnimationKind.SwordSlash, 0.5f).Should().Be(1);
        combo.Next(ActionAnimationKind.SwordSlash, 0.5f + AttackComboCounter.WindowSeconds + 0.01f).Should().Be(0, "a pause longer than the window restarts the combo");
        combo.Next(ActionAnimationKind.SwordSlash, 2f).Should().Be(1);
        combo.Next(ActionAnimationKind.Punch, 2.2f).Should().Be(0, "a different swing kind restarts the combo");
        combo.Next(ActionAnimationKind.Punch, 1f).Should().Be(0, "a clock that went backwards (reconnect) restarts the combo");
    }

    [Fact]
    public void LeanAt_PullsBackThenCommitsThenSettles()
    {
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackStyle.SlashForehand);

        timing.LeanAt(timing.ContactFraction * 0.99f).Should().BeNegative("anticipation pulls the weight back");
        timing.LeanAt(timing.ActiveEndFraction - 1e-3f).Should().BeGreaterThan(2f, "the body is committed toward the target by the end of the strike");
        timing.LeanAt(1f).Should().BeApproximately(0f, 1e-4f, "the lean is gone when the clip ends");
        HeroAttackTiming.For(HeroAttackStyle.None).LeanAt(0.5f).Should().Be(0f);
    }

    private static ReadOnlySpan<float> WristKeys(HeroAttackStyle style) =>
        s_hero.Value.TryGetAnimation(HeroAttackPose.ClipName(style)!, out CompiledVectorAnimation? clip) ? clip.WristKeys : default;

    // Characterization: the wrist curves moved from C# arrays in HeroAttackPose into the clips' "wrist" arrays; these values
    // were sampled from the C# arrays before the move.
    [Theory]
    [InlineData(HeroAttackStyle.SlashForehand, 0f, -85f, 0f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.05f, -85f, 0.16436154f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.1f, -85f, 0.5214228f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.15f, -85f, 0.86714876f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.2f, -74.48172f, 1f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.25f, -25.116617f, 1f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.3f, -18.942642f, 1f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.35f, -14.481464f, 1f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.4f, -12.511999f, 1f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.45f, -12.014915f, 1f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.5f, -13.816244f, 1f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.55f, -24.071842f, 1f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.6f, -38.731583f, 1f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.65f, -52.420895f, 1f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.7f, -59.76528f, 1f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.75f, -60f, 0.9475833f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.8f, -60f, 0.7699913f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.85f, -60f, 0.5251101f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.9f, -60f, 0.2742669f)]
    [InlineData(HeroAttackStyle.SlashForehand, 0.95f, -60f, 0.07878786f)]
    [InlineData(HeroAttackStyle.SlashForehand, 1f, -60f, 0f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0f, 45f, 0f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.05f, 45f, 0.16436154f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.1f, 45f, 0.5214228f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.15f, 45f, 0.86714876f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.2f, 40.630867f, 1f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.25f, 20.125364f, 1f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.3f, 14.034912f, 1f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.35f, -2.6945126f, 1f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.4f, -10.080001f, 1f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.45f, -11.944069f, 1f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.5f, -13.816244f, 1f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.55f, -24.071842f, 1f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.6f, -38.731583f, 1f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.65f, -52.420895f, 1f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.7f, -59.76528f, 1f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.75f, -60f, 0.9475833f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.8f, -60f, 0.7699913f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.85f, -60f, 0.5251101f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.9f, -60f, 0.2742669f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 0.95f, -60f, 0.07878786f)]
    [InlineData(HeroAttackStyle.SlashBackhand, 1f, -60f, 0f)]
    [InlineData(HeroAttackStyle.Thrust, 0f, -110f, 0f)]
    [InlineData(HeroAttackStyle.Thrust, 0.05f, -110f, 0.21600002f)]
    [InlineData(HeroAttackStyle.Thrust, 0.1f, -110f, 0.648f)]
    [InlineData(HeroAttackStyle.Thrust, 0.15f, -110f, 0.97200006f)]
    [InlineData(HeroAttackStyle.Thrust, 0.2f, -25.405231f, 1f)]
    [InlineData(HeroAttackStyle.Thrust, 0.25f, -5.5559845f, 1f)]
    [InlineData(HeroAttackStyle.Thrust, 0.3f, -2.9321792f, 1f)]
    [InlineData(HeroAttackStyle.Thrust, 0.35f, -2.0780609f, 1f)]
    [InlineData(HeroAttackStyle.Thrust, 0.4f, -2.2287471f, 1f)]
    [InlineData(HeroAttackStyle.Thrust, 0.45f, -8.057615f, 1f)]
    [InlineData(HeroAttackStyle.Thrust, 0.5f, -19.175743f, 1f)]
    [InlineData(HeroAttackStyle.Thrust, 0.55f, -32.121067f, 1f)]
    [InlineData(HeroAttackStyle.Thrust, 0.6f, -43.431526f, 1f)]
    [InlineData(HeroAttackStyle.Thrust, 0.65f, -49.645058f, 1f)]
    [InlineData(HeroAttackStyle.Thrust, 0.7f, -50f, 0.9678515f)]
    [InlineData(HeroAttackStyle.Thrust, 0.75f, -50f, 0.8367197f)]
    [InlineData(HeroAttackStyle.Thrust, 0.8f, -50f, 0.6408448f)]
    [InlineData(HeroAttackStyle.Thrust, 0.85f, -50f, 0.41973144f)]
    [InlineData(HeroAttackStyle.Thrust, 0.9f, -50f, 0.21288347f)]
    [InlineData(HeroAttackStyle.Thrust, 0.95f, -50f, 0.059804916f)]
    [InlineData(HeroAttackStyle.Thrust, 1f, -50f, 0f)]
    [InlineData(HeroAttackStyle.Overhead, 0f, -65f, 0f)]
    [InlineData(HeroAttackStyle.Overhead, 0.05f, -65f, 0.095423f)]
    [InlineData(HeroAttackStyle.Overhead, 0.1f, -65f, 0.3260286f)]
    [InlineData(HeroAttackStyle.Overhead, 0.15f, -65f, 0.6083216f)]
    [InlineData(HeroAttackStyle.Overhead, 0.2f, -66.23896f, 0.85880697f)]
    [InlineData(HeroAttackStyle.Overhead, 0.25f, -69.76891f, 0.9939895f)]
    [InlineData(HeroAttackStyle.Overhead, 0.3f, 11.038991f, 1f)]
    [InlineData(HeroAttackStyle.Overhead, 0.35f, 21.48727f, 1f)]
    [InlineData(HeroAttackStyle.Overhead, 0.4f, 20.32735f, 1f)]
    [InlineData(HeroAttackStyle.Overhead, 0.45f, 20.013298f, 1f)]
    [InlineData(HeroAttackStyle.Overhead, 0.5f, 18.572605f, 1f)]
    [InlineData(HeroAttackStyle.Overhead, 0.55f, 8.362604f, 1f)]
    [InlineData(HeroAttackStyle.Overhead, 0.6f, -6.8923407f, 1f)]
    [InlineData(HeroAttackStyle.Overhead, 0.65f, -21.465511f, 1f)]
    [InlineData(HeroAttackStyle.Overhead, 0.7f, -29.63027f, 1f)]
    [InlineData(HeroAttackStyle.Overhead, 0.75f, -30f, 0.95216876f)]
    [InlineData(HeroAttackStyle.Overhead, 0.8f, -30f, 0.77667093f)]
    [InlineData(HeroAttackStyle.Overhead, 0.85f, -30f, 0.53097403f)]
    [InlineData(HeroAttackStyle.Overhead, 0.9f, -30f, 0.27780938f)]
    [InlineData(HeroAttackStyle.Overhead, 0.95f, -30f, 0.07990754f)]
    [InlineData(HeroAttackStyle.Overhead, 1f, -30f, 0f)]
    [InlineData(HeroAttackStyle.StaffCast, 0f, -5f, 0f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.05f, -5f, 0.11488615f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.1f, -5f, 0.38427433f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.15f, -5f, 0.6952592f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.2f, -3.8340192f, 0.9349355f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.25f, -9.686176f, 1f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.3f, -17.956268f, 1f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.35f, -19.279514f, 1f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.4f, -19.917046f, 1f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.45f, -20.013342f, 1f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.5f, -24.61661f, 1f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.55f, -34.81513f, 1f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.6f, -46.707634f, 1f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.65f, -56.39282f, 1f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.7f, -60f, 0.9994984f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.75f, -60f, 0.91667557f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.8f, -60f, 0.7291231f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.85f, -60f, 0.4902603f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.9f, -60f, 0.25350636f)]
    [InlineData(HeroAttackStyle.StaffCast, 0.95f, -60f, 0.07227975f)]
    [InlineData(HeroAttackStyle.StaffCast, 1f, -60f, 0f)]
    public void WristDegrees_FromClipData_MatchesTheFormerCodeCurves(HeroAttackStyle style, float progress, float degrees, float weight)
    {
        float actual = HeroAttackPose.WristDegrees(style, WristKeys(style), progress, out float actualWeight);

        actual.Should().BeApproximately(degrees, 1e-4f, $"{style} at {progress}");
        actualWeight.Should().BeApproximately(weight, 1e-5f);
    }

    [Theory]
    [InlineData(HeroAttackStyle.Jab)]
    [InlineData(HeroAttackStyle.BowShot)]
    public void WristDegrees_ClipWithoutWrist_LeavesTheItemAtRest(HeroAttackStyle style)
    {
        _ = HeroAttackPose.WristDegrees(style, WristKeys(style), 0.4f, out float weight);
        weight.Should().Be(0f, "fists and the bow have no wrist curve");
    }

    [Theory]
    [InlineData(ActionAnimationKind.SpinSlash, "spin_slash")]
    [InlineData(ActionAnimationKind.EarthSlam, "earth_slam")]
    [InlineData(ActionAnimationKind.ShadowDash, "shadow_dash")]
    [InlineData(ActionAnimationKind.VolleyShot, "volley")]
    [InlineData(ActionAnimationKind.FlameBurst, "flame_burst")]
    [InlineData(ActionAnimationKind.LightningStrike, "lightning_strike")]
    [InlineData(ActionAnimationKind.GuardAegis, "guard_aegis")]
    public void ResolveCharacterClip_Skill_PlaysTheRigsSkillClip(ActionAnimationKind kind, string expected)
    {
        ActionState action = new(kind, 1f, 0.5f, System.Numerics.Vector2.UnitX, 0U, 0);

        Carbon.Desktop.Rendering.World.WorldSceneRenderer.ResolveCharacterClip(s_hero.Value, action, 0f, moving: false).Should().Be(expected);
        s_hero.Value.TryGetAnimation(expected, out _).Should().BeTrue();
    }

    [Fact]
    public void ResolveCharacterClip_RigWithoutSkillClips_FallsBackToTheGenericClips()
    {
        ActionState spin = new(ActionAnimationKind.SpinSlash, 1f, 0.5f, System.Numerics.Vector2.UnitX, 0U, 0);
        ActionState flame = spin with { Kind = ActionAnimationKind.FlameBurst };

        Carbon.Desktop.Rendering.World.WorldSceneRenderer.ResolveCharacterClip(null, spin, 0f, moving: false).Should().Be("slash");
        Carbon.Desktop.Rendering.World.WorldSceneRenderer.ResolveCharacterClip(null, flame, 0f, moving: false).Should().Be("cast");
    }

    [Fact]
    public void ResolveCharacterClip_ConsumeItem_PlaysEatClip()
    {
        ActionState eat = new(ActionAnimationKind.ConsumeItem, 0.56f, 0.28f, System.Numerics.Vector2.UnitX, 0U, 0);

        s_hero.Value.TryGetAnimation("eat", out CompiledVectorAnimation? clip).Should().BeTrue();
        clip!.Loop.Should().BeTrue();
        Carbon.Desktop.Rendering.World.WorldSceneRenderer.ResolveCharacterClip(s_hero.Value, eat, 0f, moving: false).Should().Be("eat");
    }

    [Fact]
    public void ClipName_Pickaxe_SwingsItsOwnClipOnTheOverheadTiming()
    {
        HeroAttackPose.ClipName(HeroAttackStyle.Overhead, ActionAnimationKind.PickaxeMine).Should().Be(HeroAttackPose.PickaxeClip);
        HeroAttackPose.ClipName(HeroAttackStyle.Overhead, ActionAnimationKind.AxeChop).Should().Be("overhead");
        s_hero.Value.TryGetAnimation(HeroAttackPose.PickaxeClip, out CompiledVectorAnimation? pick).Should().BeTrue();
        s_hero.Value.TryGetAnimation("overhead", out CompiledVectorAnimation? axe).Should().BeTrue();
        pick!.Keyframes.Select(k => k.Time).Should().Equal(axe!.Keyframes.Select(k => k.Time), "the keys sit on the same HeroAttackTiming boundaries");
        pick.PhaseMarks.Should().Be(axe.PhaseMarks);
    }

    [Theory]
    [InlineData(HeroAttackStyle.SlashForehand)]
    [InlineData(HeroAttackStyle.Overhead)]
    [InlineData(HeroAttackStyle.StaffCast)]
    public void WristDegrees_OwnsItemOnlyDuringTheSwing(HeroAttackStyle style)
    {
        HeroAttackTiming timing = HeroAttackTiming.For(style);

        ReadOnlySpan<float> keys = WristKeys(style);

        _ = HeroAttackPose.WristDegrees(style, keys, 0f, out float atStart);
        _ = HeroAttackPose.WristDegrees(style, keys, HeroAttackPose.ImpactFraction(in timing), out float atImpact);
        _ = HeroAttackPose.WristDegrees(style, keys, 1f, out float atEnd);

        atStart.Should().Be(0f, "the swing starts from the rest grip without a pop");
        atImpact.Should().Be(1f, "the item is locked to the swing at impact");
        atEnd.Should().Be(0f, "the swing hands the item back to the rest grip");
    }

    [Theory]
    [InlineData(0U, ActionAnimationKind.Punch)]
    [InlineData(StarterGameCatalog.IronSword, ActionAnimationKind.SwordSlash)]
    [InlineData(StarterGameCatalog.WoodAxe, ActionAnimationKind.AxeChop)]
    [InlineData(StarterGameCatalog.StonePickaxe, ActionAnimationKind.PickaxeMine)]
    [InlineData(StarterGameCatalog.HuntingBow, ActionAnimationKind.BowShot)]
    [InlineData(StarterGameCatalog.ArcaneStaff, ActionAnimationKind.StaffCast)]
    [InlineData(StarterGameCatalog.WoodLog, ActionAnimationKind.Punch)]
    public void ResolveActionKind_HeldItem_PicksMotion(uint itemId, ActionAnimationKind expected)
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        ItemArchetype? archetype = itemId != 0U && rules.Items.TryGet(itemId, out ItemArchetype? def) ? def : null;

        ActionAnimationRules.ResolveActionKind(archetype).Should().Be(expected);
    }

    [Theory]
    [InlineData(ActionAnimationKind.Punch, 1, HeroAttackStyle.Hook)]
    [InlineData(ActionAnimationKind.SwordSlash, 2, HeroAttackStyle.Thrust)]
    [InlineData(ActionAnimationKind.PickaxeMine, 0, HeroAttackStyle.Overhead)]
    public void ResolveActionDuration_HeroAttack_LastsItsTiming(ActionAnimationKind kind, byte combo, HeroAttackStyle style) =>
        ActionAnimationRules.ResolveActionDuration(kind, combo).Should().BeApproximately(HeroAttackTiming.For(style).Total, 1e-5f);

    [Fact]
    public void KeyframeEasing_Out_LeavesTheKeyFasterThanSmoothstep()
    {
        KeyframeEasing.Apply(KeyframeEase.Out, 0.25f).Should().BeGreaterThan(KeyframeEasing.Apply(KeyframeEase.InOut, 0.25f) + 0.2f);
        KeyframeEasing.Apply(KeyframeEase.In, 0.25f).Should().BeLessThan(KeyframeEasing.Apply(KeyframeEase.Linear, 0.25f));
        KeyframeEasing.Parse("out").Should().Be(KeyframeEase.Out);
        KeyframeEasing.Parse(null).Should().Be(KeyframeEase.InOut, "keys without an ease keep the original smoothstep");
    }

    private static CompiledKeyframe FindKey(CompiledVectorAnimation anim, float time)
    {
        foreach (CompiledKeyframe key in anim.Keyframes)
        {
            if (MathF.Abs(key.Time - time) < 2e-3f)
            {
                return key;
            }
        }

        throw new Xunit.Sdk.XunitException($"no key at t={time:0.000}");
    }

    [Fact]
    public void AttackBuffer_CoversEveryHeroSwing_SoAHeldButtonNeverMissesACooldown()
    {
        float longest = Enum.GetValues<HeroAttackStyle>().Max(style => HeroAttackTiming.For(style).Total);

        // A frame and a tick of slack on top of the clip: the client sends on the frame after it ends.
        AttackInputBuffer.Seconds.Should().BeGreaterThanOrEqualTo(longest + (1f / 60f));
    }
}
