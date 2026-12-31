// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Structures.Lighting;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Progression.Races;

namespace Carbon.Desktop.Menu.Backdrop.Camp;

/// <summary>
/// The living things of the camp: the hero with the player's own look, turned to the fire, and the game's campfire flame.
/// </summary>
internal sealed class CampFigures
{
    private const float FireTile = 32f;

    // Where the flame stands on the logs, on the 32-unit tile of the campfire.
    private const float FootY = 21f;

    // The campfire is the focal point of the picture, so its flame is drawn larger than the world shows it.
    private const float FlameScale = 1.5f;
    // The hero sits on the log: these are in the rig's design units. The hips sink a little, the knees go forward and the
    // shins hang from them to the earth. The arms reach forward so the hands rest on the knees.
    private const float SeatSink = 1f;
    private const float KneeForward = 11f;
    private const float HipRise = 10.4f - SeatSink;
    private const float ShinScale = HipRise / 10.4f;

    private static readonly ColorRgba s_shadow = new(18, 22, 40, 150);
    private static readonly ColorRgba s_thighEdge = new(20, 24, 36, 255);
    private static readonly ColorRgba s_trousers = new(51, 65, 85, 255);
    private static readonly CompiledVectorAnimation s_seated = Seated();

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

        Vector2 feet = new(layout.HeroX, layout.Ground + 3);
        float height = rig.WorldHeight / CampScenery.WorldPerCell;
        float unit = height / rig.DesignHeight;

        // The rig's legs have no knee, so the thighs are drawn here and the rig's legs serve as the shins.
        float hip = MathF.Round(feet.Y - (HipRise * unit));
        float knee = MathF.Round(feet.X - (KneeForward * unit));
        batch.FillRectangle(new RectangleF(knee - 2f, hip - 2f, feet.X - knee + 2f, 5f), s_thighEdge);
        batch.FillRectangle(new RectangleF(knee - 1f, hip - 1f, feet.X - knee + 1f, 3f), s_trousers);
        VectorRigRenderer.DrawEntityRig(
            batch,
            rig,
            feet,
            Direction8.West,
            "idle",
            time,
            isNormalized: false,
            targetHeightOverride: height,
            hitFlash: 0f,
            equippedItem: null,
            action: default,
            swingTimer: 0f,
            palette: palette,
            equipment: default,
            art: art,
            layers: new RigPoseLayers { FromClip = s_seated, FromWeight = 1f });
    }

    /// <summary>Gets the colour of the fire on the hero's side.</summary>
    public static ColorRgba RimLight => new(255, 182, 104, 255);

    /// <summary>Draws the hero's shadow; one unit of <paramref name="batch"/> is one cell.</summary>
    public static void DrawShadow(GeometryBatch batch, SceneLayout layout)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(layout);
        batch.FillRectangle(new RectangleF(layout.HeroX - 11f, layout.Ground + 2, 21f, 2f), s_shadow);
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
    public static void DrawFlame(GeometryBatch batch, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        Vector2 foot = new(FireTile * 0.5f, FootY);
        float cell = FlameLineThickness;
        PixelFlame.Draw(batch, FlameShape.Campfire, foot, cell, PixelFlame.PictureAt(time, 0f, still: false), lean: false, low: false);
        // The menu's camp stands in still air.
        PixelFlame.DrawPlume(batch, foot, cell, time, 0.3f, new WindField(time, 0f).Sheltered);
    }

    // A pose of the game's own bones, held still; the hero's art gets no clip for it.
    private static CompiledVectorAnimation Seated()
    {
        BonePose[] bones = new BonePose[(int)VectorBoneId.Count];
        for (int i = 0; i < bones.Length; i++)
        {
            bones[i] = BonePose.Identity with { Dy = SeatSink };
        }

        bones[(int)VectorBoneId.LegLeft] = BonePose.Identity with { Dx = KneeForward - 1f, Dy = SeatSink, ScaleY = ShinScale };
        bones[(int)VectorBoneId.LegRight] = BonePose.Identity with { Dx = KneeForward - 2f, Dy = SeatSink, ScaleY = ShinScale };
        bones[(int)VectorBoneId.ArmFront] = BonePose.Identity with { Dy = SeatSink, RotRad = -0.75f };
        bones[(int)VectorBoneId.ArmBack] = BonePose.Identity with { Dy = SeatSink, RotRad = -0.55f };
        return new CompiledVectorAnimation(1f, loop: true, [new CompiledKeyframe(0f, bones)]);
    }
}
