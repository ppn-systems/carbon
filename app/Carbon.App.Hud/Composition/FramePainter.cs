// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Banners;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Reveal;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Actors;
using Carbon.App.Rendering.World.Flight;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Contracts.Entities.Presence;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Generators;

namespace Carbon.App.Hud.Composition;

/// <summary>Draws a frame of the HUD, layer over layer, in the one order they stand in.</summary>
public sealed class FramePainter
{
    private const int MostActors = 96;

    private readonly HudSurface _surface;
    private readonly ElementCatalog _elements;
    private readonly InputRouting _input;
    private readonly TownFlight _flight;
    private readonly DeepClimb _climb;
    private readonly FrameStepper _stepper;
    private readonly ModalLayerRenderer _modalLayer;
    private readonly DamageVignetteWidget _vignette = new();
    private readonly HudReveal _reveal;

    // Where actors stand on the canvas this frame, for the dark edge to keep off them.
    private readonly RectangleF[] _actors = new RectangleF[MostActors];

    internal FramePainter(
        HudSurface surface, ElementCatalog elements, InputRouting input, TownFlight flight, DeepClimb climb, FrameStepper stepper,
        HudReveal reveal)
    {
        _reveal = reveal;
        _surface = surface;
        _elements = elements;
        _input = input;
        _flight = flight;
        _climb = climb;
        _stepper = stepper;
        _modalLayer = new ModalLayerRenderer(surface.State.Windows);
    }

