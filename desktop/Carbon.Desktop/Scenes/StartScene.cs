// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;
using Carbon.Desktop.Ui.Menu;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Frameless spacious Title Screen (ADR-064, ADR-074): edge-to-edge living world backdrop with centered <c>CARBON</c>
/// logo and floating wide buttons: Singleplayer, Multiplayer, Language globe icon -> <see cref="LanguageScene"/>,
/// Options... -> <see cref="MenuSettingsScene"/>, Quit Game, and Skin/Profile icon -> <see cref="ProfileScene"/>.
/// </summary>
internal sealed class StartScene : MenuScene
{
    private readonly StartMenuModel _model = new();
    private readonly MenuButton[] _buttons =
    [
        new(GameText.Get("menu.singleplayer"), MenuButtonStyle.Primary),
        new(GameText.Get("menu.multiplayer"), MenuButtonStyle.Secondary),
        new(string.Empty, MenuButtonStyle.Secondary),
        new(GameText.Get("menu.options"), MenuButtonStyle.Secondary),
        new(GameText.Get("login.quit"), MenuButtonStyle.Quit),
        new(string.Empty, MenuButtonStyle.Secondary),
    ];

    private readonly string _versionText;
    private Task<AuthenticationOutcome>? _pendingSignIn;
    private Task? _pendingAutoEnter;
    private Task<(bool Succeeded, string Message)>? _pendingEnterWorld;
    private bool _autoStarted;
    private bool _entrance;
    private RectangleF _card;

    public StartScene(MenuFlow flow)
        : base(nameof(StartScene), flow, "start")
    {
        string version = ResolveAppVersion();
        _versionText = GameText.Format("menu.version", new TextArg("version", version));
    }

    /// <summary>Gets the button with keyboard focus (tests read this).</summary>
    internal StartMenuAction Focus => _model.Focus;

    /// <summary>Gets where <paramref name="action"/>'s button sits, in canvas units (tests click it).</summary>
    internal RectangleF ButtonBounds(StartMenuAction action) => _buttons[(int)action].Bounds;

    /// <summary>Gets the active localized splash subtitle for tests.</summary>
    internal string ActiveSplashText => this.Flow.ResolveTitleSplash();

    /// <inheritdoc/>
    protected override float TitleArrival => this.ArrivalOf(0);

    /// <inheritdoc/>
    protected override bool ReadyForCapture => !_entrance || this.Elapsed >= TitleWordmark.EntranceSeconds + (LastPart * TitleWordmark.StaggerSeconds);

    /// <inheritdoc/>
    protected override bool ShowCardWindow => false;

    /// <inheritdoc/>
    protected override bool UseRandomSplashSubtitle => true;

    /// <inheritdoc/>
    protected override float GetTitleTop(int canvasHeight) => MathF.Floor(canvasHeight * 0.18f);

    /// <inheritdoc/>
    protected override string? FooterHint => null;

    // Parts of the first entrance: the name, Singleplayer, Multiplayer, then the row of small buttons.
    private const int LastPart = 3;

    private float ArrivalOf(int part) => _entrance ? TitleWordmark.Arrival(this.Elapsed, part) : 1f;

    private bool Busy => _pendingSignIn is not null || _pendingAutoEnter is not null || _pendingEnterWorld is not null;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Enter(context);
        this.RefreshButtonLabels();
        _entrance = !this.Flow.TitleShown && this.Flow.Options.MenuMotion && !this.ReducedMotion;
        this.Flow.TitleShown = true;
        if (_entrance)
        {
            this.SettlePanel();
        }
        for (int i = 0; i < _buttons.Length; i++)
        {
            this.AttachSounds(_buttons[i]);
        }

        if (_autoStarted)
        {
            return;
        }

        _autoStarted = true;
        if (this.Flow.Capture is not null &&
            this.Flow.Capture.TryStartCaptureScene(this.Flow, out Func<GameScene>? captureScene, out Task<AuthenticationOutcome>? captureSignIn))
        {
            if (captureScene is not null)
            {
                ChangeTo(context, captureScene);
            }
            else if (captureSignIn is not null)
            {
                _pendingSignIn = captureSignIn;
            }

            return;
        }

