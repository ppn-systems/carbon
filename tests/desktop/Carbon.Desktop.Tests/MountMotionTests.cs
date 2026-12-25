// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 188: how a mount gallops, stands, is got on and off and throws its rider.</summary>
public sealed class MountMotionTests
{
    private const float Frame = 1f / 60f;

    [Theory]
    [InlineData(440U, 1.85f)]
    [InlineData(441U, 2.0f)]
    [InlineData(442U, 2.15f)]
    public void Gallop_TurnsEveryThirdToHalfSecond_AndADownHoofStaysOnItsSpot(uint item, float mountSpeed)
    {
        CompiledVectorRig rig = MountStage.Mount(item).Behind;
        float speed = MountStage.GallopSpeed(mountSpeed);
        rig.TryGetAnimation("run", out CompiledVectorAnimation? run).Should().BeTrue();

        float cycle = run!.StrideLength * (rig.WorldHeight / rig.DesignHeight) / speed;

        cycle.Should().BeInRange(0.35f, 0.5f);
        foreach ((VectorBoneId leg, float landing) in new[]
        {
            (VectorBoneId.LegRight, 0f), (VectorBoneId.LegLeft, 0.12f), (VectorBoneId.ArmFront, 0.30f), (VectorBoneId.ArmBack, 0.42f),
        })
        {
            float start = Hoof(rig, run, leg, landing * run.Duration) + (speed * landing * cycle);
            for (float down = 0f; down <= 0.1f; down += 0.01f)
            {
                float phase = landing + down;
                float onGround = Hoof(rig, run, leg, phase * run.Duration) + (speed * phase * cycle);
                onGround.Should().BeApproximately(start, 1f, $"{leg} at {phase:F2} of the cycle");
            }
        }
    }

    [Theory]
    [InlineData(440U)]
    [InlineData(441U)]
    [InlineData(442U)]
    public void Rider_ShowsTheSameSideAsTheAnimal_AtEveryHeading(uint item)
    {
        CompiledMountArt mount = MountStage.Mount(item);
        for (int degrees = 0; degrees < 360; degrees += 5)
        {
            float radians = degrees * MathF.PI / 180f;
            Direction8 direction = DirectionExtensions.FromVector(new Vector2(MathF.Cos(radians), MathF.Sin(radians)));

            MountScene scene = new MountStage().Frame(mount, 10f, direction);

            scene.View.Should().Be(RigPoser.ViewOf(direction), $"{degrees} degrees");
            scene.RiderClip.Should().Be(scene.View == RigView.Side ? "ride_side" : "ride");
        }
    }

    [Theory]
    [InlineData(440U)]
    [InlineData(441U)]
    [InlineData(442U)]
    public void Rider_SitsOnTheSeat_WhileTheAnimalGallops(uint item)
    {
        CompiledMountArt mount = MountStage.Mount(item);
        foreach (Direction8 direction in (Direction8[])[Direction8.East, Direction8.South, Direction8.North])
        {
            MountStage stage = new();
            float time = 10f;
            for (int moment = 0; moment < 16; moment++)
            {
                MountScene scene = default;
                for (int i = 0; i < 2; i++)
                {
                    scene = stage.Frame(mount, time += Frame, direction, new Vector2(360f, 0f));
                }

                (float sin, float cos) = MathF.SinCos(scene.RiderTilt);
                Vector2 hips = scene.RiderFoot + new Vector2(RiderSeat.HipHeight * sin, -RiderSeat.HipHeight * cos);
                Vector2 seat = MountStage.Foot + RiderSeat.Of(mount, scene.View, scene.Mirrored);
                Vector2 saddle = seat + new Vector2(0f, stage.Presenter.Bones[(int)VectorBoneId.Body].Dy);

                Vector2.Distance(hips, saddle).Should().BeLessThanOrEqualTo(1f, $"{direction}, moment {moment}");
            }
        }
    }

    [Theory]
    [InlineData(440U)]
    [InlineData(441U)]
    [InlineData(442U)]
    public void StartingAndStopping_NeverJumpMoreThanTwoCells(uint item)
    {
        CompiledMountArt mount = MountStage.Mount(item);
        MountStage stage = new();
        float time = 10f;
        BonePose[] last = [];
        for (int i = 0; i < 90; i++)
        {
            Vector2 velocity = i is >= 30 and < 60 ? new Vector2(360f, 0f) : Vector2.Zero;
            MountScene scene = stage.Frame(mount, time += Frame, Direction8.East, velocity);
            BonePose[] bones = stage.Presenter.Bones.ToArray();
            bool turns = i is (>= 29 and <= 45) or (>= 59 and <= 75);
            if (turns && last.Length > 0)
            {
                Math.Abs(bones[(int)VectorBoneId.Body].Dy - last[(int)VectorBoneId.Body].Dy)
                    .Should().BeLessThanOrEqualTo(2f * MountStage.ArtPixel, $"frame {i} ({scene.View})");
            }

            last = bones;
        }
    }

