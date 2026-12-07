// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Capture;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Widgets;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Management;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Frameless spacious Title Screen (ADR-064): edge-to-edge living world backdrop with centered <c>CARBON REALMS</c>
/// logo and floating wide buttons: Singleplayer, Multiplayer, Language globe icon -> <see cref="LanguageScene"/>,
/// Options... -> <see cref="MenuSettingsScene"/>, and Quit Game.
/// </summary>
internal sealed class StartScene : MenuScene
{
    /// <summary>Kept for capture tooling compatibility.</summary>
    public const string SignedInPreview = "signed-in";

    private readonly StartMenuModel _model = new();
    private readonly Dictionary<StartMenuAction, MenuButton> _buttons = new()
    {
        [StartMenuAction.Singleplayer] = new(GameText.Get("menu.singleplayer"), MenuButtonStyle.SecondaryEmerald),
        [StartMenuAction.Multiplayer] = new(GameText.Get("menu.multiplayer"), MenuButtonStyle.PrimaryGold),
        [StartMenuAction.Language] = new(string.Empty, MenuButtonStyle.NeutralSlate),
        [StartMenuAction.Options] = new(GameText.Get("menu.options"), MenuButtonStyle.NeutralSlate),
        [StartMenuAction.Quit] = new(GameText.Get("login.quit"), MenuButtonStyle.DangerRed),
    };

    private readonly string _versionText;
    private Task<AuthOutcome>? _pendingSignIn;
    private Task? _pendingAutoEnter;
    private bool _autoStarted;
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
    internal RectangleF ButtonBounds(StartMenuAction action) => _buttons[action].Bounds;

    /// <inheritdoc/>
    protected override bool ShowCardWindow => false;

    /// <inheritdoc/>
    protected override float GetTitleTop(int canvasHeight) => MathF.Floor(canvasHeight * 0.18f);

    /// <inheritdoc/>
    protected override string? FooterHint => null;

    private bool Busy => _pendingSignIn is not null || _pendingAutoEnter is not null;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Enter(context);
        this.RefreshButtonLabels();
        foreach (MenuButton button in _buttons.Values)
        {
            this.AttachSounds(button);
        }

        if (_autoStarted)
        {
            return;
        }

        _autoStarted = true;
        GameServer server = this.Flow.SelectedServer;
        switch (this.Flow.Options.CaptureScene)
        {
            case "singleplayer":
                ChangeTo(context, () => new SingleplayerWorldScene(this.Flow));
                return;
            case "language":
                ChangeTo(context, () => new LanguageScene(this.Flow));
                return;
            case "options":
                ChangeTo(context, () => new MenuSettingsScene(this.Flow));
                return;
            case "login":
                ChangeTo(context, () => new LoginScene(this.Flow));
                return;
            case "register":
                ChangeTo(context, () => new RegisterScene(this.Flow));
                return;
            case "server":
                ChangeTo(context, () => new ServerSelectScene(this.Flow));
                return;
            case "characters":
                _pendingSignIn = this.Flow.Session.RegisterAsync(server.Host, server.Port, this.Flow.Options.Username, this.Flow.Options.Password);
                return;
            case RosterCapture.SceneName:
                _pendingSignIn = RosterCapture.RegisterWithHeroesAsync(this.Flow.Session, server, this.Flow.Options);
                return;
            default:
                break;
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
        _buttons[StartMenuAction.Singleplayer].Bounds = new RectangleF(bx, by, buttonW, primaryH);
        by += primaryH + gapY;
        _buttons[StartMenuAction.Multiplayer].Bounds = new RectangleF(bx, by, buttonW, primaryH);
        by += primaryH + utilityGapY;

        const float gapX = 10f;
        const float langW = 48f;
        float halfUtilityW = MathF.Floor((buttonW - langW - (gapX * 2f)) * 0.5f);
        _buttons[StartMenuAction.Language].Bounds = new RectangleF(bx, by, langW, utilityH);
        _buttons[StartMenuAction.Options].Bounds = new RectangleF(bx + langW + gapX, by, halfUtilityW, utilityH);
        float quitX = bx + langW + gapX + halfUtilityW + gapX;
        _buttons[StartMenuAction.Quit].Bounds = new RectangleF(quitX, by, bx + buttonW - quitX, utilityH);

        float totalH = by + utilityH - topY + (this.StatusMessage.Length > 0 ? 52f : 0f);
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
        foreach (StartMenuAction action in _model.Actions)
        {
            MenuButton button = _buttons[action];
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
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, null);
        }
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        foreach (StartMenuAction action in _model.Actions)
        {
            _buttons[action].DrawSkin(spriteBatch, skin);
        }
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        foreach (StartMenuAction action in _model.Actions)
        {
            _buttons[action].DrawOverlay(geometry);
        }

        RectangleF langRect = _buttons[StartMenuAction.Language].Bounds;
        Vector2 globeCenter = new(langRect.X + (langRect.Width * 0.5f), langRect.Y + (langRect.Height * 0.5f));
        ColorRgba iconColor = _buttons[StartMenuAction.Language].IsHovered || _buttons[StartMenuAction.Language].IsFocused
            ? UiPalette.TextWarm
            : UiPalette.TextPrimary;
        MenuIcons.DrawField(geometry, MenuFieldIcon.Globe, globeCenter, iconColor);
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        foreach (StartMenuAction action in _model.Actions)
        {
            if (action != StartMenuAction.Language)
            {
                _buttons[action].DrawText(spriteBatch, font);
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
        _buttons[StartMenuAction.Singleplayer].Text = GameText.Get("menu.singleplayer");
        _buttons[StartMenuAction.Multiplayer].Text = GameText.Get("menu.multiplayer");
        _buttons[StartMenuAction.Language].Text = string.Empty;
        _buttons[StartMenuAction.Options].Text = GameText.Get("menu.options");
        _buttons[StartMenuAction.Quit].Text = GameText.Get("login.quit");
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
                AuthOutcome result = signIn.GetAwaiter().GetResult();
                if (result.Succeeded)
                {
                    ChangeTo(context, () => new CharacterSelectScene(this.Flow));
                    return true;
                }

                this.SetStatus(result.Message, isError: true);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Console.Error.WriteLine($"[Auth] Sign-in failed: {ex.Message}");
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
