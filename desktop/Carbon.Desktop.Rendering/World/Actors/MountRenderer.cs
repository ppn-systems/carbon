// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Draws the animal under a rider in four directions with its walk cycle (ADR-105). A character is riding when the item
/// they hold is a mount, the ground allows it and no hit has thrown them, all of which the client knows for itself and,
/// from the synced held item and visual effects, for everyone else.
/// </summary>
public static class MountRenderer
{
    /// <summary>Height the saddle lifts its rider above the ground.</summary>
    public const float SaddleLift = 11f;

    private const int OvalPoints = 14;
    private const float StrideRadiansPerUnit = 0.11f;

    private static readonly ColorRgba s_outline = new(15, 23, 42, 255);
    private static readonly ColorRgba s_saddle = new(127, 29, 29, 255);
    private static readonly ColorRgba s_rein = new(68, 44, 24, 255);
    private static readonly ColorRgba s_trouser = new(51, 65, 85, 255);

    /// <summary>The animal drawn under a character.</summary>
    public enum Breed
    {
        /// <summary>On foot.</summary>
        None = 0,

        /// <summary>The brown horse.</summary>
        Horse = 1,

        /// <summary>The grey wolf.</summary>
        Wolf = 2,

        /// <summary>The forest stag.</summary>
        Stag = 3,
    }

    private readonly record struct Coat(ColorRgba Body, ColorRgba Shade, ColorRgba Mane, ColorRgba Muzzle);

    /// <summary>Resolves the animal under a character holding <paramref name="heldItem"/> at a position.</summary>
    /// <param name="world">Terrain.</param>
    /// <param name="kind">World kind.</param>
    /// <param name="worldId">World identifier.</param>
    /// <param name="heldItem">Definition of the held item; <see langword="null"/> with empty hands.</param>
    /// <param name="effects">The character's visual effects; a thrown rider is on foot.</param>
    /// <param name="position">Character position.</param>
    public static Breed Resolve(
        ChunkWorld2D world,
        WorldKind kind,
        string worldId,
        ItemArchetype? heldItem,
        ActorVisualEffectMask effects,
        Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(world);
        return heldItem is { MountSpeed: > 0f } &&
            (effects & ActorVisualEffectMask.Unsaddled) == 0 &&
            MountRules.AllowsRiding(world, kind, worldId, position)
                ? heldItem.Code switch
                {
                    "grey_wolf" => Breed.Wolf,
                    "forest_stag" => Breed.Stag,
                    _ => Breed.Horse,
                }
                : Breed.None;
    }

    /// <summary>Gets how far a rider's name plate is lifted: the saddle's height when riding, else 0.</summary>
    /// <param name="world">World read model.</param>
    /// <param name="heldItemId">The character's held item.</param>
    /// <param name="effects">The character's visual effects.</param>
    /// <param name="position">Character position.</param>
    public static float LiftOf(IWorldReadModel world, uint heldItemId, ActorVisualEffectMask effects, Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(world);
        return heldItemId != 0U &&
            world.Items.Rules.Items.TryGet(heldItemId, out ItemArchetype? held) && held.MountSpeed > 0f &&
            Resolve(world.ChunkWorld, world.WorldKind, world.WorldId, held, effects, position) != Breed.None
                ? SaddleLift
                : 0f;
    }

    /// <summary>Gets the four-way direction a mount is drawn in: east or west when the facing is mostly sideways.</summary>
    public static Vector2 Heading(Vector2 facing) =>
        MathF.Abs(facing.X) >= MathF.Abs(facing.Y)
            ? (facing.X < 0f ? -Vector2.UnitX : Vector2.UnitX)
            : (facing.Y < 0f ? -Vector2.UnitY : Vector2.UnitY);

