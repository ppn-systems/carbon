// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>What no plate may cover in one frame.</summary>
internal static class PlateClearance
{
    // The head of the target in world units, from the top of its art down, and half its width.
    private const float TargetHeadHeight = 16f;
    private const float TargetHeadHalfWidth = 11f;

    /// <summary>Gets the box on screen of the head under <paramref name="crown"/>, the point over a figure.</summary>
    public static RectangleF HeadUnder(in OverlayFrame frame, Vector2 crown) => frame.OnScreen(new RectangleF(
        crown.X - TargetHeadHalfWidth, crown.Y + FigureCrown.Clearance, TargetHeadHalfWidth * 2f, TargetHeadHeight));

    /// <summary>
    /// Gets where the foot of a plate over <paramref name="head"/> stands: <paramref name="bottom"/>, or higher where the
    /// air a plate keeps (<see cref="PlateRoom.Air"/>) would otherwise make its own place count as taken.
    /// </summary>
    public static float Above(float bottom, in RectangleF head, OverlayScale scale) =>
        head.Width > 0f ? MathF.Min(bottom, MathF.Floor(head.Y) - scale.Round(PlateRoom.Air)) : bottom;

    /// <summary>
    /// Gets what is kept clear: the hero, the badge over them, the head of the target and the sail of the hero's boat.
    /// </summary>
    public static OverlayReserve Of(in OverlayFrame frame, in RectangleF targetHead, in FigureViews views, in HeroViews own)
    {
        OverlayReserve reserve = default;
        bool alive = own.Combat.LocalPlayerHealth > 0f;
        if (alive)
        {
            reserve.Add(frame.OnScreen(HeroOutline.LocalBox(views, own, frame.Art)));
        }

        if (frame.CatchPlate.Width > 0f)
        {
            reserve.Add(frame.OnScreen(frame.CatchPlate));
        }

        reserve.Add(in targetHead);
        if (alive && BoatAboard.IsLocal(views, own))
        {
            reserve.Add(Sail(in frame, HeroOutline.HeldItemId(views.Inventory), own.Combat.Pose.Facing, views.Terrain.LocalPlayerInterpolatedPosition));
        }

        return reserve;
    }

    /// <summary>Gets the sail beside a sailor on screen; empty without one.</summary>
    public static RectangleF Sail(in OverlayFrame frame, uint heldItemId, Vector2 facing, Vector2 position)
    {
        if (BoatAboard.ArtOf(frame.Art, heldItemId) is not { } boat)
        {
            return default;
        }

        RectangleF sail = SailOutline.World(boat, position, DirectionExtensions.FromVector(facing, Direction8.South));
        return sail.Width > 0f ? frame.OnScreen(sail) : default;
    }
}
