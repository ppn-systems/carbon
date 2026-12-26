// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Building;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// Screen-space overhead overlay renderer for monster/NPC/player health plates (with smooth ghost-damage trails
/// and rank badges), compact entity namepills, prop durability meters, and floating combat numbers (SRP).
/// </summary>
internal sealed class WorldEntityOverlayRenderer(LootDropTracker loot, LoadedArt art, CombatFeedbackTracker feedback)
{
    private readonly NameplateRenderer _plates = new();
    private readonly LootLabelRenderer _lootLabels = new(loot);
    /// <summary>Lays out and draws the shapes of the plates, bars, loot names and numbers.</summary>
    /// <param name="batch">The screen batch.</param>
    /// <param name="frame">The frame.</param>
    /// <param name="text">The fonts and what the player shows.</param>
    /// <param name="damagedProps">The props that show their durability.</param>
    /// <param name="lights">The lights of the frame, which a plate is bright by.</param>
    /// <param name="indoors">The houses whose yard is masked and the one the hero is in, if any.</param>
    /// <param name="heroBadge">The box no plate may be laid over.</param>
    public void DrawGeometry(
        GeometryBatch batch,
        in WorldFrame frame,
        in OverlayText text,
        ReadOnlySpan<DamagedPropOverlayMarker> damagedProps,
        ReadOnlySpan<PointLight> lights,
        (HousesInView? Houses, int ActiveBuilding) indoors,
        RectangleF heroBadge)
    {
        BitmapFont font = text.Fonts!.Ui;
        CameraRig2D cameraRig = frame.Camera;
        BuildingGrid buildings = frame.Chunks.Buildings;
        PropBarRenderer.DrawGeometry(batch, cameraRig, damagedProps, frame.Width, frame.Height, buildings, indoors.Houses, indoors.ActiveBuilding);
        _plates.Placed.Layout(
            frame.World, art.Library, feedback, cameraRig, font, text.Fonts, frame.Width, frame.Height, frame.Time, frame.Light.Darkness, lights,
            text.RealmTitles, buildings, indoors.Houses, indoors.ActiveBuilding, heroBadge, frame.Feel.ReduceMotion);
        _plates.DrawGeometry(batch, frame.Time, frame.Feel.ReduceFlashes);
        _lootLabels.Layout(font, text.Fonts, cameraRig, frame.World, buildings, indoors.Houses, indoors.ActiveBuilding, frame.Time, frame.Feel.ReduceMotion, frame.Plain);
        _lootLabels.DrawGeometry(batch, font, text.Fonts, frame.World);
        if (text.CombatNumbers)
        {
            CombatTextRenderer.DrawGeometry(batch, feedback.Texts, cameraRig, frame.Feel, frame.Plain);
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
    public void DrawText(SpriteBatch spriteBatch, in WorldFrame frame, in OverlayText text)
    {
        BitmapFont font = text.Fonts!.Ui;
        _plates.DrawText(spriteBatch);
        _lootLabels.DrawText(spriteBatch, font, text.Fonts, frame.World);
        if (text.CombatNumbers)
        {
            CombatTextRenderer.DrawText(spriteBatch, text.Fonts.Numeric ?? font, feedback.Texts, frame.Camera, frame.Feel);
        }
    }
}