    /// <summary>Draws the parts of the animal behind the rider; call before the character.</summary>
    public static void DrawBehind(GeometryBatch batch, Vector2 footPos, Breed breed, Vector2 facing, Vector2 velocity, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (breed == Breed.None)
        {
            return;
        }

        Coat coat = CoatOf(breed);
        Vector2 heading = Heading(facing);
        float phase = Stride(footPos, velocity, time);
        batch.FillRadialGradient(footPos, 19f, new ColorRgba(0, 0, 0, 90), new ColorRgba(0, 0, 0, 0), 20, heading.X != 0f ? 0.4f : 0.55f);

        if (heading.X != 0f)
        {
            float s = heading.X;
            Leg(batch, footPos + new Vector2(s * -8f, 0f), coat.Shade, phase + MathF.PI, s);
            Leg(batch, footPos + new Vector2(s * 12f, 0f), coat.Shade, phase, s);
            Tail(batch, footPos + new Vector2(s * -15f, -17f), new Vector2(-s, 0.4f), breed, coat, phase);
        }
        else if (heading.Y > 0f)
        {
            // Coming toward the camera: the hind end is the far end.
            Tail(batch, footPos + new Vector2(8f, -18f), new Vector2(0.6f, 0.7f), breed, coat, phase);
            Leg(batch, footPos + new Vector2(-8f, -3f), coat.Shade, phase + MathF.PI, 0f);
            Leg(batch, footPos + new Vector2(8f, -3f), coat.Shade, phase, 0f);
            Oval(batch, footPos + new Vector2(0f, -16f), 10f, 9f, coat.Shade);
        }
        else
        {
            // Going away: the neck and head are the far end, seen past the rider's shoulders.
            Leg(batch, footPos + new Vector2(-6f, -4f), coat.Shade, phase, 0f);
            Leg(batch, footPos + new Vector2(6f, -4f), coat.Shade, phase + MathF.PI, 0f);
            Oval(batch, footPos + new Vector2(0f, -22f), 6f, 10f, coat.Body);
            HeadFromBehind(batch, footPos + new Vector2(0f, -35f), breed, coat);
        }
    }

    /// <summary>Draws the parts of the animal in front of the rider; call after the character.</summary>
    public static void DrawFront(GeometryBatch batch, Vector2 footPos, Breed breed, Vector2 facing, Vector2 velocity, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (breed == Breed.None)
        {
            return;
        }

        Coat coat = CoatOf(breed);
        Vector2 heading = Heading(facing);
        float phase = Stride(footPos, velocity, time);
        float bob = velocity.LengthSquared() > 9f ? MathF.Abs(MathF.Sin(phase)) * 1.2f : 0f;
        Vector2 up = new(0f, -bob);

        if (heading.X != 0f)
        {
            float s = heading.X;
            Span<Vector2> neck = [
                footPos + up + new Vector2(s * 7f, -19f),
                footPos + up + new Vector2(s * 16f, -31f),
                footPos + up + new Vector2(s * 21f, -28f),
                footPos + up + new Vector2(s * 16f, -13f),
            ];
            batch.FillConvexPolygon(neck, coat.Body);
            batch.DrawLine(neck[0], neck[1], coat.Mane, breed == Breed.Stag ? 1.5f : 4f);
            batch.DrawLine(neck[3], neck[2], s_outline, 1.1f);
            Oval(batch, footPos + up + new Vector2(0f, -15f), 16f, 7.5f, coat.Body);
            HeadInProfile(batch, footPos + up + new Vector2(s * 20f, -30f), s, breed, coat);
            batch.DrawLine(footPos + up + new Vector2(s * 25f, -28f), footPos + up + new Vector2(s * 5f, -23f), s_rein, 1f);
            Leg(batch, footPos + new Vector2(s * -12f, 1f), coat.Body, phase, s);
            Leg(batch, footPos + new Vector2(s * 8f, 1f), coat.Body, phase + MathF.PI, s);

            // The saddle cloth and the rider's near leg over the flank.
            Oval(batch, footPos + up + new Vector2(0f, -19f), 7f, 4.5f, s_saddle);
            batch.DrawLine(footPos + up + new Vector2(0f, -21f), footPos + up + new Vector2(s * 4f, -15f), s_trouser, 4f);
            batch.DrawLine(footPos + up + new Vector2(s * 4f, -15f), footPos + up + new Vector2(s * 3f, -8f), s_trouser, 3.4f);
            batch.FillCircle(footPos + up + new Vector2(s * 4f, -7f), 2.2f, s_rein, 8);
        }
        else if (heading.Y > 0f)
        {
            Leg(batch, footPos + new Vector2(-5f, 2f), coat.Body, phase, 0f);
            Leg(batch, footPos + new Vector2(5f, 2f), coat.Body, phase + MathF.PI, 0f);
            Oval(batch, footPos + up + new Vector2(0f, -13f), 9f, 9f, coat.Body);
            Oval(batch, footPos + up + new Vector2(0f, -18f), 4.5f, 7f, coat.Body);
            HeadFromFront(batch, footPos + up + new Vector2(0f, -20f), breed, coat);
            RiderLegs(batch, footPos + up);
        }
        else
        {
            Leg(batch, footPos + new Vector2(-7f, 2f), coat.Body, phase + MathF.PI, 0f);
            Leg(batch, footPos + new Vector2(7f, 2f), coat.Body, phase, 0f);
            Oval(batch, footPos + up + new Vector2(0f, -15f), 10.5f, 9f, coat.Body);
            Tail(batch, footPos + up + new Vector2(0f, -19f), Vector2.UnitY, breed, coat, phase);
            RiderLegs(batch, footPos + up);
        }
    }

