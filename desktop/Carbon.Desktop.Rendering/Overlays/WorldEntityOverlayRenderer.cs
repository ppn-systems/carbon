// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Overlays.LootAndFishing;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// Screen-space overhead overlay renderer for monster/NPC/player health plates (with smooth ghost-damage trails
/// and rank badges), compact entity namepills, prop durability meters, and floating combat numbers (SRP).
/// </summary>
internal sealed class WorldEntityOverlayRenderer(LootDropTracker loot, IArtInUse art, CombatFeedbackTracker feedback)
{
    private readonly OverlayLayout _layout = new(new LootLabelLayout(loot));

    /// <summary>Gets what this frame hands to the overlays.</summary>
    public OverlayFrame FrameOf(
        in WorldFrame frame,
        in OverlayText text,
        List<PointLight> lights,
        (HousesInView? Houses, int ActiveBuilding) indoors,
        RectangleF catchPlate) => new()
        {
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
            CatchPlate = catchPlate,
            Feel = frame.Feel,
            Plain = frame.Plain,
        };

    /// <summary>Lays out and draws the shapes of the plates, bars, loot names and numbers.</summary>
    public void DrawGeometry(
        GeometryBatch batch,
        in OverlayFrame frame,
        ReadOnlySpan<DamagedPropOverlayMarker> damagedProps,
        in FigureViews views,
        in HeroViews own,
        in PlateRoll roll)
    {
        PropBarRenderer.DrawGeometry(batch, in frame, damagedProps);
        _layout.Layout(in frame, in views, in own, in roll);
        NameplateRenderer.DrawGeometry(batch, _layout.Plates);
        LootLabelRenderer.DrawGeometry(batch, _layout.Loot, frame.Fonts, views.Inventory);
        if (frame.CombatNumbers)
        {
            NumberStarts.Place(in frame, _layout.Names, in views, in own);
            CombatTextRenderer.DrawGeometry(batch, in frame);
        }
    }

    /// <summary>
    /// Gets the box on screen of the text over an entity, its plate or loot name, as last placed; empty without one.
    /// </summary>
    public RectangleF TextBoxOf(ulong networkId) => _layout.TextBoxOf(networkId);

    /// <summary>Gets the box of the hero's own plate on screen, as last drawn; empty when there is none.</summary>
    public RectangleF HeroPlateBox => _layout.HeroPlateBox;

    /// <summary>Writes the text of what <see cref="DrawGeometry"/> laid out.</summary>
    public void DrawText(SpriteBatch spriteBatch, in OverlayFrame frame, IWorldInventoryView inventory)
    {
        NameplateRenderer.DrawText(spriteBatch, _layout.Plates);
        LootLabelRenderer.DrawText(spriteBatch, _layout.Loot, frame.Fonts, inventory);
        if (frame.CombatNumbers)
        {
            CombatTextRenderer.DrawText(spriteBatch, in frame);
        }
    }
}
