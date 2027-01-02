// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Composition;
using Carbon.App.Rendering.Composition.Passes;
using Carbon.App.Rendering.Overlays;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.Gameplay.Duels;
using Carbon.App.Gameplay.Interaction;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.App.Gameplay.Input;

namespace Carbon.App.Scenes.InWorld;

/// <summary>The picture of a frame: the settings into the world renderer, the world, the E prompt and the HUD over it.</summary>
internal sealed class WorldPicture
{
    private readonly IWorldReadModel _readModel;
    private readonly AutomationOptions _options;
    private readonly WorldSceneRenderer _world;
    private readonly HudOverlay _hud;
    private readonly CameraRig2D _rig;
    private readonly InteractionController _interaction;
    private readonly ArenaGroundFeed _arenaGround;
    private readonly WorldInteractionInput _worldInput;
    private readonly Func<Vector2, Vector2> _worldToScreen;
    private Func<ulong, RectangleF>? _textBoxOf;
    private readonly LostSessionMenu _lostSession;
    private readonly RestPromptBuilder _rest;

    public WorldPicture(
        IWorldReadModel readModel,
        AutomationOptions options,
        WorldSceneRenderer world,
        HudOverlay hud,
        CameraRig2D rig,
        InteractionController interaction,
        ArenaGroundFeed arenaGround,
        WorldInteractionInput worldInput)
    {
        _readModel = readModel;
        _options = options;
        _world = world;
        _hud = hud;
        _rig = rig;
        _interaction = interaction;
        _arenaGround = arenaGround;
        _worldInput = worldInput;
        _lostSession = new LostSessionMenu(hud);
        _rest = new RestPromptBuilder(readModel, readModel, readModel, readModel, readModel, readModel.Season);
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
        HudState state = _hud.State;
        float frameDt = _options.CaptureFrames > 0 ? 1f / 15f : dt;
        ChargeAim charge = _worldInput.ChargeAimAt(mouseScreen, mouseWorld, context.WindowWidth, context.WindowHeight);
        this.DrawWorld(context, spriteBatch, state.IsWorldHeld ? 0f : frameDt, new AimInput(mouseWorld, state.BuildPalette, charge));
        _hud.Surface.QualityInUse = _world.Quality;

        // No prompt while down: there is nothing the hero can do.
        state.InteractPrompt = !_readModel.Death.IsDown
            ? _interaction.BuildPrompt(_worldToScreen, HeroOutline.LocalBox(new FigureViews(_readModel, _readModel, _readModel, _readModel.Season), new HeroViews(_readModel, _readModel.Rift), _world.VectorArt), _textBoxOf ??= _world.TextBoxOf, _world.HeroPlateBox)
            : null;
        state.RestPrompt = _rest.Build(_worldToScreen, _world.VectorArt, _world.HeroPlateBox);
        Vector2 playerScreen = _worldToScreen(_readModel.LocalPlayerInterpolatedPosition - new Vector2(0f, _readModel.LocalPlayerJumpHeight));
        _hud.Stepper.Update(_readModel, context.WindowWidth, context.WindowHeight, frameDt, mouseScreen, _world.FeedbackTracker, mouseWorld);
        _lostSession.Check();

        WorldBackdrop backdrop = new(
            _world.FeedbackTracker,
            playerScreen,
            _world.TimeOfDayHour,
            _world.NightFactor,
            _world.RainIntensity,
            _world.NightDepth,
            _rig.Camera.Zoom);
        _hud.Painter.Render(
            _readModel, spriteBatch, context.WindowWidth, context.WindowHeight, state.IsWorldHeld ? 0f : frameDt, mouseScreen, backdrop);
    }

    // The world writes with the HUD's fonts, at the HUD's scale.
    private OverlayText WorldText(SceneContext context, DisplaySettings display)
    {
        _hud.UiScale.Resize(context.WindowWidth, context.WindowHeight);
        return new OverlayText(_hud.Fonts, _hud.NumberFonts, _hud.UiScale.Scale, display.ShowCombatNumbers, display.ShowRealmTitles);
    }

    private void DrawWorld(SceneContext context, SpriteBatch spriteBatch, float frameDt, AimInput aim)
    {
        DisplaySettings display = _hud.Settings.Display;
        _world.EnsureWorldBound(_readModel);
        _world.Feel = FeelOf(_hud.Settings);
        _world.QualityChoice = display.GraphicsQuality; // cosmetic only (ADR-041)
        _world.PixelArtMode = display.PixelArtMode; // cosmetic only (ADR-051)
        _world.PixelScaleChoice = display.PixelScaleChoice;
        _arenaGround.Show(_world.DuelRing, _world.WarFlags);
        _world.Render(
            _readModel,
            _rig,
            new FrameStep(context.WindowWidth, context.WindowHeight, frameDt, _world.TimeScale),
            spriteBatch,
            aim,
            this.WorldText(context, display));
    }
}