    private static Coat CoatOf(Breed breed) => breed switch
    {
        Breed.Wolf => new(new(125, 135, 150, 255), new(84, 93, 108, 255), new(70, 78, 92, 255), new(214, 219, 226, 255)),
        Breed.Stag => new(new(176, 122, 70, 255), new(128, 86, 48, 255), new(110, 74, 40, 255), new(238, 224, 196, 255)),
        Breed.None or Breed.Horse or _ => new(new(139, 82, 45, 255), new(100, 58, 32, 255), new(48, 28, 18, 255), new(190, 140, 100, 255)),
    };

    // The legs step with the ground covered, so slow ground slows the gait.
    private static float Stride(Vector2 footPos, Vector2 velocity, float time) =>
        velocity.LengthSquared() > 9f ? (time * velocity.Length() * StrideRadiansPerUnit) + ((footPos.X + footPos.Y) * 0.001f) : 0f;

    private static void Leg(GeometryBatch batch, Vector2 hoof, ColorRgba color, float phase, float side)
    {
        float swing = phase == 0f ? 0f : MathF.Sin(phase);
        float lift = MathF.Max(0f, MathF.Cos(phase)) * (swing == 0f ? 0f : 3.5f);
        Vector2 foot = hoof + new Vector2(side * swing * 4f, -lift);
        Vector2 hip = new(hoof.X, hoof.Y - 12f);
        batch.DrawLine(hip, foot, s_outline, 4.6f);
        batch.DrawLine(hip, foot, color, 3f);
        batch.FillCircle(foot, 2f, s_outline, 8);
    }

    private static void Tail(GeometryBatch batch, Vector2 root, Vector2 direction, Breed breed, in Coat coat, float phase)
    {
        Vector2 sway = new(0f, MathF.Sin(phase * 0.5f) * 1.5f);
        if (breed == Breed.Stag)
        {
            Oval(batch, root + (direction * 3f), 3f, 3.5f, coat.Muzzle);
            return;
        }

        Vector2 mid = root + (direction * 6f) + new Vector2(0f, 2f);
        Vector2 tip = mid + (direction * 4f) + new Vector2(0f, 7f) + sway;
        float width = breed == Breed.Wolf ? 6f : 4.5f;
        batch.DrawLine(root, mid, coat.Mane, width);
        batch.DrawLine(mid, tip, coat.Mane, width * 0.75f);
        if (breed == Breed.Wolf)
        {
            batch.FillCircle(tip, 2f, coat.Muzzle, 8);
        }
    }

