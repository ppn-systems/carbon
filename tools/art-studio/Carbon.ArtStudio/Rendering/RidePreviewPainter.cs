// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.ArtStudio.Rendering;

/// <summary>
/// Renders a mount or boat ride with exact <c>MountPose</c> bone hierarchy, <c>RiderSeat.HipHeight</c> astride
/// seating, and <c>Behind</c> -> <c>base_hero</c> -> <c>Front</c> layering.
/// </summary>
internal static class RidePreviewPainter
{
    private const float HipHeight = 11f;
    private static readonly ColorRgba s_waterShadow = new(18, 22, 40, 90);
    private static readonly ColorRgba s_waterEdge = new(30, 58, 95, 170);
    private static readonly ColorRgba s_waterFoam = new(222, 240, 255, 190);
    private static readonly VectorBoneId[] s_legs =
        [VectorBoneId.LegLeft, VectorBoneId.LegRight, VectorBoneId.ArmBack, VectorBoneId.ArmFront];

    public static void DrawRide(
        GeometryBatch batch,
        CompiledRideArt ride,
        CompiledVectorRig? hero,
        Vector2 groundOrigin,
        Direction8 direction,
        string clipName,
        float time,
        bool silhouette = false)
    {
        VectorFacingFilter viewFacing = ViewFacingOf(direction);
        bool mirrored = VectorRigRenderer.IsMirrored(direction);
        float scale = ride.Behind.WorldHeight / ride.Behind.DesignHeight;
        bool isMount = ride.Drive == RideDrive.Legs;

        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        ride.Behind.EvaluatePose(clipName, "idle", time, isNormalized: false, bones);
        if (isMount)
        {
            ApplyMountKinematics(bones, ride.Behind, viewFacing);
        }

        if (!isMount && !silhouette)
        {
            DrawBoatUnderWater(batch, ride, groundOrigin, viewFacing, scale);
        }

        DrawRigWithBones(batch, ride.Behind, bones, groundOrigin, viewFacing, mirrored, scale, silhouette);

        if (hero is not null && !silhouette)
        {
            Vector2 seat = ride.SeatSouth;
            if (viewFacing == VectorFacingFilter.Side)
            {
                seat = ride.SeatSide;
            }
            else if (viewFacing == VectorFacingFilter.North)
            {
                seat = ride.SeatNorth;
            }
            if (mirrored)
            {
                seat.X = -seat.X;
            }

            Vector2 foot = isMount
                ? groundOrigin + seat + new Vector2(0f, HipHeight)
                : groundOrigin + seat;

            string riderClip;
            if (isMount)
            {
                riderClip = viewFacing == VectorFacingFilter.Side ? "ride_side" : "ride";
            }
            else
            {
                string preferred = ride.Drive == RideDrive.Oars
                    ? (viewFacing == VectorFacingFilter.Side ? "row_side" : "row")
                    : (viewFacing == VectorFacingFilter.Side ? "steer_side" : "steer");
                riderClip = hero.TryGetAnimation(preferred, out _) ? preferred : "idle";
            }

            VectorRigRenderer.DrawEntityRig(batch, hero, foot, direction, riderClip, 0f, isNormalized: false);
        }

        DrawRigWithBones(batch, ride.Front, bones, groundOrigin, viewFacing, mirrored, scale, silhouette);

        if (!isMount && !silhouette)
        {
            DrawBoatWaterline(batch, ride, groundOrigin, viewFacing, mirrored, scale, time);
        }
    }

    private static void DrawRigWithBones(
        GeometryBatch batch,
        CompiledVectorRig rig,
        ReadOnlySpan<BonePose> bones,
        Vector2 origin,
        VectorFacingFilter viewFacing,
        bool mirrored,
        float scale,
        bool silhouette)
    {
        if (rig.Shapes.Length == 0)
        {
            return;
        }

        float sx = mirrored ? -scale : scale;
        foreach (ref readonly CompiledVectorShape s in rig.Shapes.AsSpan())
        {
            if (s.Facing != VectorFacingFilter.Any && s.Facing != viewFacing)
            {
                continue;
            }

            BonePose pose = bones[(int)s.Bone];
            Vector2 pivot = rig.GetBonePivot(s.Bone);
            Vector2 boneOrigin = origin + new Vector2((pivot.X + pose.Dx) * sx, (pivot.Y + pose.Dy) * scale);
            float cos = MathF.Cos(pose.RotRad);
            float sin = MathF.Sin(pose.RotRad);

            CompiledVectorShape local = TransformToBone(in s, pivot, cos, sin, pose.ScaleX, pose.ScaleY);
            DrawScaledShape(batch, in local, boneOrigin, sx, scale, silhouette);
        }
    }

