// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Ui.Menu;
using Carbon.App.Ui.Skin;
using Carbon.App.Menu;
using Carbon.App.Scenes.Browsing;
using Carbon.App.Scenes.Frame;
using Carbon.App.Scenes.Menus;
using Carbon.App.Scenes.Title;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.App.Scenes;

/// <summary>
/// Frameless spacious Title Screen (ADR-064, ADR-074): edge-to-edge living world backdrop with centered <c>CARBON</c>
/// logo and floating wide buttons: Singleplayer, Multiplayer, Language globe icon -> <see cref="LanguageScene"/>,
/// Options... -> <see cref="MenuSettingsScene"/>, Quit Game, and Skin/Profile icon -> <see cref="ProfileScene"/>.
/// </summary>
internal sealed class StartScene : MenuScene
{
    private readonly TitleButtons _buttons;
    private readonly TitleAutoStart _auto;
    private readonly TitlePainter _title;
    private bool _entrance;
    private UnsavedWorldDialog? _unsaved;

    public StartScene(MenuFlow flow)
        : base(nameof(StartScene), flow, "start")
    {
        _buttons = new TitleButtons(
            flow.Stage.Audio,
            new TitleHeroChip(new HeroFace(flow.Files, flow.Stage.Mods, () => flow.Races)),
            offersSingleplayer: flow.Worlds.Host is not null);
        _auto = new TitleAutoStart(flow.Options.Server.AutoLogin, () => flow.Authentication.InitializeAsync(), this.TryStartCapture, this.EnterWorld);
        _title = new TitlePainter(flow.Stage.Splash);
    }

    /// <summary>Gets the button with keyboard focus (tests read this).</summary>
    internal StartMenuAction Focus => _buttons.Focus;

    /// <summary>Gets where <paramref name="action"/>'s button sits, in canvas units (tests click it).</summary>
    internal RectangleF ButtonBounds(StartMenuAction action) => _buttons.Bounds(action);

    /// <summary>Gets what the two small buttons say about themselves (tests).</summary>
    internal TitleButtons Buttons => _buttons;

    /// <summary>Gets the notice of a world that was not saved, while it shows (tests).</summary>
    internal UnsavedWorldDialog? UnsavedNotice => _unsaved;

    /// <summary>Gets the active localized splash subtitle for tests.</summary>
    internal string ActiveSplashText => this.Flow.Stage.Splash.Resolve();

    /// <inheritdoc/>
    protected override MenuShape Shape => MenuShape.Free();

    /// <inheritdoc/>
    protected override bool ReadyForCapture => this.Arrival.IsComplete;

    private TitleArrival Arrival => new(_entrance, this.Elapsed);

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Enter(context);
        _buttons.Relabel();
        if (this.Flow.Worlds.TakeUnsavedWorld() is { } stop)
        {
            _unsaved = new UnsavedWorldDialog(stop);
        }

        _entrance = !this.Flow.TitleShown && this.Flow.Options.View.MenuMotion && !this.ReducedMotion;
        this.Flow.TitleShown = true;
        if (_entrance)
        {
            this.SettlePanel();
        }

        if (_auto.Start() is { } captured)
        {
            MenuSwitch.To(context, captured);
        }
        else if (_auto.IsSigningIn)
        {
            this.Status.Set(GameText.Get("login.status.auto_sign_in"), isError: false);
        }
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height)
    {
        _ = _unsaved?.Layout(width, height);
        return _buttons.Layout(width, height, this.Status.IsShown, this.Arrival);
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        TitleSignIn signIn = _auto.Poll(context);
        if (signIn == TitleSignIn.Entered)
        {
            return;
        }

        if (signIn == TitleSignIn.Failed)
        {
            this.Status.Set(GameText.Get("auth.server_unreachable"), isError: true);
        }

        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        if (_unsaved is { } unsaved)
        {
            if (unsaved.Update(
                in kb, this.Screen.PointerPosition(in mouse), mouse.IsButtonDown(MouseButton.Left), mouse.IsButtonPressed(MouseButton.Left), dt))
            {
                _unsaved = null;
            }

            return;
        }

        if (kb.IsKeyPressed(Key.Escape))
        {
            context.Window.Close();
            return;
        }

        MenuFrame frame = new(
            kb,
            this.Screen.PointerPosition(in mouse),
            mouse.IsButtonDown(MouseButton.Left),
            mouse.IsButtonPressed(MouseButton.Left),
            mouse.ScrollDelta.Y,
            dt,
            this.Elapsed);
        if (_buttons.Update(in frame, _auto.IsSigningIn) is { } chosen)
        {
            this.Run(context, chosen);
        }
    }

    private void Run(SceneContext context, StartMenuAction action)
    {
        switch (action)
        {
            case StartMenuAction.Singleplayer:
                MenuSwitch.To(context, () => new SingleplayerWorldScene(this.Flow));
                break;
            case StartMenuAction.Multiplayer:
                MenuSwitch.To(context, () => new ServerSelectScene(this.Flow));
                break;
            case StartMenuAction.Language:
                MenuSwitch.To(context, () => new LanguageScene(this.Flow));
                break;
            case StartMenuAction.Options:
                MenuSwitch.To(context, () => new MenuSettingsScene(this.Flow));
                break;
            case StartMenuAction.Quit:
                context.Window.Close();
                break;
            case StartMenuAction.Profile:
                MenuSwitch.To(context, () => new ProfileScene(this.Flow));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, null);
        }
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (_unsaved is { } unsaved)
        {
            unsaved.DrawSkins(spriteBatch, skin);
            return;
        }

        _buttons.DrawSkins(spriteBatch, skin);
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        if (_unsaved is null)
        {
            _buttons.DrawGeometry(geometry);
        }
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (_unsaved is { } unsaved)
        {
            unsaved.DrawTexts(spriteBatch, font, this.Flow.Stage.Ui.FontSet?.Heading ?? font);
            return;
        }

        _buttons.DrawTexts(spriteBatch, font);
    }

    /// <inheritdoc/>
    protected override void DrawBackdropText(SpriteBatch spriteBatch, BitmapFont font, int canvasWidth, int canvasHeight)
    {
        Vector2 canvas = new(canvasWidth, canvasHeight);
        if (this.Skin is { } skin)
        {
            _title.Draw(
                spriteBatch,
                skin,
                this.Flow.Stage.Ui.FontSet?.Wordmark ?? font,
                font,
                canvas,
                this.Arrival.Name,
                this.Flow.Options.View.MenuMotion && !this.ReducedMotion ? this.Elapsed : null);
        }

        _title.DrawFooter(spriteBatch, font, canvas);
    }

    private bool TryStartCapture(out Func<GameScene>? scene)
    {
        scene = null;
        return this.Flow.Stage.Capture is { } capture && capture.TryStartCaptureScene(this.Flow, out scene);
    }

    private void EnterWorld(SceneContext context)
    {
        this.EnteringWorld = true;
        MenuSwitch.To(context, () => new WorldGameplayScene(this.Flow));
    }
}