    private static void HeadInProfile(GeometryBatch batch, Vector2 head, float s, Breed breed, in Coat coat)
    {
        Ears(batch, head + new Vector2(-s * 2f, -3f), breed, coat, spread: 2.5f);
        Oval(batch, head, 5.5f, 4.5f, coat.Body);
        Oval(batch, head + new Vector2(s * 5.5f, 2f), 3.8f, 2.8f, coat.Muzzle);
        batch.FillCircle(head + new Vector2(s * 1.5f, -1f), 1.1f, breed == Breed.Wolf ? new ColorRgba(250, 204, 21, 255) : s_outline, 6);
    }

    private static void HeadFromFront(GeometryBatch batch, Vector2 head, Breed breed, in Coat coat)
    {
        Ears(batch, head + new Vector2(0f, -4f), breed, coat, spread: 4.5f);
        Oval(batch, head, 5.5f, 6f, coat.Body);
        Oval(batch, head + new Vector2(0f, 4f), 3.6f, 3f, coat.Muzzle);
        ColorRgba eye = breed == Breed.Wolf ? new ColorRgba(250, 204, 21, 255) : s_outline;
        batch.FillCircle(head + new Vector2(-2.8f, -1f), 1.1f, eye, 6);
        batch.FillCircle(head + new Vector2(2.8f, -1f), 1.1f, eye, 6);
    }

    private static void HeadFromBehind(GeometryBatch batch, Vector2 head, Breed breed, in Coat coat)
    {
        Ears(batch, head + new Vector2(0f, -3f), breed, coat, spread: 4.5f);
        Oval(batch, head, 5f, 5f, coat.Body);
        batch.DrawLine(head + new Vector2(0f, -4f), head + new Vector2(0f, 8f), coat.Mane, breed == Breed.Stag ? 1.5f : 3.5f);
    }

    private static void Ears(GeometryBatch batch, Vector2 crown, Breed breed, in Coat coat, float spread)
    {
        float height = breed == Breed.Wolf ? 6f : 4.5f;
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 root = crown + new Vector2(i * spread * 0.7f, 0f);
            batch.FillTriangle(root + new Vector2(-2f, 0f), root + new Vector2(2f, 0f), root + new Vector2(i * 1.5f, -height), coat.Shade);
            if (breed == Breed.Stag)
            {
                ColorRgba antler = new(232, 214, 176, 255);
                Vector2 fork = root + new Vector2(i * 6f, -8f);
                batch.DrawLine(root, fork, antler, 1.8f);
                batch.DrawLine(fork, fork + new Vector2(i * 5f, -5f), antler, 1.5f);
                batch.DrawLine(fork, fork + new Vector2(-i * 1f, -7f), antler, 1.5f);
            }
        }
    }

    private static void RiderLegs(GeometryBatch batch, Vector2 footPos)
    {
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 knee = footPos + new Vector2(i * 10.5f, -17f);
            batch.DrawLine(footPos + new Vector2(i * 4f, -23f), knee, s_trouser, 4f);
            batch.DrawLine(knee, knee + new Vector2(i * 0.5f, 8f), s_trouser, 3.4f);
            batch.FillCircle(knee + new Vector2(i * 0.5f, 9f), 2.2f, s_rein, 8);
        }
    }

    private static void Oval(GeometryBatch batch, Vector2 centre, float rx, float ry, ColorRgba color)
    {
        Span<Vector2> points = stackalloc Vector2[OvalPoints];
        for (int i = 0; i < OvalPoints; i++)
        {
            float angle = i * MathF.Tau / OvalPoints;
            points[i] = centre + new Vector2(MathF.Cos(angle) * rx, MathF.Sin(angle) * ry);
        }

        batch.FillConvexPolygon(points, color);
        for (int i = 0; i < OvalPoints; i++)
        {
            batch.DrawLine(points[i], points[(i + 1) % OvalPoints], s_outline, 1.1f);
        }
    }
}
