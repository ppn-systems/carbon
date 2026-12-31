// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Desktop.Rendering.World.Festivals;
using Carbon.Desktop.Rendering.World.Fishing.Painters;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// How tall a remote figure is drawn and where its head stands: the one rule that plates, numbers and tests ask.
/// </summary>
internal static class FigureCrown
{
    /// <summary>World units between the top of a figure and what hangs over it.</summary>
    public const float Clearance = 4f;

    // The radius of a figure that was sent none.
    private const float DefaultRadius = 7f;

    /// <summary>
    /// Gets the height the figure is drawn with: its rig's, at its rank and pet scale, and the hat of a festival on it.
    /// </summary>
    public static float Height(in RemoteEntityView remote, IVectorArtLibrary? art, in FigureViews views) =>
        FestivalHat.Top(RigHeight(in remote, art, views.Profile), FestivalHat.WornBy(views.Season, in remote));

    private static float RigHeight(in RemoteEntityView remote, IVectorArtLibrary? art, ICharacterProfile profile)
    {
        if (art is not null)
        {
            if (remote.Kind is EntityKind.Monster or EntityKind.Pet && art.TryGetMonster(remote.ArchetypeId, out CompiledVectorRig? monster))
            {
                return ActorClipResolver.DrawnHeight(monster, in remote);
            }

            if (remote.Kind == EntityKind.Npc && art.TryGetNpc(remote.ArchetypeId, out CompiledVectorRig? villager))
            {
                return villager.WorldHeight;
            }

            if (remote.Kind == EntityKind.Player &&
                CharacterLookResolver.TryResolve(art, profile.Races.Current, remote.Look, out CompiledVectorRig? person, out _) && person is not null)
            {
                return HeroOutline.Height(art, person, remote.EquippedHeadId);
            }
        }

        return MathF.Max(28f, RadiusOf(in remote) * 3.8f);
    }

    /// <summary>Gets the y of a figure's feet in the world.</summary>
    public static float FootY(in RemoteEntityView remote) => remote.Position.Y + RadiusOf(in remote);

    /// <summary>
    /// Gets the point above a figure's head that its health bar, name and title hang from: raised by the saddle when it
    /// rides, and moved with the deck of a boat.
    /// </summary>
    public static Vector2 Over(in RemoteEntityView remote, IVectorArtLibrary? art, in FigureViews views)
    {
        // A dead player lies on the ground, not in the saddle.
        float lift = remote.Kind == EntityKind.Player && (remote.MaxHealth <= 0f || remote.CurrentHealth > 0f) &&
            MountRiding.ArtUnder(art, views.Terrain, views.Inventory, remote.EquippedWeaponId, remote.VisualEffects, remote.Position) is { } mount
                ? RiderSeat.Lift(mount)
                : 0f;
        Vector2 sailing = BoatAboard.Is(views.Terrain, views.Inventory, in remote) && BoatAboard.ArtOf(art, remote.EquippedWeaponId) is { } boat
            ? BoatSeat.Of(boat, DirectionExtensions.FromVector(ActorClipResolver.Facing(in remote), Direction8.South))
            : Vector2.Zero;
        Vector2 crown = new Vector2(remote.Position.X, FootY(in remote) - Height(in remote, art, views) - lift - Clearance) + sailing;
        // ADR-206 D5: the plate of a sleeper hangs over the bed.
        return remote.Rest.InBed ? remote.Rest.Over(crown, views.Terrain.ChunkWorld.TileSize, Clearance) : crown;
    }

    /// <summary>
    /// Where a plate must stay so as not to cover the fish an angler holds up, jumping or not; no limit without one
    /// (ADR-153 D10).
    /// </summary>
    public static float AboveCatch(in FigureViews views, IVectorArtLibrary? art, in RemoteEntityView remote, bool reduceMotion)
    {
        if (remote.Cast.Cast != SeenCast.Landed)
        {
            return float.PositiveInfinity;
        }

        ActorFooting footing = ActorFooting.Remote(views, in remote, art);
        return SeenAngler.HoldsUpCatch(views.Inventory, in remote, in footing, reduceMotion)
            ? remote.Position.Y - footing.Jump - FishingCatchPainter.HeldTop(remote.Cast.Size) - Clearance
            : float.PositiveInfinity;
    }

    private static float RadiusOf(in RemoteEntityView remote) => remote.Radius > 0f ? remote.Radius : DefaultRadius;
}