        if (this.Flow.Options.AutoLogin)
        {
            this.SetStatus(GameText.Get("login.status.auto_sign_in"), isError: false);
            _pendingAutoEnter = this.Flow.Session.InitializeAsync();
        }
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height)
    {
        const float buttonW = 440f;
        const float primaryH = 46f;
        const float utilityH = 44f;
        const float gapY = 12f;
        const float utilityGapY = 24f;
        float bx = MathF.Floor((width - buttonW) * 0.5f);
        float topY = MathF.Max(this.GetTitleTop(height) + 148f, MathF.Floor(height * 0.44f));

        float by = topY;
        _buttons[(int)StartMenuAction.Singleplayer].Bounds = new RectangleF(bx, by, buttonW, primaryH);
        by += primaryH + gapY;
        _buttons[(int)StartMenuAction.Multiplayer].Bounds = new RectangleF(bx, by, buttonW, primaryH);
        by += primaryH + utilityGapY;

        const float gapX = 10f;
        const float langSize = utilityH;
        float halfUtilityW = MathF.Floor((buttonW - gapX) * 0.5f);
        float quitX = bx + halfUtilityW + gapX;
        _buttons[(int)StartMenuAction.Options].Bounds = new RectangleF(bx, by, halfUtilityW, utilityH);
        _buttons[(int)StartMenuAction.Quit].Bounds = new RectangleF(quitX, by, bx + buttonW - quitX, utilityH);
        float langX = MathF.Max(12f, bx - gapX - langSize);
        _buttons[(int)StartMenuAction.Language].Bounds = new RectangleF(langX, by, langSize, utilityH);
        float profileX = MathF.Min(width - langSize - 12f, bx + buttonW + gapX);
        _buttons[(int)StartMenuAction.Profile].Bounds = new RectangleF(profileX, by, langSize, utilityH);

        float totalH = by + utilityH - topY + (this.StatusMessage.Length > 0 ? 52f : 0f);
        _buttons[(int)StartMenuAction.Singleplayer].Appear = this.ArrivalOf(1);
        _buttons[(int)StartMenuAction.Multiplayer].Appear = this.ArrivalOf(2);
        _buttons[(int)StartMenuAction.Options].Appear = _buttons[(int)StartMenuAction.Quit].Appear =
            _buttons[(int)StartMenuAction.Language].Appear = _buttons[(int)StartMenuAction.Profile].Appear = this.ArrivalOf(LastPart);
        _card = new RectangleF(bx, topY, buttonW, totalH);
        return _card;
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        if (this.CompletePending(context))
        {
            return;
        }

        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        if (kb.IsKeyPressed(Key.Escape))
        {
            context.Window.Close();
            return;
        }

        bool leftDown = mouse.IsButtonDown(MouseButton.Left);
        bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
        Vector2 mousePos = this.PointerPosition(in mouse);
        bool busy = this.Busy;

        bool shift = kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight);
        if (kb.IsKeyPressed(Key.Down) || kb.IsKeyPressed(Key.Right) || (kb.IsKeyPressed(Key.Tab) && !shift))
        {
            _model.MoveFocus(reverse: false);
        }
        else if (kb.IsKeyPressed(Key.Up) || kb.IsKeyPressed(Key.Left) || (kb.IsKeyPressed(Key.Tab) && shift))
        {
            _model.MoveFocus(reverse: true);
        }

        StartMenuAction? clicked = null;
        IReadOnlyList<StartMenuAction> actions = _model.Actions;
        for (int i = 0; i < actions.Count; i++)
        {
            StartMenuAction action = actions[i];
            MenuButton button = _buttons[(int)action];
            button.IsEnabled = !busy || action == StartMenuAction.Quit;
            button.IsFocused = _model.Focus == action;
            if (button.Update(mousePos, leftDown, leftPressed, dt))
            {
                clicked = action;
            }
        }

        bool activate = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter) || kb.IsKeyPressed(Key.Space);
        if (clicked is null && activate && (!busy || _model.Focus == StartMenuAction.Quit))
        {
            clicked = _model.Focus;
        }

        if (clicked is { } chosen)
        {
            this.Run(context, chosen);
        }
    }

    private void Run(SceneContext context, StartMenuAction action)
    {
        switch (action)
        {
            case StartMenuAction.Singleplayer:
                ChangeTo(context, () => new SingleplayerWorldScene(this.Flow));
                break;
            case StartMenuAction.Multiplayer:
                ChangeTo(context, () => new ServerSelectScene(this.Flow));
                break;
            case StartMenuAction.Language:
                ChangeTo(context, () => new LanguageScene(this.Flow));
                break;
            case StartMenuAction.Options:
                ChangeTo(context, () => new MenuSettingsScene(this.Flow));
                break;
            case StartMenuAction.Quit:
                context.Window.Close();
                break;
            case StartMenuAction.Profile:
                ChangeTo(context, () => new ProfileScene(this.Flow));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, null);
        }
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        for (int i = 0; i < _buttons.Length; i++)
        {
            _buttons[i].DrawSkin(spriteBatch, skin);
        }
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        for (int i = 0; i < _buttons.Length; i++)
        {
            _buttons[i].DrawOverlay(geometry);
        }

        MenuButton langButton = _buttons[(int)StartMenuAction.Language];
        RectangleF langRect = langButton.ContentBounds();
        Vector2 globeCenter = new(langRect.X + (langRect.Width * 0.5f), langRect.Y + (langRect.Height * 0.5f));
        ColorRgba iconColor = langButton.IsHovered || langButton.IsFocused
            ? UiPalette.TextWarm
            : UiPalette.TextPrimary;
        MenuIcons.DrawLanguageGlobe(geometry, globeCenter, 11.5f, iconColor.WithAlphaFactor(langButton.Appear));

        MenuButton profileButton = _buttons[(int)StartMenuAction.Profile];
        RectangleF profileRect = profileButton.ContentBounds();
        Vector2 profileCenter = new(profileRect.X + (profileRect.Width * 0.5f), profileRect.Y + (profileRect.Height * 0.5f));
        ColorRgba profileColor = profileButton.IsHovered || profileButton.IsFocused
            ? UiPalette.TextWarm
            : UiPalette.TextPrimary;
        MenuIcons.DrawProfileIcon(geometry, profileCenter, 11.5f, profileColor.WithAlphaFactor(profileButton.Appear));
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        for (int i = 0; i < _buttons.Length; i++)
        {
            if (i != (int)StartMenuAction.Language && i != (int)StartMenuAction.Profile)
            {
                _buttons[i].DrawText(spriteBatch, font);
            }
        }
    }

    /// <inheritdoc/>
    protected override void DrawBackdropText(SpriteBatch spriteBatch, BitmapFont font, int canvasWidth, int canvasHeight)
    {
        ColorRgba black = UiPalette.TextOutline;
        float y = canvasHeight - 26f;
        spriteBatch.DrawOutlinedString(font, _versionText, new Vector2(16f, y), UiPalette.TextPrimary, black, 1, 1f);

        string copyright = GameText.Get("menu.copyright");
        TextMeasureOutcome measure = font.MeasureString(copyright, TextLayoutOptions.Default, 1f);
        spriteBatch.DrawOutlinedString(font, copyright, new Vector2(MathF.Floor(canvasWidth - measure.Width - 16f), y), UiPalette.TextPrimary, black, 1, 1f);
    }

    private void RefreshButtonLabels()
    {
        _buttons[(int)StartMenuAction.Singleplayer].Text = GameText.Get("menu.singleplayer");
        _buttons[(int)StartMenuAction.Multiplayer].Text = GameText.Get("menu.multiplayer");
        _buttons[(int)StartMenuAction.Language].Text = string.Empty;
        _buttons[(int)StartMenuAction.Options].Text = GameText.Get("menu.options");
        _buttons[(int)StartMenuAction.Quit].Text = GameText.Get("login.quit");
        _buttons[(int)StartMenuAction.Profile].Text = string.Empty;
    }

    private bool CompletePending(SceneContext context)
    {
        if (_pendingAutoEnter is { IsCompleted: true } autoEnter)
        {
            _pendingAutoEnter = null;
            try
            {
                autoEnter.GetAwaiter().GetResult();
                this.EnteringWorld = true;
                ChangeTo(context, () => new WorldGameplayScene(this.Flow));
                return true;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Console.Error.WriteLine($"[Auth] Automatic sign-in failed: {ex.Message}");
                this.SetStatus(GameText.Get("auth.server_unreachable"), isError: true);
            }
        }

        if (_pendingSignIn is { IsCompleted: true } signIn)
        {
            _pendingSignIn = null;
            try
            {
                AuthenticationOutcome result = signIn.GetAwaiter().GetResult();
                if (result.Succeeded)
                {
                    this.SetStatus(GameText.Get("login.status.entering_world"), isError: false);
                    _pendingEnterWorld = this.Flow.EnterWorldWithProfileAsync();
                    return false;
                }

                this.SetStatus(result.Message, isError: true);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Console.Error.WriteLine($"[Auth] Sign-in failed: {ex.Message}");
                this.SetStatus(GameText.Get("login.status.auth_error"), isError: true);
            }
        }

        if (_pendingEnterWorld is { IsCompleted: true } enter)
        {
            _pendingEnterWorld = null;
            try
            {
                (bool succeeded, string msg) = enter.GetAwaiter().GetResult();
                if (succeeded)
                {
                    this.EnteringWorld = true;
                    ChangeTo(context, () => new WorldGameplayScene(this.Flow));
                    return true;
                }

                this.SetStatus(msg, isError: true);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Console.Error.WriteLine($"[Auth] World entry failed: {ex.Message}");
                this.SetStatus(GameText.Get("login.status.auth_error"), isError: true);
            }
        }

        return false;
    }

    private static string ResolveAppVersion()
    {
        Version? version = Assembly.GetExecutingAssembly().GetName().Version;
        return version is null ? "0.4.0" : $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";
    }
}
