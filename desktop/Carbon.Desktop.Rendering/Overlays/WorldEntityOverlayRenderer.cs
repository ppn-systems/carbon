// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Desktop.Rendering.World;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// Screen-space overhead overlay renderer for monster/NPC/player health plates (with smooth ghost-damage trails
/// and rank badges), compact entity namepills, prop durability meters, and floating combat numbers (SRP).
/// </summary>
internal sealed class WorldEntityOverlayRenderer(LootDropTracker loot, LoadedArt art, CombatFeedbackTracker feedback)
{
    private readonly NameplateRenderer _plates = new();
    private readonly LootLabelRenderer _lootLabels = new(loot);

    /// <summary>Gets what this frame hands to the overlays.</summary>
    public OverlayFrame FrameOf(
        in WorldFrame frame,
        in OverlayText text,
        List<PointLight> lights,
        (HousesInView? Houses, int ActiveBuilding) indoors,
        RectangleF heroBadge) => new()
        {
            World = frame.World,
            Art = art.Library,
            Feedback = feedback,
            Camera = frame.Camera,
            Fonts = text.Fonts!,
            Numbers = text.Numbers,
            Scale = new OverlayScale(text.UiScale),
            Width = frame.Width,
            Height = frame.Height,
            Time = frame.Time,
            Darkness = frame.Light.Darkness,
            Lights = lights,
            RealmTitles = text.RealmTitles,
            CombatNumbers = text.CombatNumbers,
            Buildings = frame.Chunks.Buildings,
            InteriorHouses = indoors.Houses,
            ActiveBuilding = indoors.ActiveBuilding,
            HeroBadge = heroBadge,
            Feel = frame.Feel,
            Plain = frame.Plain,
        };

    /// <summary>Lays out and draws the shapes of the plates, bars, loot names and numbers.</summary>
    public void DrawGeometry(GeometryBatch batch, in OverlayFrame frame, ReadOnlySpan<DamagedPropOverlayMarker> damagedProps)
    {
        PropBarRenderer.DrawGeometry(batch, in frame, damagedProps);
        _plates.Placed.Layout(in frame);
        _plates.DrawGeometry(batch, frame.Time, frame.Feel.ReduceFlashes);
        _lootLabels.Layout(in frame);
        _lootLabels.DrawGeometry(batch, frame.Fonts, frame.World);
        if (frame.CombatNumbers)
        {
            CombatTextRenderer.DrawGeometry(batch, in frame);
        }
    }

    /// <summary>
    /// Gets the screen y of the top of the text over the entity <paramref name="networkId"/>, plate or loot name, as last
    /// drawn; positive infinity when there is none.
    /// </summary>
    public float TextTopOf(ulong networkId) => MathF.Min(_plates.Placed.TextTopOf(networkId), _lootLabels.TextTopOf(networkId));

    /// <summary>Gets the box of the hero's own plate on screen, as last drawn; empty when there is none.</summary>
    public RectangleF HeroPlateBox => _plates.Placed.HeroPlateBox;

    /// <summary>Writes the text of what <see cref="DrawGeometry"/> laid out.</summary>
    public void DrawText(SpriteBatch spriteBatch, in OverlayFrame frame)
    {
        _plates.DrawText(spriteBatch);
        _lootLabels.DrawText(spriteBatch, frame.Fonts, frame.World);
        if (frame.CombatNumbers)
        {
            CombatTextRenderer.DrawText(spriteBatch, in frame);
        }
    }
}
