// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud;

/// <summary>Draws a frame of the HUD, layer over layer, in the one order they stand in.</summary>
public sealed class HudFramePainter
{
    private readonly HudSurface _surface;
    private readonly HudElements _elements;
    private readonly HudInput _input;
    private readonly TownFlight _flight;
    private readonly HudFrameStepper _stepper;
    private readonly ModalLayerRenderer _modalLayer;
    private readonly DamageVignetteWidget _vignette = new();
    private readonly PausedNoticeWidget _paused = new();

    internal HudFramePainter(HudSurface surface, HudElements elements, HudInput input, TownFlight flight, HudFrameStepper stepper)
    {
        _surface = surface;
        _elements = elements;
        _input = input;
        _flight = flight;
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
        HudBackdrop? backdrop = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        HudUiState state = _surface.State;
        if (!state.IsVisible || !world.IsReady || windowWidth <= 0 || windowHeight <= 0)
        {
            return;
        }

        HudBackdrop behind = backdrop ?? HudBackdrop.Noon;
        HudResourceSet resources = _surface.Resources;
        HudComposition composition = _elements.Composition;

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
        resources.GeometryBatch.Begin(screenProj);
        _vignette.DrawGeometry(
            resources.GeometryBatch, world, viewportWidth, viewportHeight, _stepper.AnimTime, _surface.LowHealth.Alpha);
        resources.GeometryBatch.End();

        HudWindowFrame windowFrame = new(
            world, _surface.Art, spriteBatch, resources.GeometryBatch, resources.UiSkin, hudFonts, screenProj, screenProj,
            viewportWidth, viewportHeight, _input.WindowPointer(mouseScreenPos), _stepper.AnimTime, TransitionAlpha: 1f,
            _surface.QualityInUse, _surface.Settings.Display.ReduceMotion);
        HudFrame frame = new(world, hudFonts, resources.GeometryBatch, resources.UiSkin, _surface.Art, _stepper.AnimTime, viewportWidth, viewportHeight, bgMouse, behind.Feedback, PlayerCanvasPos: playerCanvasPos, NightDepth: behind.NightDepth, CameraZoom: behind.CameraZoom);
        if (!state.Windows.IsCovering)
        {
            // Hide the main HUD overlay whenever a modal is open (or still animating out) so the workspace fills the screen without clutter.
            this.DrawElements(composition.MainHud, spriteBatch, screenProj, in frame);
            if (_elements.ChatWidget.HasOverlay && !state.IsBuildPaletteShown)
            {
                _elements.ChatWidget.DrawMenuOverlay(spriteBatch, resources.GeometryBatch, resources.UiSkin, hudFont, in screenProj, viewportWidth, viewportHeight, hudFonts.Caption);
            }

            // The pointer is a background one, so a card never opens under the chat's menu.
            _elements.Hotbar.DrawCard(windowFrame with { Mouse = bgMouse });
        }

        // Pass 2 & 3: Active Modal Window & Floating Tooltip/Drag Layer.
        _modalLayer.Render(in windowFrame);

        // The death screen covers everything else while the player is dead (ADR-031). A rift's wait gives way to an open
        // window instead: the window stays on top and takes the clicks.
        bool covered = state.Windows.IsCovering;
        HeroDown down = HeroDown.Of(state.DeathPreview, world);
        if (down.Death is not null || (down.RiftWait > 0 && !covered))
        {
            HudFrame deathFrame = frame with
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

        if (_elements.Connection.IsShown)
        {
            this.DrawElements(composition.ConnectionBanner, spriteBatch, screenProj, in frame);
        }

        if (_elements.ModSync.IsShown)
        {
            this.DrawElements(composition.ModAssetSyncBanner, spriteBatch, screenProj, in frame);
        }

        if ((state.IsWorldHeld || state.PausedPreview) && this.PausedPlace(viewportWidth, viewportHeight) is { } place)
        {
            _paused.Draw(spriteBatch, resources, hudFont, screenProj, place);
        }

        if (_flight.Remaining > 0f)
        {
            FlightRequest flight = new(resources.Device, _surface.Art, world, spriteBatch, resources.UiSkin, hudFont, screenProj, (windowWidth, windowHeight), (viewportWidth, viewportHeight))
            {
                Time = _stepper.AnimTime,
                Hour = world.Sky.TimeHour ?? behind.TimeOfDayHour,
                Night = behind.NightFactor,
                Rain = behind.RainIntensity,
                Settings = new FlightSettings(_surface.Settings.Display.ReduceMotion, _surface.Settings.Display.ReduceFlashes, _surface.QualityInUse == GraphicsQuality.Low),
            };
            _flight.Draw(in flight, frameDt);
        }
    }

    // Above the pause menu, when its page leaves room; over an open play window at the very top; else high above the hero.
    private Vector2? PausedPlace(int viewportWidth, int viewportHeight)
    {
        HudUiState state = _surface.State;
        float top = state.Windows.HasOpen ? PausedNoticeWidget.TopMargin : MathF.Floor(viewportHeight * 0.2f);
        if (state.Windows.Current is SettingsWindow menu)
        {
            top = menu.PanelTop(viewportWidth, viewportHeight) - PausedNoticeWidget.Height - PausedNoticeWidget.Gap;
        }

        return top < 0f ? null : new Vector2(viewportWidth * 0.5f, top);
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
    /// dispatcher, so whatever a <see cref="HudComposition"/> list names is exactly what reaches the screen.
    /// </summary>
    private void DrawElements(ReadOnlySpan<HudElementView> elements, SpriteBatch spriteBatch, Matrix4x4 screenProj, in HudFrame frame)
    {
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        HudElementPasses.DrawSkins(elements, spriteBatch, in frame);
        spriteBatch.End();

        _surface.Resources.GeometryBatch.Begin(screenProj);
        HudElementPasses.DrawGeometries(elements, in frame);
        _surface.Resources.GeometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        HudElementPasses.DrawTexts(elements, spriteBatch, in frame);
        spriteBatch.End();
    }
}
