// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Definitions;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// Draws the hull under a sailing character, its wake, and the sail of the faster boat (ADR-094). The character is on
/// board when the item they hold is a boat and the water under them floats it, which the client knows for itself and,
/// from the synced held item, for everyone else.
/// </summary>
public static class BoatRenderer
{
    /// <summary>Height the deck lifts its sailor above the waterline.</summary>
    public const float DeckLift = 4f;

    private const string SailBoatCode = "sail_boat";
    private const int HullPoints = 7;

    /// <summary>What to draw under a character; the default is nothing, on foot.</summary>
    /// <param name="IsAboard">Whether the character is on board.</param>
    /// <param name="HasSail">Whether the boat carries a sail.</param>
    public readonly record struct Hull(bool IsAboard, bool HasSail);

    /// <summary>Resolves the boat under a character holding <paramref name="heldItem"/> at a position.</summary>
    /// <param name="world">Terrain.</param>
    /// <param name="heldItem">Definition of the held item; <see langword="null"/> with empty hands.</param>
    /// <param name="position">Character position.</param>
    public static Hull Resolve(ChunkWorld2D world, ItemArchetype? heldItem, Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(world);
        return heldItem is { BoatSpeed: > 0f } && world.FloatsHull(position) ? new Hull(IsAboard: true, heldItem.Code == SailBoatCode) : default;
    }

    /// <summary>
    /// Resolves the boat under another entity: only a living player sails one, told by the item they hold.
    /// </summary>
    /// <param name="world">Terrain and item definitions.</param>
    /// <param name="remote">The entity.</param>
    public static Hull Resolve(IWorldReadModel world, in RemoteEntityView remote)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (remote.Kind != EntityKind.Player || (remote.MaxHealth > 0f && remote.CurrentHealth <= 0f) || remote.EquippedWeaponId == 0)
        {
            return default;
        }

        _ = world.Items.Rules.Items.TryGet(remote.EquippedWeaponId, out ItemArchetype? held);
        return Resolve(world.ChunkWorld, held, remote.Position);
    }

    /// <summary>Draws the wake and the hull; call before the character.</summary>
    public static void DrawBehind(GeometryBatch batch, Vector2 footPos, in Hull hull, Vector2 facing, Vector2 velocity, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!hull.IsAboard)
        {
            return;
        }

        Vector2 forward = facing.LengthSquared() > 1e-4f ? Vector2.Normalize(facing) : Vector2.UnitY;
        Vector2 side = new(-forward.Y, forward.X);
        float length = hull.HasSail ? 25f : 20f;
        float beam = hull.HasSail ? 12f : 10f;
        Vector2 centre = footPos + new Vector2(0f, MathF.Sin(time * 2.4f) * 0.8f);

        if (velocity.LengthSquared() > 100f)
        {
            Vector2 stern = centre - (Project(forward) * length * 0.8f);
            for (int i = 0; i < 4; i++)
            {
                float t = ((time * 1.6f) + (i * 0.25f)) % 1f;
                Vector2 back = stern - (Project(forward) * (t * 34f));
                Vector2 spread = Project(side) * (4f + (t * 16f));
                ColorRgba foam = new(226, 242, 255, (byte)(190f * (1f - t)));
                batch.DrawLine(back + spread, back + spread - (Project(forward) * 8f), foam, 1.8f);
                batch.DrawLine(back - spread, back - spread - (Project(forward) * 8f), foam, 1.8f);
            }
        }

        Span<Vector2> outline = stackalloc Vector2[HullPoints];
        Outline(outline, centre + new Vector2(0f, 3f), forward, side, length, beam);
        batch.FillConvexPolygon(outline, new ColorRgba(76, 47, 26, 255));
        Outline(outline, centre, forward, side, length, beam);
        batch.FillConvexPolygon(outline, new ColorRgba(150, 98, 56, 255));
        for (int i = 0; i < HullPoints; i++)
        {
            batch.DrawLine(outline[i], outline[(i + 1) % HullPoints], new ColorRgba(15, 23, 42, 255), 1.4f);
        }

        Outline(outline, centre, forward, side, length * 0.66f, beam * 0.62f);
        batch.FillConvexPolygon(outline, new ColorRgba(188, 132, 80, 255));

        // Sailing away from the camera the sail is behind the sailor, otherwise in front (see DrawFront).
        if (hull.HasSail && forward.Y >= 0f)
        {
            DrawSail(batch, centre, forward, side, length, time);
        }
    }

    /// <summary>Draws what stands in front of the sailor: the sail of a boat heading up the screen.</summary>
    public static void DrawFront(GeometryBatch batch, Vector2 footPos, in Hull hull, Vector2 facing, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!hull.HasSail || facing.LengthSquared() <= 1e-4f || facing.Y >= 0f)
        {
            return;
        }

        Vector2 forward = Vector2.Normalize(facing);
        DrawSail(batch, footPos + new Vector2(0f, MathF.Sin(time * 2.4f) * 0.8f), forward, new Vector2(-forward.Y, forward.X), 25f, time);
    }

    private static void DrawSail(GeometryBatch batch, Vector2 centre, Vector2 forward, Vector2 side, float length, float time)
    {
        Vector2 mast = centre + (Project(forward) * length * 0.45f);
        Vector2 top = mast + new Vector2(0f, -60f);
        float billow = 9f + (MathF.Sin(time * 3f) * 1.5f);
        Vector2 across = Project(side) * 18f;
        if (MathF.Abs(across.X) < 9f)
        {
            across = new Vector2(12f, across.Y); // seen edge-on the sail would vanish
        }

        Vector2 belly = mast + (Project(forward) * billow) + new Vector2(0f, -36f);
        ColorRgba canvas = new(241, 245, 249, 245);
        batch.FillTriangle(top, belly - across, mast + new Vector2(0f, -8f), canvas);
        batch.FillTriangle(top, belly + across, mast + new Vector2(0f, -8f), new ColorRgba(203, 213, 225, 245));
        batch.DrawLine(mast, top, new ColorRgba(92, 58, 32, 255), 2.4f);
        batch.FillTriangle(top, top + new Vector2(9f, 3f), top + new Vector2(0f, 6f), new ColorRgba(220, 38, 38, 255));
    }

    // The ground plane is seen at a tilt: depth on screen is foreshortened.
    private static Vector2 Project(Vector2 direction) => new(direction.X, direction.Y * 0.65f);

    private static void Outline(Span<Vector2> points, Vector2 centre, Vector2 forward, Vector2 side, float length, float beam)
    {
        points[0] = centre + Project(forward * length);
        points[1] = centre + Project((forward * length * 0.45f) + (side * beam));
        points[2] = centre + Project((forward * -length * 0.55f) + (side * beam));
        points[3] = centre + Project((forward * -length * 0.85f) + (side * beam * 0.6f));
        points[4] = centre + Project((forward * -length * 0.85f) - (side * beam * 0.6f));
        points[5] = centre + Project((forward * -length * 0.55f) - (side * beam));
        points[6] = centre + Project((forward * length * 0.45f) - (side * beam));
    }
}
