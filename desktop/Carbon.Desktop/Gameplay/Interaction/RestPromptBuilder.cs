// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Status.Targeting;
using Carbon.Desktop.Rendering.Common;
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
/// <param name="terrain">The ground the beds stand on.</param>
/// <param name="combat">The hero's health, needs and pose.</param>
/// <param name="inventory">What the hero holds.</param>
/// <param name="economy">Journeys and rifts.</param>
/// <param name="profile">The hero's look.</param>
/// <param name="season">The festival the hero is dressed for.</param>
internal sealed class RestPromptBuilder(
    IWorldTerrainView terrain, IWorldCombatView combat, IWorldInventoryView inventory, IWorldEconomyView economy, ICharacterProfile profile, ISeasonSession season)
{
    private readonly IWorldTerrainView _terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
    private readonly IWorldCombatView _combat = combat ?? throw new ArgumentNullException(nameof(combat));
    private readonly IWorldInventoryView _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
    private readonly IWorldEconomyView _economy = economy ?? throw new ArgumentNullException(nameof(economy));
    private readonly ICharacterProfile _profile = profile ?? throw new ArgumentNullException(nameof(profile));
    private readonly ISeasonSession _season = season ?? throw new ArgumentNullException(nameof(season));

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

        float tile = _terrain.ChunkWorld.TileSize;
        RectangleF box = new(bed.AnchorX * tile, bed.AnchorY * tile, bed.Width * tile, bed.Height * tile);
        InteractionPrompt stand = new(InteractionKind.None, OnScreen(worldToScreen, box), OnScreen(worldToScreen, HeroOutline.LocalBox(this.Figure(), this.Own(), art)))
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
        if (!_terrain.IsReady || _combat.Death.View is not null || _combat.Death.IsLookingOn || _economy.Travel.Journey.Preparing)
        {
            return false;
        }

        if (!RestRule.Allows(this.Circumstances(art)))
        {
            return false;
        }

        RestPicture rest = _combat.Needs.RestPicture;
        if (rest.Mode is RestMode.Sleeping or RestMode.SleepingComfortable && rest.InBed)
        {
            (offer, bed) = (RestOffer.GetUp, rest.Bed);
            return true;
        }

        // One who sits would be stood up by the key, which no bed has anything to say about.
        if (rest.Mode != RestMode.None || _combat.Needs.RestMode != RestMode.None)
        {
            return false;
        }

        BedChoice choice = BedSearch.Find(
            _terrain.ChunkWorld.Buildings,
            _terrain.ChunkWorld.Records,
            _terrain.LocalPlayerInterpolatedPosition,
            _terrain.ChunkWorld.TileSize,
            _inventory.Foods.Needs.BedReachTiles,
            new SeenSleepers(_terrain));
        (offer, bed) = (choice.Kind == BedChoiceKind.Free ? RestOffer.LieDown : RestOffer.Taken, choice.Bed);
        return choice.Kind != BedChoiceKind.None;
    }

    private FigureViews Figure() => new(_terrain, _inventory, _profile, _season);

    private HeroViews Own() => new(_combat, _economy.Rift);

    // A world of the tower or a rift is named as its generator is.
    private RestCircumstances Circumstances(IVectorArtLibrary? art)
    {
        bool known = ActorFooting.TryLocal(this.Figure(), this.Own(), _combat.LocalPlayer, art, false, 0f, out ActorFooting footing);
        return new RestCircumstances(
            _terrain.WorldId,
            _terrain.LocalWater.SwimState >= SwimState.Swimming,
            known && footing.Aboard,
            known && footing.IsRiding,
            _combat.IsLocalPlayerFlying);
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
