// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Status.Targeting;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building.Beds;
using Carbon.Maps.Days;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>
/// Says which hint a bed shows (ADR-206 D1), by the rule of reach the server asks (<see cref="BedSearch"/>). The server
/// alone decides what the rest key does. Allocation-free per frame.
/// </summary>
/// <param name="world">World read model.</param>
internal sealed class RestPromptBuilder(IWorldReadModel world)
{
    private readonly IWorldReadModel _world = world ?? throw new ArgumentNullException(nameof(world));

    /// <summary>Gets the hint of this frame, or <see langword="null"/> when no bed has anything to say.</summary>
    /// <param name="worldToScreen">From world units to window pixels.</param>
    /// <param name="art">The art the hero is drawn with.</param>
    /// <param name="heroPlate">The box of the hero's own name plate on screen.</param>
    public RestPrompt? Build(Func<Vector2, Vector2> worldToScreen, IVectorArtLibrary? art, RectangleF heroPlate = default)
    {
        ArgumentNullException.ThrowIfNull(worldToScreen);
        if (!this.TryOffer(art, out RestOffer offer, out BedPlace bed))
        {
            return null;
        }

        float tile = _world.ChunkWorld.TileSize;
        RectangleF box = new(bed.AnchorX * tile, bed.AnchorY * tile, bed.Width * tile, bed.Height * tile);
        InteractionPrompt stand = new(InteractionKind.None, OnScreen(worldToScreen, box), OnScreen(worldToScreen, HeroOutline.LocalBox(_world, art)))
        {
            HeroPlate = heroPlate,
        };
        return new RestPrompt(offer, stand);
    }

    /// <summary>Gets what there is to say, and of which bed.</summary>
    public bool TryOffer(IVectorArtLibrary? art, out RestOffer offer, out BedPlace bed)
    {
        offer = default;
        bed = default;
        if (!_world.IsReady || _world.Death.View is not null || _world.Death.IsLookingOn || _world.Travel.Journey.Preparing)
        {
            return false;
        }

        if (!RestRule.Allows(this.Circumstances(art)))
        {
            return false;
        }

        RestPicture rest = _world.Needs.RestPicture;
        if (rest.Mode is RestMode.Sleeping or RestMode.SleepingComfortable && rest.InBed)
        {
            (offer, bed) = (RestOffer.GetUp, rest.Bed);
            return true;
        }

        // One who sits would be stood up by the key, which no bed has anything to say about.
        if (rest.Mode != RestMode.None || _world.Needs.RestMode != RestMode.None)
        {
            return false;
        }

        BedChoice choice = BedSearch.Find(
            _world.ChunkWorld.Buildings,
            _world.ChunkWorld.Records,
            _world.LocalPlayerInterpolatedPosition,
            _world.ChunkWorld.TileSize,
            _world.Foods.Needs.BedReachTiles,
            new SeenSleepers(_world));
        (offer, bed) = (choice.Kind == BedChoiceKind.Free ? RestOffer.LieDown : RestOffer.Taken, choice.Bed);
        return choice.Kind != BedChoiceKind.None;
    }

    // A world of the tower or a rift is named as its generator is.
    private RestCircumstances Circumstances(IVectorArtLibrary? art)
    {
        bool known = ActorFooting.TryLocal(_world, _world.LocalPlayer, art, false, 0f, out ActorFooting footing);
        return new RestCircumstances(
            _world.WorldId,
            _world.LocalWater.SwimState >= SwimState.Swimming,
            known && footing.Aboard,
            known && footing.IsRiding,
            _world.IsLocalPlayerFlying);
    }

    private static RectangleF OnScreen(Func<Vector2, Vector2> worldToScreen, RectangleF world)
    {
        Vector2 min = worldToScreen(new Vector2(world.X, world.Y));
        Vector2 max = worldToScreen(new Vector2(world.X + world.Width, world.Y + world.Height));
        return new RectangleF(min.X, min.Y, max.X - min.X, max.Y - min.Y);
    }

    // The beds others are seen to lie in.
    private readonly struct SeenSleepers(IWorldTerrainView terrain) : IBedOccupancy
    {
        public bool IsTaken(in BedPlace bed)
        {
            for (int i = 0; i < terrain.RemoteEntities.Count; i++)
            {
                RemoteEntityView other = terrain.RemoteEntities[i];
                if (other.Kind == EntityKind.Player && other.Rest.Mode is RestMode.Sleeping or RestMode.SleepingComfortable && other.Rest.Bed == bed)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