    private static CompiledVectorShape TransformToBone(in CompiledVectorShape s, Vector2 pivot, float cos, float sin, float bScaleX, float bScaleY)
    {
        if (s.PolygonPoints is { } pts)
        {
            Vector2[] moved = new Vector2[pts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                moved[i] = TurnPoint(pts[i] - pivot, cos, sin, bScaleX, bScaleY);
            }

            return new CompiledVectorShape(
                s.Kind, s.Bone, s.Facing, s.P0, s.P1, s.RotRad, s.Thickness, s.Color,
                s.HasOutline, s.OutlineColor, s.OutlineThickness, moved, s.Role, s.Shade);
        }

        Vector2 p0 = TurnPoint(s.P0 - pivot, cos, sin, bScaleX, bScaleY);
        Vector2 p1 = s.Kind is VectorShapeKind.Capsule or VectorShapeKind.Line
            ? TurnPoint(s.P1 - pivot, cos, sin, bScaleX, bScaleY)
            : s.P1;
        return new CompiledVectorShape(
            s.Kind, s.Bone, s.Facing, p0, p1, s.RotRad, s.Thickness, s.Color,
            s.HasOutline, s.OutlineColor, s.OutlineThickness, null, s.Role, s.Shade);
    }

    private static void DrawScaledShape(GeometryBatch batch, in CompiledVectorShape s, Vector2 origin, float sx, float sy, bool silhouette)
    {
        if (sx >= 0f)
        {
            CompiledShapeDrawer.DrawShape(batch, in s, origin, sy, silhouette);
            return;
        }

        if (s.PolygonPoints is { } pts)
        {
            Vector2[] flipped = new Vector2[pts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                flipped[i] = new Vector2(-pts[i].X, pts[i].Y);
            }

            Array.Reverse(flipped);
            CompiledVectorShape mir = new(
                s.Kind, s.Bone, s.Facing, s.P0, s.P1, -s.RotRad, s.Thickness, s.Color,
                s.HasOutline, s.OutlineColor, s.OutlineThickness, flipped, s.Role, s.Shade);
            CompiledShapeDrawer.DrawShape(batch, in mir, origin, sy, silhouette);
            return;
        }

        Vector2 fp0 = s.Kind == VectorShapeKind.Rect ? new Vector2(-s.P0.X - s.P1.X, s.P0.Y) : new Vector2(-s.P0.X, s.P0.Y);
        Vector2 fp1 = s.Kind is VectorShapeKind.Capsule or VectorShapeKind.Line ? new Vector2(-s.P1.X, s.P1.Y) : s.P1;
        CompiledVectorShape mirSimple = new(
            s.Kind, s.Bone, s.Facing, fp0, fp1, -s.RotRad, s.Thickness, s.Color,
            s.HasOutline, s.OutlineColor, s.OutlineThickness, null, s.Role, s.Shade);
        CompiledShapeDrawer.DrawShape(batch, in mirSimple, origin, sy, silhouette);
    }

    private static Vector2 TurnPoint(Vector2 v, float cos, float sin, float sx, float sy)
    {
        float x = v.X * sx;
        float y = v.Y * sy;
        return new Vector2((x * cos) - (y * sin), (x * sin) + (y * cos));
    }

    private static void ApplyMountKinematics(Span<BonePose> bones, CompiledVectorRig rig, VectorFacingFilter viewFacing)
    {
        if (viewFacing != VectorFacingFilter.Side)
        {
            ref BonePose head = ref bones[(int)VectorBoneId.Head];
            head.Dy += MathF.Sin(head.RotRad) * 8f;
            head.RotRad = 0f;
            ref BonePose tail = ref bones[(int)VectorBoneId.Tail];
            tail.Dx += MathF.Sin(tail.RotRad) * 5f;
            tail.RotRad = 0f;
            bones[(int)VectorBoneId.Body].RotRad = 0f;
            for (int i = 0; i < s_legs.Length; i++)
            {
                bones[(int)s_legs[i]].RotRad = 0f;
            }
        }

        for (int i = 0; i < s_legs.Length; i++)
        {
            ref BonePose leg = ref bones[(int)s_legs[i]];
            float cos = MathF.Cos(leg.RotRad);
            if (MathF.Abs(cos) > 0.2f)
            {
                leg.ScaleY /= cos;
            }
        }

        Hang(bones, rig, VectorBoneId.Head, VectorBoneId.Body);
        Hang(bones, rig, VectorBoneId.Tail, VectorBoneId.Body);
        Hang(bones, rig, VectorBoneId.Headgear, VectorBoneId.Head);
        Hang(bones, rig, VectorBoneId.Aura, VectorBoneId.Head);
        bones[(int)VectorBoneId.Cape].ScaleY = 0f;
        Hang(bones, rig, VectorBoneId.Cape, VectorBoneId.Head);
    }

