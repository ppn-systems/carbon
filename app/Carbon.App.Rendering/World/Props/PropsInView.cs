// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Common.Mines;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.Rendering.World.Structures;
using Carbon.App.Rendering.World.Underground.Motherlode;
using Carbon.App.VectorArt.Rendering.Props;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Data;

namespace Carbon.App.Rendering.World.Props;

/// <summary>Collects the props of a frame: what stands, falls, is left broken or shows its durability, and what glows.</summary>
internal sealed class PropsInView(IArtInUse art, PropImpactPresenter impacts) : IDepthSource
{
    private const float Margin = 96f;
    private const float BarShownWithin = 256f;

    private readonly List<PropPayload> _standing = new(2048);
    private readonly List<CanopyKey> _canopyKeys = new(1024);
    private readonly List<CanopyPayload> _canopies = new(1024);
    private readonly List<MapProp> _remnants = new(512);
    private readonly List<DamagedPropOverlayMarker> _damaged = new(64);
    private readonly List<PointLight> _lights = new(128);

    public ReadOnlySpan<PropPayload> Standing => CollectionsMarshal.AsSpan(_standing);

    public ReadOnlySpan<CanopyPayload> Canopies => CollectionsMarshal.AsSpan(_canopies);

    public ReadOnlySpan<MapProp> Remnants => CollectionsMarshal.AsSpan(_remnants);

    public ReadOnlySpan<DamagedPropOverlayMarker> Damaged => CollectionsMarshal.AsSpan(_damaged);

    /// <summary>Gets the crowns, north to south.</summary>
    public ReadOnlySpan<CanopyKey> CrownOrder()
    {
        _canopyKeys.Sort();
        return CollectionsMarshal.AsSpan(_canopyKeys);
    }

    /// <summary>Collects the props in view.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="aim">The aimed tile, whose prop shows its durability.</param>
    /// <param name="artPixel">The side of an art pixel a struck prop moves by.</param>
    /// <param name="travel">The journeys whose stages stand among the props.</param>
    public void Collect(in WorldFrame frame, in PlacementPreview aim, float artPixel, ITravelSession travel)
    {
        _standing.Clear();
        _canopyKeys.Clear();
        _canopies.Clear();
        _remnants.Clear();
        _damaged.Clear();
        _lights.Clear();

        foreach (Chunk2D chunk in frame.Chunks.Chunks.Active)
        {
            if (!frame.View.Shows(chunk, frame.TileSize))
            {
                continue;
            }

            for (int i = 0; i < chunk.Props.Count; i++)
            {
                this.Take(in frame, in aim, chunk, i, artPixel, travel);
            }
        }
    }

    /// <summary>Hands over the lights of the props, at the point of the frame where they belong.</summary>
    public void HandLightsTo(List<PointLight> lights) => lights.AddRange(_lights);

    /// <summary>Puts the standing and then the falling props into the depth order.</summary>
    public void AddDepths(DepthOrder order)
    {
        for (int i = 0; i < _standing.Count; i++)
        {
            order.Add(new DepthKey(_standing[i].Prop.GroundFootprintY, DepthKind.Prop, i));
        }

        FallingProps falls = impacts.Falls;
        for (int i = 0; i < falls.Count; i++)
        {
            order.Add(new DepthKey(falls[i].Prop.GroundFootprintY + 0.1f, DepthKind.FallingProp, i));
        }
    }

    private void Take(in WorldFrame frame, in PlacementPreview aim, Chunk2D chunk, int index, float artPixel, ITravelSession travel)
    {
        MapProp prop = chunk.Props[index];
        if (!frame.View.Reaches(prop.WorldPosition, Margin))
        {
            return;
        }

        int tileX = (chunk.ChunkX * Chunk2D.Size) + prop.LocalTileX;
        int tileY = (chunk.ChunkY * Chunk2D.Size) + prop.LocalTileY;
        if (HiddenChambers.Hides(frame.Chunks, tileX, tileY))
        {
            return;
        }

        if (prop.Destructibility.IsDestroyed)
        {
            // Not while what stood there is still standing, or a rock has yet to break.
            if (!impacts.Falls.Hides(tileX, tileY))
            {
                _remnants.Add(prop);
            }

            return;
        }

        // Until the hero's blade arrives, it stands as it did before the blow the server has already counted.
        if (impacts.TryGetUnstruck(tileX, tileY, out MapProp unstruck))
        {
            prop = unstruck;
        }

        bool struck = impacts.TryGetHit(tileX, tileY, out PropHitState hit);
        StruckLook look = StruckPropLook.Of(in prop, struck, in hit, frame.Feel, frame.Plain, artPixel);
        // Only a shrine asks what was prayed at: the list is read under its session's lock.
        bool asleep = prop.Type == MapPropKind.AncientShrine && travel.Shrines.IsSpent(tileX, tileY);
        _standing.Add(new PropPayload(in prop, look.Trunk, look.HitFlash, look.ScaleY, look.Shine, asleep));
        if (prop.Type == MapPropKind.Motherlode)
        {
            // The more of it lies open, the more its ore lights the alcove (ADR-194 D8).
            float open = MotherlodePainter.StagesBroken(in prop);
            _lights.Add(new PointLight(
                prop.WorldPosition + new Vector2(0f, -18f), 150f + (open * 10f), MotherlodePalette.Unpack(prop.ColorSecondary), 0.55f + (open * 0.08f)));
        }
        else if (!asleep &&
            PropLights.TryGet(in prop, art.Library, out Vector2 at, out float radius, out ColorRgba colour, out float intensity))
        {
            _lights.Add(new PointLight(at, radius, colour, intensity));
        }

        if (prop.HasCanopy)
        {
            _canopyKeys.Add(new CanopyKey(prop.WorldPositionY, _canopies.Count));
            _canopies.Add(new CanopyPayload(in prop, look.CrownX));
        }

        bool aimed = aim.HasTile && tileX == aim.TileX && tileY == aim.TileY;
        if (prop.Destructibility.IsDestructible &&
            prop.Destructibility.MaxDurability > 0f &&
            Vector2.DistanceSquared(frame.Hero, prop.WorldPosition) <= BarShownWithin * BarShownWithin &&
            !impacts.Falls.IsHeld(tileX, tileY) &&
            (prop.Destructibility.HealthPercentage < 0.99f || struck || aimed))
        {
            _damaged.Add(new DamagedPropOverlayMarker(
                prop.WorldPosition + new Vector2(0f, prop.Type == MapPropKind.Motherlode ? -76f : prop.Type == MapPropKind.GreatRock ? -58f : prop.Category == PropCategory.Flora && prop.HasCanopy ? -prop.Radius - 22f : -prop.Radius - 10f),
                prop.Destructibility.CurrentDurability,
                prop.Destructibility.MaxDurability,
                prop.Category == PropCategory.Mineral,
                struck ? Math.Clamp(hit.BarTimer / 1.0f, 0f, 1f) : 1f));
        }
    }
}
