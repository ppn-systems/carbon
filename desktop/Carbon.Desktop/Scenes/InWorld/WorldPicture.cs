// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Composition;
using Carbon.Desktop.Rendering.Composition.Passes;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Scenes.Abstractions;

namespace Carbon.Desktop.Scenes.InWorld;

/// <summary>The picture of a frame: the settings into the world renderer, the world, the E prompt and the HUD over it.</summary>
internal sealed class WorldPicture
{
    private readonly IWorldSession _session;
    private readonly AutomationOptions _options;
    private readonly WorldSceneRenderer _world;
    private readonly HudOverlayRenderer _hud;
    private readonly CameraRig2D _rig;
    private readonly InteractionController _interaction;
    private readonly ArenaGroundFeed _arenaGround;
    private readonly Func<Vector2, Vector2> _worldToScreen;
    private Func<ulong, RectangleF>? _textBoxOf;
    private readonly LostSessionMenu _lostSession;
    private readonly RestPromptBuilder _rest;

    public WorldPicture(
        IWorldSession session,
        AutomationOptions options,
        WorldSceneRenderer world,
        HudOverlayRenderer hud,
        CameraRig2D rig,
        InteractionController interaction,
        ArenaGroundFeed arenaGround)
    {
        _session = session;
        _options = options;
        _world = world;
        _hud = hud;
        _rig = rig;
        _interaction = interaction;
        _arenaGround = arenaGround;
        _lostSession = new LostSessionMenu(hud);
        _rest = new RestPromptBuilder(session, session, session, session, session, session.Season);
        _worldToScreen = point => _rig.Camera.WorldToScreen(in point);
    }

    /// <summary>Gets what the world renderer honours of the player's settings.</summary>
    internal static ImpactFeelOptions FeelOf(UiSettings settings) =>
        new(settings.Display.ScreenShake, settings.Display.ReduceFlashes, settings.Display.ReduceMotion);

    /// <summary>Draws the frame.</summary>
    /// <param name="context">The window drawn into.</param>
    /// <param name="spriteBatch">The batch of the scene.</param>
    /// <param name="dt">Seconds of the frame.</param>
    /// <param name="mouseScreen">The mouse, in window pixels.</param>
    /// <param name="mouseWorld">The mouse, in the world.</param>
    public void Draw(SceneContext context, SpriteBatch spriteBatch, float dt, Vector2 mouseScreen, Vector2 mouseWorld)
    {
        HudUiState state = _hud.State;
        float frameDt = _options.CaptureFrames > 0 ? 1f / 15f : dt;
        this.DrawWorld(context, spriteBatch, state.IsWorldHeld ? 0f : frameDt, mouseWorld);
        _hud.Surface.QualityInUse = _world.Quality;

        // No prompt while dead: Update stops refreshing the target then (ADR-031 death screen).
        state.InteractPrompt = _session.Death.View is null
            ? _interaction.BuildPrompt(_worldToScreen, HeroOutline.LocalBox(new FigureViews(_session, _session, _session, _session.Season), new HeroViews(_session, _session.Rift), _world.VectorArt), _textBoxOf ??= _world.TextBoxOf, _world.HeroPlateBox)
            : null;
        state.RestPrompt = _rest.Build(_worldToScreen, _world.VectorArt, _world.HeroPlateBox);
        Vector2 playerScreen = _worldToScreen(_session.LocalPlayerInterpolatedPosition - new Vector2(0f, _session.LocalPlayerJumpHeight));
        _hud.Stepper.Update(_session, context.WindowWidth, context.WindowHeight, frameDt, mouseScreen, _world.FeedbackTracker, mouseWorld);
        _lostSession.Check();

        HudBackdrop backdrop = new(
            _world.FeedbackTracker,
            playerScreen,
            _world.TimeOfDayHour,
            _world.NightFactor,
            _world.RainIntensity,
            _world.NightDepth,
            _rig.Camera.Zoom);
        _hud.Painter.Render(
            _session, spriteBatch, context.WindowWidth, context.WindowHeight, state.IsWorldHeld ? 0f : frameDt, mouseScreen, backdrop);
    }

    // The world writes with the HUD's fonts, at the HUD's scale.
    private OverlayText WorldText(SceneContext context, DisplaySettings display)
    {
        _hud.UiScale.Resize(context.WindowWidth, context.WindowHeight);
        return new OverlayText(_hud.Fonts, _hud.NumberFonts, _hud.UiScale.Scale, display.ShowCombatNumbers, display.ShowRealmTitles);
    }

    private void DrawWorld(SceneContext context, SpriteBatch spriteBatch, float frameDt, Vector2 mouseWorld)
    {
        DisplaySettings display = _hud.Settings.Display;
        _world.EnsureWorldBound(_session);
        _world.Feel = FeelOf(_hud.Settings);
        _session.SetStillFigures(display.ReduceMotion);
        _world.QualityChoice = display.GraphicsQuality; // cosmetic only (ADR-041)
        _world.PixelArtMode = display.PixelArtMode; // cosmetic only (ADR-051)
        _world.PixelScaleChoice = display.PixelScaleChoice;
        _arenaGround.Show(_world.DuelRing, _world.WarFlags);
        _world.Render(
            _session,
            _rig,
            new FrameStep(context.WindowWidth, context.WindowHeight, frameDt, _world.TimeScale),
            spriteBatch,
            new AimInput(mouseWorld, _hud.State.BuildPalette),
            this.WorldText(context, display));
    }
}
