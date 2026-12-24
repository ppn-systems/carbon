// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Progression.Races;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>
/// The living things of the camp: the hero with the player's own look, turned to the fire, and the game's campfire flame.
/// </summary>
internal sealed class CampFigures
{
    private const float FireTile = 32f;

    // The campfire is the focal point of the picture, so its flame is drawn larger than the world shows it.
    private const float FlameScale = 1.5f;
    private static readonly ColorRgba s_shadow = new(18, 22, 40, 150);
    private readonly List<PointLight> _lights = new(1);
    private readonly (int Tx, int Ty)[] _fire = [(0, 0)];

    /// <summary>Gets or sets the look the hero is drawn with.</summary>
    public CharacterLook Look { get; set; }

    /// <summary>Gets or sets the races the look is resolved with: the server's, or the shipped ones before a sync.</summary>
    public RaceCatalog? Races { get; set; }

    /// <summary>Draws the hero; one unit of <paramref name="batch"/> is one cell.</summary>
    public void DrawHero(GeometryBatch batch, IVectorArtLibrary art, SceneLayout layout, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(art);
        ArgumentNullException.ThrowIfNull(layout);
        CharacterLook look = this.Look;
        if (!CharacterLookResolver.TryResolve(art, this.Races, in look, out CompiledVectorRig? rig, out CharacterPalette palette) || rig is null)
        {
            return;
        }

        Vector2 feet = new(layout.HeroX, layout.Ground + 1);
        VectorRigRenderer.DrawEntityRig(
            batch,
            rig,
            feet,
            Direction8.West,
            "sit",
            time,
            isNormalized: false,
            targetHeightOverride: rig.WorldHeight / CampScenery.WorldPerCell,
            hitFlash: 0f,
            equippedItem: null,
            action: default,
            swingTimer: 0f,
            palette: palette,
            equipment: default,
            art: art);
    }

    /// <summary>Gets the colour of the fire on the hero's side.</summary>
    public static ColorRgba RimLight => new(255, 182, 104, 255);

    /// <summary>Draws the hero's shadow; one unit of <paramref name="batch"/> is one cell.</summary>
    public static void DrawShadow(GeometryBatch batch, SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(layout);
        batch.FillRectangle(new RectangleF(layout.HeroX - 7f, layout.Ground, 16f, 3f), s_shadow);
    }

    /// <summary>Gets the thinnest line of the flame: one cell, in world units.</summary>
    public static float FlameLineThickness => CampScenery.WorldPerCell / FlameScale;

    /// <summary>Returns where the flame's world units land on the cells of the scene.</summary>
    public static Matrix4x4 FlamePlacement(SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        return Matrix4x4.CreateTranslation(-FireTile * 0.5f, -FireTile * 0.5f, 0f)
            * Matrix4x4.CreateScale(FlameScale / CampScenery.WorldPerCell)
            * Matrix4x4.CreateTranslation(layout.FireX, layout.Ground - 1, 0f);
    }

    /// <summary>Draws the flame in world units; see <see cref="FlamePlacement"/>.</summary>
    public void DrawFlame(GeometryBatch batch, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        _lights.Clear();
        CampfireRenderer.DrawVisibleCampfires(
            batch, _fire, _lights, FireTile, 0f, FireTile, 0f, FireTile, time, collectLights: false, drawGlow: false);
    }
}