    [Theory]
    [InlineData(440U)]
    [InlineData(441U)]
    [InlineData(442U)]
    public void StandingAnimal_ChangesItsPictureWithinFiveSeconds_TheSameForTheSameRiderAndClock(uint item)
    {
        CompiledMountArt mount = MountStage.Mount(item);
        MountStage stage = new();
        MountStage twin = new();
        MountScene first = stage.Frame(mount, 10f);
        _ = twin.Frame(mount, 10f);
        float[] still = Heights(stage, in first);
        bool changed = false;
        for (float time = 10.1f; time < 15f; time += 0.05f)
        {
            MountScene scene = stage.Frame(mount, time);
            MountScene other = twin.Frame(mount, time);
            float[] now = Heights(stage, in scene);
            Heights(twin, in other).Should().Equal(now);
            changed |= !now.SequenceEqual(still);
        }

        changed.Should().BeTrue();
    }

    [Fact]
    public void StandingAnimal_WithReducedMotion_KeepsOnePose()
    {
        CompiledMountArt mount = MountStage.Mount(440U);
        MountStage stage = new();
        MountScene first = stage.Frame(mount, 10f, feel: MountStage.Reduced);
        float[] still = Heights(stage, in first);

        for (float time = 10.1f; time < 25f; time += 0.1f)
        {
            MountScene scene = stage.Frame(mount, time, feel: MountStage.Reduced);

            Heights(stage, in scene).Should().Equal(still, $"at {time:F1}");
        }
    }

    [Fact]
    public void StruckFigure_WithReducedMotion_IsNeitherShovedNorSquashed()
    {
        (Vector2 offset, Vector2? squash) = HurtRecoil.Sample(0.12f, 1f, Vector2.UnitX, reduceMotion: false);
        (Vector2 calm, Vector2? flat) = HurtRecoil.Sample(0.12f, 1f, Vector2.UnitX, reduceMotion: true);

        offset.Should().NotBe(Vector2.Zero);
        squash.Should().NotBeNull();
        calm.Should().Be(Vector2.Zero);
        flat.Should().BeNull();
    }

    [Fact]
    public void RiderWhoComesIntoViewMounted_StartsNoChange()
    {
        MountStage stage = new();

        _ = stage.Frame(MountStage.Mount(440U), 10f);
        _ = stage.Frame(MountStage.Mount(440U), 10.1f);

        stage.Presenter.Changes.Count.Should().Be(0);
    }

    [Fact]
    public void Changes_NeverHoldMoreThanEight()
    {
        MountStage stage = new();
        for (ulong rider = 1UL; rider <= 20UL; rider++)
        {
            _ = stage.Frame(null, 10f, rider: rider);
        }

        for (ulong rider = 1UL; rider <= 20UL; rider++)
        {
            _ = stage.Frame(MountStage.Mount(440U), 10.01f, rider: rider);
        }

        stage.Presenter.Changes.Count.Should().Be(8, "the table holds eight");
    }

    [Fact]
    public void Mounting_HopsUpFromTheGround_AndEndsOnTheSaddle()
    {
        CompiledMountArt mount = MountStage.Mount(440U);
        MountStage stage = new();
        _ = stage.Frame(null, 10f);
        MountScene start = stage.Frame(mount, 10.01f);
        MountScene middle = stage.Frame(mount, 10.12f);
        MountScene done = stage.Frame(mount, 10.4f);

        start.Alpha.Should().BeLessThan(20);
        start.RiderFoot.Y.Should().BeApproximately(MountStage.Foot.Y, 0.5f);
        middle.RiderFoot.Y.Should().BeLessThan(done.RiderFoot.Y, "the hop carries the rider above the saddle");
        done.Alpha.Should().Be(255);
        stage.Presenter.Changes.Count.Should().Be(0);
    }

    [Fact]
    public void GettingOff_RaisesDustThatPlaysOut()
    {
        MountStage stage = new();
        _ = stage.Frame(MountStage.Mount(440U), 10f);
        _ = stage.Frame(null, 10.01f);

        MountScene late = stage.Frame(null, 10.01f + 0.3f);
        _ = stage.Frame(null, 10.5f);

        late.ChangeDust.Should().BeInRange(0.5f, 1f, "the puff of the feet is still settling");
        late.Alpha.Should().Be(0, "the animal is gone by now");
        stage.Presenter.Changes.Count.Should().Be(0);
    }

    [Theory]
    [InlineData((int)Direction8.East, 1, 0)]
    [InlineData((int)Direction8.West, -1, 0)]
    [InlineData((int)Direction8.North, 0, -1)]
    [InlineData((int)Direction8.South, 0, 1)]
    public void ThrownAnimal_RunsTheWayItFaces(int heading, int x, int y)
    {
        Direction8 direction = (Direction8)heading;
        MountStage stage = new();
        _ = stage.Frame(MountStage.Mount(440U), 10f, direction);
        _ = stage.Frame(null, 10.01f, direction, effects: ActorVisualEffectMask.Unsaddled);

        MountScene fleeing = stage.Frame(null, 10.55f, direction, effects: ActorVisualEffectMask.Unsaddled);

        Vector2 gone = fleeing.Origin - MountStage.Foot;
        Vector2.Dot(gone, new Vector2(x, y)).Should().BeGreaterThan(20f);
        MathF.Abs((gone.X * y) - (gone.Y * x)).Should().BeLessThan(1f, "it does not slide sideways");
    }

