// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Characters.Armor;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// How high and how wide a character is drawn: from the feet to the highest point of what they wear. Everything that has
/// to stay clear of a person asks this one rule.
/// </summary>
internal static class HeroOutline
{
    /// <summary>World units from a character's position down to their feet.</summary>
    public const float FootOffset = 7f;

    /// <summary>Half the width of a person's body with arms and cape, in world units.</summary>
    public const float HalfWidth = 11f;

    /// <summary>The height a person is taken to be where their own art is not asked.</summary>
    public const float PersonHeight = 45f;

    // The height of a character whose art is missing.
    private const float FallbackHeight = 36f;

    /// <summary>
    /// Gets how far above its feet a rig with <paramref name="headId"/> worn is drawn: its own height, or the top of the
    /// hat when that stands higher.
    /// </summary>
    public static float Height(IVectorArtLibrary? art, CompiledVectorRig? rig, ushort headId)
    {
        if (rig is null)
        {
            return FallbackHeight;
        }

        float lowest = 0f;
        ArmourStyle style = ArmorFinish.StyleOf(headId, art);
        if (headId != 0 && style != ArmourStyle.None)
        {
            foreach (RigPart part in HeadArmorModels.Of(style, RigView.Front))
            {
                foreach (Vector2 point in part.Points)
                {
                    lowest = MathF.Min(lowest, point.Y);
                }
            }
        }

        return MathF.Max(rig.WorldHeight, -lowest * rig.WorldHeight / rig.DesignHeight);
    }

    /// <summary>Gets the height the own character is drawn with, saddle included.</summary>
    public static float LocalHeight(IWorldReadModel world, IVectorArtLibrary? art)
    {
        ArgumentNullException.ThrowIfNull(world);
        CompiledVectorRig? rig = null;
        if (art is not null)
        {
            _ = CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out rig, out _);
        }

        float height = Height(art, rig, WornLoadout.Of(world, 0, 0, 0).HeadId);
        if (MountRiding.ArtUnder(art, world, world, HeldItemId(world), WorldActorRenderer.ResolveLocalStatusVisuals(world).VisualEffects, world.LocalPlayerInterpolatedPosition) is { } mount)
        {
            height += RiderSeat.Lift(mount);
        }

        return height;
    }

    /// <summary>Gets the point the own character's feet are drawn at: on a boat, the deck.</summary>
    public static Vector2 LocalFeet(IWorldReadModel world, IVectorArtLibrary? art)
    {
        ArgumentNullException.ThrowIfNull(world);
        // ADR-206 D5: what goes with a figure follows it into the bed.
        Vector2 at = world.Needs.RestPicture.InBed ? world.Needs.RestPicture.Anchor(world.ChunkWorld.TileSize) : world.LocalPlayerInterpolatedPosition;
        Vector2 feet = at + new Vector2(0f, FootOffset);
        if (BoatAboard.IsLocal(world) && BoatAboard.ArtOf(art, HeldItemId(world)) is { } boat)
        {
            feet += BoatSeat.Of(boat, DirectionExtensions.FromVector(world.Pose.Facing, Direction8.South));
        }

        return feet;
    }

    /// <summary>Gets the box of the own character in world units, from the feet to the hat; in a bed, the bed.</summary>
    public static RectangleF LocalBox(IWorldReadModel world, IVectorArtLibrary? art)
    {
        ArgumentNullException.ThrowIfNull(world);
        RestPicture rest = world.Needs.RestPicture;
        if (rest.InBed)
        {
            float tile = world.ChunkWorld.TileSize;
            return new RectangleF(rest.Bed.AnchorX * tile, rest.Bed.AnchorY * tile, rest.Bed.Width * tile, rest.Bed.Height * tile);
        }

        Vector2 feet = LocalFeet(world, art);
        float height = LocalHeight(world, art);
        return new RectangleF(feet.X - HalfWidth, feet.Y - height, HalfWidth * 2f, height);
    }

    /// <summary>Gets the box of a person at <paramref name="position"/>, from the feet up to <paramref name="height"/>.</summary>
    public static RectangleF BoxAt(Vector2 position, float height) =>
        new(position.X - HalfWidth, position.Y + FootOffset - height, HalfWidth * 2f, height);

    internal static uint HeldItemId(IWorldReadModel world) =>
        world.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount ? world.GetInventorySlot(world.SelectedHotbarSlot).ItemId : 0U;
}