    /// <summary>
    /// Draws all screen-space widgets and the open window. Step the HUD's model first in the same frame; this only draws
    /// (and moves the flight on after drawing its frame).
    /// </summary>
    public void Render(
        IWorldReadModel world,
        SpriteBatch spriteBatch,
        int windowWidth,
        int windowHeight,
        float frameDt,
        Vector2? mouseWindowPos = null,
        WorldBackdrop? backdrop = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        HudState state = _surface.State;
        if (!state.IsVisible || !world.IsReady || windowWidth <= 0 || windowHeight <= 0)
        {
            return;
        }

        WorldBackdrop behind = backdrop ?? WorldBackdrop.Noon;
        HudResources resources = _surface.Resources;
        ElementOrder composition = _elements.Composition;

        // The HUD lays out on the shared UI-scale canvas (docs/art/menu-ui.md rule 21): every widget below works in canvas
        // units, the projection draws them Scale times larger and the mouse is mapped into the canvas here.
        resources.UiScale.Resize(windowWidth, windowHeight);
        int viewportWidth = resources.UiScale.CanvasWidth;
        int viewportHeight = resources.UiScale.CanvasHeight;
        Vector2? mouseScreenPos = mouseWindowPos is { } mouseWindow ? resources.UiScale.ToCanvas(mouseWindow) : null;
        Vector2? playerCanvasPos = behind.PlayerWindowPos is { } playerWin ? resources.UiScale.ToCanvas(playerWin) : null;

        Matrix4x4 screenProj = ScreenProjection.TopLeft(windowWidth / resources.UiScale.Scale, windowHeight / resources.UiScale.Scale);
        resources.UiSkin.PixelScale = resources.UiScale.Scale;
        resources.UiSkin.Requests.SoftShadows = _surface.QualityInUse != GraphicsQuality.Low;
        resources.GeometryBatch.ArtPixelSize = InterfaceArtPixels.For(_surface.Settings.Display, _surface.QualityInUse, windowWidth, windowHeight);
        GameFontSet hudFonts = resources.ActiveHudFontSet;
        BitmapFont hudFont = hudFonts.Ui;
        Vector2? bgMouse = state.Windows.HasOpen ? null : mouseScreenPos;

        _surface.LowHealth.Step(world, _stepper.AnimTime, state.Windows.HasOpen, _surface.Settings.Display);
        UnderworldMood mood = _stepper.Underworld.Mood;
        resources.UiSkin.Mood = mood;
        resources.GeometryBatch.Begin(screenProj);
        if (!mood.IsNeutral)
        {
            int actors = this.PlaceActors(world, viewportWidth, viewportHeight, playerCanvasPos, behind.CameraZoom);
            DreadEdge.Draw(resources.GeometryBatch, in mood, viewportWidth, viewportHeight, _actors.AsSpan(0, actors), _surface.LowHealth.Alpha);
        }

        _vignette.DrawGeometry(
            resources.GeometryBatch, world, viewportWidth, viewportHeight, _stepper.AnimTime, _surface.LowHealth.Alpha);
        resources.GeometryBatch.End();

        WindowFrame windowFrame = new(
            _surface.Art, spriteBatch, resources.GeometryBatch, resources.UiSkin, hudFonts, screenProj, screenProj,
            viewportWidth, viewportHeight, _input.WindowPointer(mouseScreenPos), _stepper.AnimTime, TransitionAlpha: 1f,
            _surface.QualityInUse, _surface.Settings.Display.ReduceMotion);
        ElementFrame frame = new(hudFonts, resources.GeometryBatch, resources.UiSkin, _surface.Art, _stepper.AnimTime, viewportWidth, viewportHeight, bgMouse, behind.Feedback, PlayerCanvasPos: playerCanvasPos, NightDepth: behind.NightDepth, CameraZoom: behind.CameraZoom);
        // A life's end is a moment of its own: the veil, the world and what is said of it, nothing of the HUD (ADR-202).
        HeroDown down = HeroDown.Of(state.DeathPreview, world.Death, world.Rift);
        if (!state.Windows.IsCovering && down.Death is not { IsFinal: true })
        {
            // Hide the main HUD overlay whenever a modal is open (or still animating out) so the workspace fills the screen without clutter.
            this.DrawElements(world.Death.IsLookingOn ? composition.LookingOn : composition.MainHud, spriteBatch, screenProj, in frame);
            if (_elements.ChatWidget.HasOverlay && !state.IsBuildPaletteShown)
            {
                _elements.ChatWidget.DrawMenuOverlay(spriteBatch, resources.GeometryBatch, resources.UiSkin, hudFont, in screenProj, viewportWidth, viewportHeight, hudFonts.Caption);
            }

            // The pointer is a background one, so a card never opens under the chat's menu.
            _elements.Hotbar.DrawCard(windowFrame with { Mouse = bgMouse });
        }

        // Pass 2 & 3: Active Modal Window & Floating Tooltip/Drag Layer.
        _modalLayer.Render(in windowFrame);

        // Over every window, under the death screen and the link's banner.
        if (_reveal.IsOpen)
        {
            _reveal.Draw(windowFrame with { Mouse = mouseScreenPos });
        }

        // The death screen covers everything else while the player is dead (ADR-031). A rift's wait gives way to an open
        // window instead: the window stays on top and takes the clicks.
        bool covered = state.Windows.IsCovering;
        if (down.Death is not null || (down.RiftWait > 0 && !covered))
        {
            ElementFrame deathFrame = frame with
            {
                BackgroundMouse = mouseScreenPos,
                Death = down.Death,
                RespawnWait = down.RiftWait,
                RespawnPending = state.DeathPreview is null && world.Death.IsRespawnPending,
            };
            this.DrawElements(composition.DeathVeil, spriteBatch, screenProj, in deathFrame);
            this.DrawElements(composition.DeathScreen, spriteBatch, screenProj, in deathFrame);
        }

        if (_input.FocusedRect is { } focused)
        {
            this.DrawFocusRing(in focused, in screenProj);
        }

        if (covered || down.IsDown)
        {
            this.DrawElements(composition.CoveredNotices, spriteBatch, screenProj, in frame);
        }

        if (composition.NightVeil[0].IsShown)
        {
            this.DrawElements(composition.NightVeil, spriteBatch, screenProj, in frame);
        }

        if (_elements.Connection.IsShown)
        {
            this.DrawElements(composition.ConnectionBanner, spriteBatch, screenProj, in frame);
        }

        if (_elements.ModSync.IsShown)
        {
            this.DrawElements(composition.ModAssetSyncBanner, spriteBatch, screenProj, in frame);
        }

        if (_flight.Remaining > 0f)
        {
            FlightRequest flight = new(resources.Device, _surface.Art, new FigureViews(world, world, world, world.Season), spriteBatch, resources.UiSkin, hudFont, screenProj, (windowWidth, windowHeight), (viewportWidth, viewportHeight))
            {
                Time = _stepper.AnimTime,
                Hour = world.Sky.TimeHour ?? behind.TimeOfDayHour,
                Night = behind.NightFactor,
                Rain = behind.RainIntensity,
                Settings = new FlightSettings(_surface.Settings.Display.ReduceMotion, _surface.Settings.Display.ReduceFlashes, _surface.QualityInUse == GraphicsQuality.Low),
            };
            _flight.Draw(in flight, frameDt);
        }

        _climb.Draw(resources.GeometryBatch, windowWidth, windowHeight, frameDt, _surface.Settings.Display.ReduceMotion);
    }