    [Theory]
    [InlineData(1.85f)]
    [InlineData(3f)]
    public void Legs_AdvanceByTheDistanceMoved_OverTheStride(float mountSpeed)
    {
        CompiledMountArt mount = MountStage.Mount(440U);
        mount.Behind.TryGetAnimation("run", out CompiledVectorAnimation? run).Should().BeTrue();
        float speed = MountStage.GallopSpeed(mountSpeed);
        MountStage stage = new();
        float time = 10f;
        float before = 0f;
        for (int frame = 0; frame < 20; frame++)
        {
            _ = stage.Frame(mount, time += Frame, velocity: new Vector2(speed, 0f));
            float phase = PhaseOf(run!, stage.Presenter.Bones);
            if (frame > 0)
            {
                float step = (phase - before + 1f) % 1f;
                step.Should().BeApproximately(speed * Frame / run!.StrideLength, 0.002f, $"frame {frame}");
            }

            before = phase;
        }
    }

    // The point of the cycle whose leg pose is nearest to the one shown.
    private static float PhaseOf(CompiledVectorAnimation run, ReadOnlySpan<BonePose> shown)
    {
        Span<BonePose> then = stackalloc BonePose[(int)VectorBoneId.Count];
        float best = float.MaxValue;
        float phase = 0f;
        for (int i = 0; i < 2000; i++)
        {
            CompiledVectorRig.SampleClip(run, run.Duration * i / 2000f, isNormalized: false, then);
            float off = 0f;
            foreach (VectorBoneId leg in (ReadOnlySpan<VectorBoneId>)[VectorBoneId.LegLeft, VectorBoneId.LegRight, VectorBoneId.ArmFront, VectorBoneId.ArmBack])
            {
                float turn = then[(int)leg].RotRad - shown[(int)leg].RotRad;
                off += turn * turn;
            }

            if (off < best)
            {
                (best, phase) = (off, i / 2000f);
            }
        }

        return phase;
    }

    [Fact]
    public void ThrownRider_SitsOnlyUntilTheFirstStep()
    {
        CompiledMountArt mount = MountStage.Mount(440U);
        MountStage stage = new();
        _ = stage.Frame(mount, 10f);
        _ = stage.Frame(null, 10.01f, effects: ActorVisualEffectMask.Unsaddled);

        MountScene landed = stage.Frame(null, 10.35f, effects: ActorVisualEffectMask.Unsaddled);
        MountScene stepped = stage.Frame(null, 10.36f, velocity: new Vector2(80f, 0f), effects: ActorVisualEffectMask.Unsaddled);

        landed.RiderClip.Should().Be("sit");
        stepped.RiderClip.Should().NotBe("sit");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Change_WithReducedMotion_OnlyFades(bool thrown)
    {
        CompiledMountArt mount = MountStage.Mount(440U);
        MountStage stage = new();
        _ = stage.Frame(thrown ? mount : null, 10f, feel: MountStage.Reduced);
        ActorVisualEffectMask effects = thrown ? ActorVisualEffectMask.Unsaddled : ActorVisualEffectMask.None;
        CompiledMountArt? after = thrown ? null : mount;
        _ = stage.Frame(after, 10.01f, feel: MountStage.Reduced, effects: effects);

        MountScene half = stage.Frame(after, 10.085f, feel: MountStage.Reduced, effects: effects);

        half.Alpha.Should().BeInRange(60, 200);
        half.Origin.Should().Be(MountStage.Foot);
        half.Tilt.Should().Be(0f);
        half.HeightScale.Should().Be(1f);
        half.ChangeDust.Should().BeLessThan(0f);
    }

    // Where a leg's hoof stands east of the animal's feet, in rig units, as the clip swings and stretches it.
    private static float Hoof(CompiledVectorRig rig, CompiledVectorAnimation clip, VectorBoneId leg, float time)
    {
        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        CompiledVectorRig.SampleClip(clip, time, isNormalized: false, bones);
        Vector2 pivot = rig.GetBonePivot(leg);
        BonePose pose = bones[(int)leg];
        return pivot.X + pose.Dx - (MathF.Sin(pose.RotRad) * -pivot.Y / MathF.Cos(pose.RotRad));
    }

    private static float[] Heights(MountStage stage, in MountScene scene)
    {
        using HeadlessGeometry drawn = stage.Draw(in scene);
        return [.. drawn.Vertices.ToArray().Select(v => v.Position.Y)];
    }
}
