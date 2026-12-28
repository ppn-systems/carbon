// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building.Beds;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Generators;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>
/// Says which hint a bed shows (ADR-206 D1), by the rule of reach the server asks (<see cref="BedSearch"/>). The server
/// alone decides what the rest key does. Allocation-free per frame.
/// </summary>
/// <param name="session">The world session.</param>
internal sealed class RestPromptBuilder(IWorldSession session)
{
    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));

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

        float tile = _session.ChunkWorld.TileSize;
        RectangleF box = new(bed.AnchorX * tile, bed.AnchorY * tile, bed.Width * tile, bed.Height * tile);
        InteractionPrompt stand = new(InteractionKind.None, OnScreen(worldToScreen, box), OnScreen(worldToScreen, HeroOutline.LocalBox(_session, art)))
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
        if (!_session.IsReady || _session.Death.View is not null || _session.Death.IsLookingOn || _session.Travel.Journey.Preparing)
        {
            return false;
        }

        // Nobody rests in the tower or a rift, nor swimming, sailing or riding (ADR-095 D3).
        if (IsFightingGround(_session.WorldId) || this.IsCarried(art))
        {
            return false;
        }

        RestPicture rest = _session.Needs.RestPicture;
        if (rest.Mode is RestMode.Sleeping or RestMode.SleepingComfortable && rest.InBed)
        {
            (offer, bed) = (RestOffer.GetUp, rest.Bed);
            return true;
        }

        // One who sits would be stood up by the key, which no bed has anything to say about.
        if (rest.Mode != RestMode.None || _session.Needs.RestMode != RestMode.None)
        {
            return false;
        }

        BedChoice choice = BedSearch.Find(
            _session.ChunkWorld.Buildings,
            _session.ChunkWorld.Records,
            _session.LocalPlayerInterpolatedPosition,
            _session.ChunkWorld.TileSize,
            _session.Foods.Needs.BedReachTiles,
            new SeenSleepers(_session));
        (offer, bed) = (choice.Kind == BedChoiceKind.Free ? RestOffer.LieDown : RestOffer.Taken, choice.Bed);
        return choice.Kind != BedChoiceKind.None;
    }

    private bool IsCarried(IVectorArtLibrary? art) =>
        _session.IsLocalPlayerFlying
        || _session.LocalWater.SwimState >= SwimState.Swimming
        || (ActorFooting.TryLocal(_session, _session.LocalPlayer, art, false, 0f, out ActorFooting footing) && (footing.Aboard || footing.IsRiding));

    // The warfield is not one of them: the server lets a soldier rest there.
    private static bool IsFightingGround(string worldId) =>
        string.Equals(worldId, WorldGeneratorFactory.TowerKind, StringComparison.Ordinal) ||
        string.Equals(worldId, WorldGeneratorFactory.RiftKind, StringComparison.Ordinal);

    private static RectangleF OnScreen(Func<Vector2, Vector2> worldToScreen, RectangleF world)
    {
        Vector2 min = worldToScreen(new Vector2(world.X, world.Y));
        Vector2 max = worldToScreen(new Vector2(world.X + world.Width, world.Y + world.Height));
        return new RectangleF(min.X, min.Y, max.X - min.X, max.Y - min.Y);
    }

    // The beds others are seen to lie in.
    private readonly struct SeenSleepers(IWorldSession session) : IBedOccupancy
    {
        public bool IsTaken(in BedPlace bed)
        {
            for (int i = 0; i < session.RemoteEntities.Count; i++)
            {
                RemoteEntityView other = session.RemoteEntities[i];
                if (other.Kind == EntityKind.Player && other.Rest.Mode is RestMode.Sleeping or RestMode.SleepingComfortable && other.Rest.Bed == bed)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
