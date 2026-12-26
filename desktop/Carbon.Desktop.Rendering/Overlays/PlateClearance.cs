// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>What no plate may cover in one frame.</summary>
internal static class PlateClearance
{
    // How much of the hero, from the hat down, no plate may cover.
    private const float HeadAndChest = 0.66f;

    // The head of the target in world units, from the top of its art down, and half its width.
    private const float TargetHeadHeight = 16f;
    private const float TargetHeadHalfWidth = 11f;

    /// <summary>Gets the box on screen of the head under <paramref name="crown"/>, the point over a figure.</summary>
    public static RectangleF HeadUnder(in OverlayFrame frame, Vector2 crown) => frame.OnScreen(new RectangleF(
        crown.X - TargetHeadHalfWidth, crown.Y + FigureCrown.Clearance, TargetHeadHalfWidth * 2f, TargetHeadHeight));

    /// <summary>
    /// Gets what is kept clear: the hero, the badge over them, the head of the target and the sail of the hero's boat.
    /// </summary>
    public static OverlayReserve Of(in OverlayFrame frame, in RectangleF targetHead)
    {
        OverlayReserve reserve = default;
        IWorldReadModel world = frame.World;
        bool alive = world.LocalPlayerHealth > 0f;
        if (alive)
        {
            RectangleF hero = HeroOutline.LocalBox(world, frame.Art);
            reserve.Add(frame.OnScreen(hero with { Height = hero.Height * HeadAndChest }));
        }

        if (frame.HeroBadge.Width > 0f)
        {
            reserve.Add(frame.OnScreen(frame.HeroBadge));
        }

        reserve.Add(in targetHead);
        if (alive && BoatAboard.IsLocal(world))
        {
            reserve.Add(Sail(in frame, HeroOutline.HeldItemId(world), world.LocalFacingDirection, world.LocalPlayerInterpolatedPosition));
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