    private static void Hang(Span<BonePose> bones, CompiledVectorRig rig, VectorBoneId child, VectorBoneId parent)
    {
        BonePose carrier = bones[(int)parent];
        ref BonePose bone = ref bones[(int)child];
        Vector2 own = rig.GetBonePivot(child);
        Vector2 about = rig.GetBonePivot(parent);
        (float sin, float cos) = MathF.SinCos(carrier.RotRad);
        Vector2 arm = own + new Vector2(bone.Dx, bone.Dy) - about;
        Vector2 moved = about + new Vector2((arm.X * cos) - (arm.Y * sin), (arm.X * sin) + (arm.Y * cos)) + new Vector2(carrier.Dx, carrier.Dy) - own;
        bone.Dx = moved.X;
        bone.Dy = moved.Y;
        bone.RotRad += carrier.RotRad;
    }

    private static VectorFacingFilter ViewFacingOf(Direction8 direction) => direction switch
    {
        Direction8.North => VectorFacingFilter.North,
        Direction8.East or Direction8.West => VectorFacingFilter.Side,
        Direction8.South or Direction8.NorthEast or Direction8.NorthWest or
            Direction8.SouthEast or Direction8.SouthWest or _ => VectorFacingFilter.South,
    };

    private static void DrawBoatUnderWater(
        GeometryBatch batch,
        CompiledRideArt ride,
        Vector2 groundOrigin,
        VectorFacingFilter viewFacing,
        float scale)
    {
        float length = ride.Length > 0f ? ride.Length : 58f;
        float beam = ride.Beam > 0f ? ride.Beam : 30f;

        Vector2 centre;
        float rx;
        float ry;
        if (viewFacing == VectorFacingFilter.Side)
        {
            centre = groundOrigin + new Vector2(0f, 3f * scale);
            rx = ((length * 0.5f) + 2f) * scale;
            ry = beam * 0.30f * scale;
        }
        else
        {
            centre = groundOrigin + new Vector2(0f, (2f - (length * 0.08f)) * scale);
            rx = ((beam * 0.5f) + 3f) * scale;
            ry = length * 0.34f * scale;
        }

        Span<Vector2> pts = stackalloc Vector2[12];
        for (int i = 0; i < 12; i++)
        {
            float a = i * MathF.Tau / 12f;
            pts[i] = centre + new Vector2(MathF.Cos(a) * rx, MathF.Sin(a) * ry);
        }

        batch.FillConvexPolygon(pts, s_waterShadow);
    }

    private static void DrawBoatWaterline(
        GeometryBatch batch,
        CompiledRideArt ride,
        Vector2 groundOrigin,
        VectorFacingFilter viewFacing,
        bool mirrored,
        float scale,
        float time)
    {
        float length = ride.Length > 0f ? ride.Length : 58f;
        float beam = ride.Beam > 0f ? ride.Beam : 30f;

        Vector2 centre;
        float across;
        float along;
        if (viewFacing == VectorFacingFilter.Side)
        {
            centre = groundOrigin + new Vector2((mirrored ? 2f : -2f) * scale, -3.5f * scale);
            across = ((length * 0.5f) - 5f) * scale;
            along = beam * 0.24f * scale;
        }
        else
        {
            centre = groundOrigin + new Vector2(0f, 1f * scale);
            across = beam * 0.5f * scale;
            along = length * scale;
        }

        int middle = (int)MathF.Round(centre.X);
        int half = (int)MathF.Round(across);
        for (int column = -half; column <= half; column++)
        {
            float x = column;
            float t = MathF.Min(1f, MathF.Abs(x) / MathF.Max(1f, across));
            float h;
            if (viewFacing == VectorFacingFilter.Side)
            {
                h = along * MathF.Sqrt(MathF.Max(0f, 1f - (t * t * t * t)));
            }
            else
            {
                float shoulder = MathF.Max(0f, t - 0.72f) / 0.28f;
                h = viewFacing == VectorFacingFilter.South
                    ? along * (0.42f - (0.21f * MathF.Min(t, 0.72f) / 0.72f) - (0.23f * shoulder))
                    : along * (0.40f - (0.36f * shoulder));
            }

            int row = (int)MathF.Round(centre.Y + h);
            if (Scramble(column / 6) % 7 != 0)
            {
                batch.FillRectangle(new RectangleF(middle + column, row, 1f, 1f), s_waterEdge);
            }

            if (Scramble((column + (int)(time * 5f)) / 3) % 5 < 3)
            {
                batch.FillRectangle(new RectangleF(middle + column, row + 1, 1f, 1f), s_waterFoam);
            }
        }
    }

    private static uint Scramble(int value) => ((uint)value * 2654435761u) >> 24;
}