    // The hero and every actor in sight, each from its feet up, as the dark edge has to leave them.
    private int PlaceActors(IWorldReadModel world, int viewportWidth, int viewportHeight, Vector2? playerCanvasPos, float cameraZoom)
    {
        Vector2 hero = playerCanvasPos ?? new Vector2(viewportWidth * 0.5f, viewportHeight * 0.5f);
        float scale = cameraZoom / _surface.Resources.UiScale.Scale;
        float tile = WorldGenerationConfig.DefaultTileSize * scale;
        _actors[0] = ActorRect(hero, tile, 0f);
        int count = 1;
        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count && count < _actors.Length; i++)
        {
            Vector2 at = hero + ((remotes[i].Position - world.LocalPlayerInterpolatedPosition) * scale);
            RemoteEntityView remote = remotes[i];
            float drawn = this.DrawnHeight(in remote) * scale;
            RectangleF box = ActorRect(at, tile, drawn);
            if (box.Right > 0f && box.X < viewportWidth && box.Bottom > 0f && box.Y < viewportHeight)
            {
                _actors[count++] = box;
            }
        }

        return count;
    }

    // A monster is drawn by its rig, grown by its rank; 0 for what keeps to a person's room.
    private float DrawnHeight(in RemoteEntityView remote) =>
        remote.Kind == EntityKind.Monster && _surface.Art is { } art && art.TryGetMonster(remote.ArchetypeId, out CompiledVectorRig? rig)
            ? ActorClipResolver.DrawnHeight(rig, in remote)
            : 0f;

    /// <summary>
    /// Gets the room an actor takes about its feet: a person's, or more for a rig <paramref name="drawn"/> high, whose
    /// wings and tail reach a little past its height to either side.
    /// </summary>
    internal static RectangleF ActorRect(Vector2 feet, float tile, float drawn)
    {
        // A low, long beast is wider than a person however little it stands.
        float half = drawn > 0f ? MathF.Max(1.5f * tile, 1.1f * drawn) : tile;
        float above = MathF.Max(2.5f * tile, 1.2f * drawn);
        return new RectangleF(feet.X - half, feet.Y - above, 2f * half, above + (0.5f * tile));
    }

    // Keyboard focus is an ember ring just outside the control, over whichever window holds it.
    private void DrawFocusRing(in RectangleF rect, in Matrix4x4 screenProj)
    {
        const float Thickness = 2f;
        GeometryBatch batch = _surface.Resources.GeometryBatch;
        float x = rect.X - Thickness;
        float y = rect.Y - Thickness;
        float w = rect.Width + (Thickness * 2f);
        float h = rect.Height + (Thickness * 2f);
        batch.Begin(screenProj);
        batch.FillRectangle(new RectangleF(x, y, w, Thickness), UiPalette.Ember);
        batch.FillRectangle(new RectangleF(x, rect.Bottom, w, Thickness), UiPalette.Ember);
        batch.FillRectangle(new RectangleF(x, rect.Y, Thickness, h - (Thickness * 2f)), UiPalette.Ember);
        batch.FillRectangle(new RectangleF(rect.Right, rect.Y, Thickness, h - (Thickness * 2f)), UiPalette.Ember);
        batch.End();
    }

    /// <summary>
    /// Draws <paramref name="elements"/> in three passes (skins, geometry, text). Every list goes through this one
    /// dispatcher, so whatever an <see cref="ElementOrder"/> list names is exactly what reaches the screen.
    /// </summary>
    private void DrawElements(ReadOnlySpan<ElementView> elements, SpriteBatch spriteBatch, Matrix4x4 screenProj, in ElementFrame frame)
    {
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        ElementPasses.DrawSkins(elements, spriteBatch, in frame);
        spriteBatch.End();

        _surface.Resources.GeometryBatch.Begin(screenProj);
        ElementPasses.DrawGeometries(elements, in frame);
        _surface.Resources.GeometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        ElementPasses.DrawTexts(elements, spriteBatch, in frame);
        spriteBatch.End();
    }
}
