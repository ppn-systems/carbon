// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.States;
using Carbon.Progression.Races;
using Silk.NET.OpenGL;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// The hero as the two style pages draw it: cells across the page, figures at three times their world size and, on each page's
/// last row, one screen pixel per art pixel, as the world draws it.
/// </summary>
internal sealed class HeroFigures
{
    private const float Zoom = 3f;

    // World units of one art pixel at 900p (ADR-051: pixel scale 3 over camera zoom 1.95).
    public const float ArtPixel = 1.54f;

    private static readonly BlendState s_silhouette = new(
        BlendingFactor.Zero,
        BlendingFactor.OneMinusSrcAlpha,
        BlendingFactor.Zero,
        BlendingFactor.One);

    public static readonly Direction8[] Facings = [Direction8.South, Direction8.East, Direction8.North];

    private readonly SheetSurface _surface;
    private readonly RaceCatalog _races;
    private readonly RaceDefinition _race;

    public HeroFigures(SheetSurface surface)
    {
        _surface = surface;
        // Offline capture tool: no server, so the build-time races.json (the server sends the same document).
        _races = RaceCatalog.LoadShippedDefaults();
        _race = _races.Races[0];
    }

    public int Bodies => _race.Bodies.Count;

    /// <summary>Clears the page; every figure after this keeps its art pixel.</summary>
    public void BeginPage()
    {
        _surface.Clear(SheetColours.Page);
        _surface.Geometry.MinLineThickness = ArtPixel;
    }

    /// <summary>Begins a batch of figures at their large size.</summary>
    public void BeginLarge() => _surface.Geometry.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * _surface.Screen);

    /// <summary>Begins a batch in which whatever is drawn leaves only black where it covers.</summary>
    public void BeginSilhouettes() => _surface.Geometry.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * _surface.Screen, s_silhouette);

    /// <summary>Begins a batch at one screen pixel per art pixel.</summary>
    public void BeginSmall() =>
        _surface.Geometry.Begin(Matrix4x4.CreateScale(1f / ArtPixel, 1f / ArtPixel, 1f) * _surface.Screen);

    /// <summary>Saves the page under its title.</summary>
    public void EndPage(string title, string file)
    {
        _surface.Geometry.MinLineThickness = 0f;
        _surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: _surface.Screen);
        _surface.Label(title, new Vector2(16f, 10f), SheetColours.Gold, 1.0f);
        _surface.Sprites.End();
        _surface.Save(file);
    }

    // Screen pixels to world units of the zoomed batch.
    public static Vector2 Foot(int column, int columns, float top, float height)
    {
        float width = 1280f / columns;
        return new Vector2((column + 0.5f) * width, top + (height * 0.9f)) / Zoom;
    }

    /// <summary>Draws the back of a cell and returns where the figure in it stands.</summary>
    public Vector2 Cell(int column, int columns, float top, float height, bool light = false)
    {
        float width = 1280f / columns;
        ColorRgba back = light ? new ColorRgba(203, 213, 225, 255) : new ColorRgba(74, 96, 72, 255);
        _surface.Geometry.FillRectangle(new RectangleF(((column * width) + 2f) / Zoom, (top + 2f) / Zoom, (width - 4f) / Zoom, (height - 4f) / Zoom),
            back);
        return Foot(column, columns, top, height);
    }

    public CharacterLook Look(int body, int hairStyle, int hairColor) =>
        new(_race.Id, _race.Bodies[body].Id, [(byte)hairStyle, (byte)hairColor, 0, 0]);

    public void Draw(CharacterLook look, Vector2 foot, Direction8 dir, VisualEquipmentLoadout equipment, HeroPose? pose = null)
    {
        if (!CharacterLookResolver.TryResolve(_surface.Art, _races, look, out CompiledVectorRig? rig, out CharacterPalette palette) || rig is null)
        {
            return;
        }

        HeroPose shown = pose ?? HeroPose.Idle;
        VectorRigRenderer.DrawEntityRig(
            _surface.Geometry,
            rig,
            foot,
            dir,
            shown.Clip,
            shown.Time,
            isNormalized: shown.Clip == "downed",
            palette: palette,
            equipment: equipment,
            art: _surface.Art,
            overlayTime: shown.Time,
            layers: new RigPoseLayers { Hurt = new PoseGesture(rig.Build!.Gestures.HurtFront, 0f, shown.Hurt), HitRemaining = shown.Hurt > 0f ? 0.1f : 0f });
    }
}

