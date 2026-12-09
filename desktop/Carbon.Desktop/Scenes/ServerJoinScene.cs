// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Direct multiplayer join &amp; in-world profile authentication gate (ADR-075):
/// probes the selected server with the player's local <c>[profile]</c> name over encrypted TCP,
/// enters automatically on a matching Remember-Me token, or shows a compact floating Register / Login /
/// Change Name dialog directly over the live world backdrop.
/// </summary>
internal sealed class ServerJoinScene : MenuScene
{
    private const int MeterSteps = 4;
    private static readonly ColorRgba s_backdropScrim = new(6, 10, 18, 96);

    private readonly ServerJoinForm _form = new();
    private readonly MenuTextField _nameField;
    private readonly MenuTextField _passwordField;
    private readonly MenuTextField _confirmField;
    private readonly MenuCheckbox _rememberBox;
    private readonly MenuButton _continueButton;
    private readonly MenuButton _forgetButton = new(GameText.Get("server_join.clear_saved"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _changeNameButton = new(GameText.Get("server_join.change_name"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _primaryButton = new(GameText.Get("server_join.login_enter"), MenuButtonStyle.SecondaryEmerald);
    private readonly MenuButton _backButton = new(GameText.Get("login.back"), MenuButtonStyle.NeutralSlate);
    private readonly CachedText _identityText = new();
    private readonly CachedText _strengthText = new();
    private readonly CancellationTokenSource _cts = new();

    private GameServer _server;
    private string _profileName = UiSettings.DefaultCharacterName;
    private RememberedAccount? _remembered;
    private ServerJoinMode _modeBeforeChangeName = ServerJoinMode.Login;
    private bool _canReturnFromChangeName;
    private bool _autoTokenAttempted;
    private bool _manualTokenAttempt;
    private bool _busy;

    private Task<ProfileStatusOutcome>? _pendingStatus;
    private Task<AuthenticationOutcome>? _pendingAuth;
    private Task<bool>? _pendingRemember;
    private Task<WorldEntryOutcome>? _pendingEnterWorld;
    private Task? _pendingRevoke;

    private RectangleF _card;
    private RectangleF _serverRect;
    private RectangleF _rememberedDivider;
    private RectangleF _identityInset;
    private RectangleF _subtitleRect;

    public ServerJoinScene(MenuFlow flow)
        : base(nameof(ServerJoinScene), flow, "server_join")
    {
        _server = flow.SelectedServer;
        _nameField = new MenuTextField(
            GameText.Get("character.field.name"),
            GameText.Get("character.hint.name"),
            string.Empty,
            isPassword: false,
            maxLength: AccountRules.MaxCharacterName)
        {
            CharacterTransform = AccountRules.NormalizeCharacterNameChar,
            CharacterFilter = AccountRules.IsCharacterNameChar,
            Icon = MenuFieldIcon.Character,
        };
        _passwordField = new MenuTextField(
            GameText.Get("login.field.password"),
            GameText.Get("login.hint.password"),
            string.Empty,
            isPassword: true,
            maxLength: AccountRules.MaxPassword)
        {
            Icon = MenuFieldIcon.Lock,
            CapsLockMessage = GameText.Get("login.caps_lock_on"),
        };
        _confirmField = new MenuTextField(
            GameText.Get("login.field.confirm"),
            string.Empty,
            string.Empty,
            isPassword: true,
            maxLength: AccountRules.MaxPassword)
        {
            Icon = MenuFieldIcon.Lock,
            CapsLockMessage = GameText.Get("login.caps_lock_on"),
        };
        _rememberBox = new MenuCheckbox(GameText.Get("login.remember_me"))
        {
            IsChecked = true,
            Note = GameText.Get("login.remember_note"),
        };

        _remembered = flow.Accounts.LoadForServer(_server.Host, _server.Port);
        _continueButton = new MenuButton(
            _remembered is { } acc
                ? GameText.Format("login.continue_as", new TextArg("name", acc.Username))
                : GameText.Get("login.continue"),
            MenuButtonStyle.SecondaryEmerald);
    }

    internal ServerJoinMode Mode => _form.Mode;

    internal string ProfileName => _profileName;

    internal ServerJoinFocus Focus => _form.Focus;

    internal MenuTextField NameField => _nameField;

    internal MenuTextField PasswordField => _passwordField;

    internal MenuTextField ConfirmField => _confirmField;

    internal RectangleF PrimaryButtonBounds => _primaryButton.Bounds;

    internal RectangleF BackButtonBounds => _backButton.Bounds;

    internal RectangleF ChangeNameButtonBounds => _changeNameButton.Bounds;

    internal RectangleF ContinueRememberedBounds => _continueButton.Bounds;

    internal RectangleF ForgetRememberedBounds => _forgetButton.Bounds;

    internal Task PendingTask =>
        (Task?)_pendingStatus ?? _pendingAuth ?? _pendingRemember ?? _pendingEnterWorld ?? Task.CompletedTask;

    /// <inheritdoc/>
    protected override bool ShowGlobalTitle => false;

    /// <inheritdoc/>
    protected override bool ShowCardWindow => true;

    /// <inheritdoc/>
    protected override bool UseFullWidthBandLayout => false;

    /// <inheritdoc/>
    protected override ColorRgba BackdropScrim => s_backdropScrim;

    /// <inheritdoc/>
    protected override string? FooterHint => null;

    /// <inheritdoc/>
    protected override string? Header => _form.Mode switch
    {
        ServerJoinMode.Register => GameText.Get("server_join.register_header"),
        ServerJoinMode.Login => GameText.Get("server_join.login_header"),
        ServerJoinMode.ChangeName => GameText.Get("server_join.change_name_header"),
        ServerJoinMode.EnteringWorld => GameText.Get("server_join.entering_world"),
        ServerJoinMode.Error => GameText.Get("server_join.error.connection_failed"),
        ServerJoinMode.Connecting or _ => GameText.Get("server_join.connecting"),
    };

    private bool HasOtherRememberedAccount =>
        _remembered is { } acc && !string.Equals(acc.Username, _profileName, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Enter(context);
        this.AttachSounds(_continueButton, _forgetButton, _changeNameButton, _primaryButton, _backButton);

        _server = this.Flow.SelectedServer;
        UiSettings profile = this.Flow.LoadProfileSettings();
        _profileName = CharacterNameRules.IsValid(profile.CharacterName)
            ? profile.CharacterName
            : UiSettings.DefaultCharacterName;
        _remembered = this.Flow.Accounts.LoadForServer(_server.Host, _server.Port);
        if (_remembered is { } acc)
        {
            _continueButton.Text = GameText.Format("login.continue_as", new TextArg("name", acc.Username));
        }

        _forgetButton.Text = GameText.Get("server_join.clear_saved");
        _changeNameButton.Text = GameText.Get("server_join.change_name");
        _backButton.Text = GameText.Get("login.back");

        _autoTokenAttempted = false;
        _manualTokenAttempt = false;
        _canReturnFromChangeName = false;
        this.BeginInitialJoin();
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        _cts.Cancel();
        base.Leave(context);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cts.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height)
    {
        const float panelW = 480f;
        const float padX = 32f;
        float fw = panelW - (padX * 2f);
        bool hasStatus = this.StatusMessage.Length > 0;
        float statusReserve = hasStatus ? 50f : 18f;

        float contentH = this.ComputeContentHeight();
        float panelH = 72f + contentH + statusReserve;
        float px = MathF.Floor((width - panelW) * 0.5f);
        float py = MathF.Max(16f, MathF.Floor((height - panelH) * 0.5f));
        _card = new RectangleF(px, py, panelW, panelH);

        float fx = px + padX;
        float y = py + 72f;
        _serverRect = new RectangleF(fx, y, fw, 20f);
        y += 28f;

        _continueButton.Bounds = default;
        _forgetButton.Bounds = default;
        _rememberedDivider = default;
        _changeNameButton.Bounds = default;
        _identityInset = default;
        _subtitleRect = default;
        _nameField.Bounds = default;
        _passwordField.Bounds = default;
        _confirmField.Bounds = default;
        _rememberBox.Bounds = default;

        switch (_form.Mode)
        {
            case ServerJoinMode.Connecting:
            case ServerJoinMode.EnteringWorld:
                _subtitleRect = new RectangleF(fx, y + 6f, fw, 24f);
                _primaryButton.Bounds = default;
                _backButton.Bounds = new RectangleF(MathF.Floor(px + ((panelW - 180f) * 0.5f)), y + 48f, 180f, 38f);
                break;

            case ServerJoinMode.Error:
                _subtitleRect = new RectangleF(fx, y + 6f, fw, 24f);
                float halfErrW = MathF.Floor((fw - 12f) * 0.5f);
                _primaryButton.Text = GameText.Get("server_join.retry");
                _primaryButton.Bounds = new RectangleF(fx, y + 48f, halfErrW, 40f);
                _backButton.Bounds = new RectangleF(fx + halfErrW + 12f, y + 48f, fw - halfErrW - 12f, 40f);
                break;

            case ServerJoinMode.ChangeName:
                _subtitleRect = new RectangleF(fx, y, fw, 22f);
                y += 50f;
                _nameField.Bounds = new RectangleF(fx, y, fw, 38f);
                y += 72f;
                float halfChangeW = MathF.Floor((fw - 12f) * 0.5f);
                _primaryButton.Text = GameText.Get("server_join.continue_name");
                _primaryButton.Bounds = new RectangleF(fx, y, halfChangeW, 40f);
                _backButton.Bounds = new RectangleF(fx + halfChangeW + 12f, y, fw - halfChangeW - 12f, 40f);
                break;

            case ServerJoinMode.Login:
                if (this.HasOtherRememberedAccount)
                {
                    const float forgetW = 110f;
                    _continueButton.Bounds = new RectangleF(fx, y, fw - forgetW - 10f, 36f);
                    _forgetButton.Bounds = new RectangleF(fx + fw - forgetW, y, forgetW, 36f);
                    _rememberedDivider = new RectangleF(fx, _continueButton.Bounds.Bottom + 9f, fw, 1f);
                    y += 54f;
                }

                this.LayoutIdentityStrip(fx, fw, y);
                y += 66f;
                _passwordField.Bounds = new RectangleF(fx, y, fw, 38f);
                y += 64f;
                _rememberBox.Bounds = new RectangleF(fx, y, fw, 40f);
                y += 54f;
                this.LayoutFooterPair(fx, fw, y, GameText.Get("server_join.login_enter"));
                break;

            case ServerJoinMode.Register:
                if (this.HasOtherRememberedAccount)
                {
                    const float forgetW = 110f;
                    _continueButton.Bounds = new RectangleF(fx, y, fw - forgetW - 10f, 36f);
                    _forgetButton.Bounds = new RectangleF(fx + fw - forgetW, y, forgetW, 36f);
                    _rememberedDivider = new RectangleF(fx, _continueButton.Bounds.Bottom + 9f, fw, 1f);
                    y += 54f;
                }

                this.LayoutIdentityStrip(fx, fw, y);
                y += 66f;
                _passwordField.Bounds = new RectangleF(fx, y, fw, 38f);
                y += 88f;
                _confirmField.Bounds = new RectangleF(fx, y, fw, 38f);
                y += 64f;
                _rememberBox.Bounds = new RectangleF(fx, y, fw, 40f);
                y += 54f;
                this.LayoutFooterPair(fx, fw, y, GameText.Get("server_join.register_enter"));
                break;

            default:
                break;
        }

        return _card;
    }

    private float ComputeContentHeight() => _form.Mode switch
    {
        ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld => 116f,
        ServerJoinMode.Error => 118f,
        ServerJoinMode.ChangeName => 190f,
        ServerJoinMode.Login => (this.HasOtherRememberedAccount ? 54f : 0f) + 252f,
        ServerJoinMode.Register => (this.HasOtherRememberedAccount ? 54f : 0f) + 340f,
        _ => 116f,
    };

    private void LayoutIdentityStrip(float fx, float fw, float y)
    {
        const float changeW = 104f;
        _identityInset = new RectangleF(fx, y, fw - changeW - 10f, 34f);
        _changeNameButton.Bounds = new RectangleF(fx + fw - changeW, y, changeW, 34f);
    }

    private void LayoutFooterPair(float fx, float fw, float y, string primaryLabel)
    {
        float halfW = MathF.Floor((fw - 12f) * 0.5f);
        _primaryButton.Text = primaryLabel;
        _primaryButton.Bounds = new RectangleF(fx + halfW + 12f, y, fw - halfW - 12f, 40f);
        _backButton.Bounds = new RectangleF(fx, y, halfW, 40f);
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
        bool busy = _busy;
        bool leftDown = mouse.IsButtonDown(MouseButton.Left);
        bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
        Vector2 mousePos = this.PointerPosition(in mouse);

        if (kb.IsKeyPressed(Key.Escape) && (!busy || _form.Mode is ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld))
        {
            this.HandleBack(context);
            return;
        }

        _backButton.IsEnabled = !busy || _form.Mode is ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld;
        if (_backButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            this.HandleBack(context);
            return;
        }

        if (_form.Mode is ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld)
        {
            return;
        }

        if (_form.Mode == ServerJoinMode.Error)
        {
            _primaryButton.IsEnabled = !busy;
            if (!busy && _primaryButton.Update(mousePos, leftDown, leftPressed, dt))
            {
                this.BeginInitialJoin();
            }

            return;
        }

        if (kb.IsKeyPressed(Key.Tab) && !busy)
        {
            _form.Tab(reverse: kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight));
        }

        if (!busy && kb.IsKeyPressed(Key.Space))
        {
            if (_form.Focus == ServerJoinFocus.RememberMe && _form.Mode is ServerJoinMode.Login or ServerJoinMode.Register)
            {
                _rememberBox.IsChecked = !_rememberBox.IsChecked;
            }
            else if (_form.Focus == ServerJoinFocus.ShowPassword && _form.Mode is ServerJoinMode.Login or ServerJoinMode.Register)
            {
                this.ToggleReveal();
            }
        }

        if (!busy && leftPressed)
        {
            if (_form.Mode is ServerJoinMode.Login or ServerJoinMode.Register)
            {
                if (_passwordField.RevealBounds.Contains(mousePos))
                {
                    this.ToggleReveal();
                    _form.Focus = ServerJoinFocus.Password;
                }
                else if (_form.Mode == ServerJoinMode.Register && _confirmField.RevealBounds.Contains(mousePos))
                {
                    this.ToggleReveal();
                    _form.Focus = ServerJoinFocus.Confirm;
                }
                else if (_passwordField.Bounds.Contains(mousePos))
                {
                    _form.Focus = ServerJoinFocus.Password;
                }
                else if (_form.Mode == ServerJoinMode.Register && _confirmField.Bounds.Contains(mousePos))
                {
                    _form.Focus = ServerJoinFocus.Confirm;
                }
            }
            else if (_form.Mode == ServerJoinMode.ChangeName && _nameField.Bounds.Contains(mousePos))
            {
                _form.Focus = ServerJoinFocus.Name;
            }
        }

        if (!busy && _form.Mode is ServerJoinMode.Login or ServerJoinMode.Register && _rememberBox.Update(mousePos, leftPressed, dt))
        {
            _form.Focus = ServerJoinFocus.RememberMe;
        }

        this.SyncFocus();
        if (_form.Mode == ServerJoinMode.ChangeName)
        {
            _nameField.Update(dt, mousePos, leftPressed: false);
        }
        else
        {
            _passwordField.Update(dt, mousePos, leftPressed: false);
            if (_form.Mode == ServerJoinMode.Register)
            {
                _confirmField.Update(dt, mousePos, leftPressed: false);
            }
        }

        this.RefreshFeedback();

        if (_form.Mode is ServerJoinMode.Login or ServerJoinMode.Register)
        {
            _changeNameButton.IsEnabled = !busy;
            if (!busy && _changeNameButton.Update(mousePos, leftDown, leftPressed, dt))
            {
                this.OpenChangeName(canReturn: true, statusMessage: string.Empty, isError: false);
                return;
            }

            if (this.HasOtherRememberedAccount && _remembered is { } rememberedAccount)
            {
                _continueButton.IsEnabled = !busy;
                _continueButton.IsBusy = busy && _manualTokenAttempt;
                _forgetButton.IsEnabled = !busy;
                if (!busy && _continueButton.Update(mousePos, leftDown, leftPressed, dt))
                {
                    this.BeginRememberedOtherLogin(rememberedAccount);
                    return;
                }

                if (!busy && _forgetButton.Update(mousePos, leftDown, leftPressed, dt))
                {
                    _pendingRevoke = this.Flow.ForgetAsync(rememberedAccount);
                    _remembered = null;
                    this.SetStatus(GameText.Get("login.status.logged_out"), isError: false);
                    return;
                }
            }
        }

        _primaryButton.IsEnabled = !busy;
        _primaryButton.IsBusy = busy && !_manualTokenAttempt;
        bool clicked = _primaryButton.Update(mousePos, leftDown, leftPressed, dt);
        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        bool spaceOnSubmit = kb.IsKeyPressed(Key.Space) && _form.Focus == ServerJoinFocus.Submit;
        if (busy)
        {
            return;
        }

        if (clicked || spaceOnSubmit || (enter && _form.Enter() == FormEnterOutcome.Submit))
        {
            this.SubmitPrimary();
        }

        this.SyncFocus();
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _backButton.DrawSkin(spriteBatch, skin);

        switch (_form.Mode)
        {
            case ServerJoinMode.Error:
                _primaryButton.DrawSkin(spriteBatch, skin);
                break;

            case ServerJoinMode.ChangeName:
                _nameField.DrawSkin(spriteBatch, skin);
                _primaryButton.DrawSkin(spriteBatch, skin);
                break;

            case ServerJoinMode.Login:
                if (this.HasOtherRememberedAccount)
                {
                    _continueButton.DrawSkin(spriteBatch, skin);
                    _forgetButton.DrawSkin(spriteBatch, skin);
                }

                skin.DrawInset(spriteBatch, in _identityInset, UiPalette.SlotFill, UiPalette.BorderSubtle);
                _changeNameButton.DrawSkin(spriteBatch, skin);
                _passwordField.DrawSkin(spriteBatch, skin);
                _rememberBox.DrawSkin(spriteBatch, skin);
                _primaryButton.DrawSkin(spriteBatch, skin);
                break;

            case ServerJoinMode.Register:
                if (this.HasOtherRememberedAccount)
                {
                    _continueButton.DrawSkin(spriteBatch, skin);
                    _forgetButton.DrawSkin(spriteBatch, skin);
                }

                skin.DrawInset(spriteBatch, in _identityInset, UiPalette.SlotFill, UiPalette.BorderSubtle);
                _changeNameButton.DrawSkin(spriteBatch, skin);
                _passwordField.DrawSkin(spriteBatch, skin);
                _confirmField.DrawSkin(spriteBatch, skin);
                _rememberBox.DrawSkin(spriteBatch, skin);
                _primaryButton.DrawSkin(spriteBatch, skin);
                break;

            case ServerJoinMode.Connecting:
            case ServerJoinMode.EnteringWorld:
            default:
                break;
        }
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        _backButton.DrawOverlay(geometry);

        switch (_form.Mode)
        {
            case ServerJoinMode.Error:
                _primaryButton.DrawOverlay(geometry);
                break;

            case ServerJoinMode.ChangeName:
                _nameField.DrawCursorGeometry(geometry, font);
                _primaryButton.DrawOverlay(geometry);
                break;

            case ServerJoinMode.Login:
                if (this.HasOtherRememberedAccount)
                {
                    _continueButton.DrawOverlay(geometry);
                    _forgetButton.DrawOverlay(geometry);
                    geometry.FillRectangle(in _rememberedDivider, MenuPalette.Divider);
                }

                _changeNameButton.DrawOverlay(geometry);
                _passwordField.DrawCursorGeometry(geometry, font);
                this.DrawRevealFocusRing(geometry);
                _rememberBox.DrawGeometry(geometry);
                _primaryButton.DrawOverlay(geometry);
                break;

            case ServerJoinMode.Register:
                if (this.HasOtherRememberedAccount)
                {
                    _continueButton.DrawOverlay(geometry);
                    _forgetButton.DrawOverlay(geometry);
                    geometry.FillRectangle(in _rememberedDivider, MenuPalette.Divider);
                }

                _changeNameButton.DrawOverlay(geometry);
                _passwordField.DrawCursorGeometry(geometry, font);
                _confirmField.DrawCursorGeometry(geometry, font);
                if (this.ShowsMeter())
                {
                    DrawStrengthMeter(geometry, _passwordField.Bounds, _form.Strength);
                }

                this.DrawRevealFocusRing(geometry);
                _rememberBox.DrawGeometry(geometry);
                _primaryButton.DrawOverlay(geometry);
                break;

            case ServerJoinMode.Connecting:
            case ServerJoinMode.EnteringWorld:
            default:
                break;
        }
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        ColorRgba black = UiPalette.TextOutline;
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, ServerSelectScene.DisplayName(_server), in _serverRect, UiPalette.TextMuted, black, 0.92f);

        _backButton.DrawText(spriteBatch, font);

        switch (_form.Mode)
        {
            case ServerJoinMode.Connecting:
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("server_join.connecting"), in _subtitleRect, UiPalette.TextWarm, black, 1f);
                break;

            case ServerJoinMode.EnteringWorld:
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("server_join.entering_world"), in _subtitleRect, UiPalette.TextWarm, black, 1f);
                break;

            case ServerJoinMode.Error:
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("server_join.error.connection_failed"), in _subtitleRect, MenuPalette.ErrorText, black, 1f);
                _primaryButton.DrawText(spriteBatch, font);
                break;

            case ServerJoinMode.ChangeName:
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("server_join.change_name_subtitle"), in _subtitleRect, UiPalette.TextMuted, black, 0.92f);
                _nameField.DrawText(spriteBatch, font);
                _primaryButton.DrawText(spriteBatch, font);
                break;

            case ServerJoinMode.Login:
                this.DrawIdentityAndRememberedTexts(spriteBatch, font, "server_join.login_subtitle", black);
                _passwordField.DrawText(spriteBatch, font);
                _rememberBox.DrawText(spriteBatch, font);
                _primaryButton.DrawText(spriteBatch, font);
                break;

            case ServerJoinMode.Register:
                this.DrawIdentityAndRememberedTexts(spriteBatch, font, "server_join.register_subtitle", black);
                _passwordField.DrawText(spriteBatch, font);
                _confirmField.DrawText(spriteBatch, font);
                _rememberBox.DrawText(spriteBatch, font);
                _primaryButton.DrawText(spriteBatch, font);
                break;

            default:
                break;
        }
    }

    private void DrawIdentityAndRememberedTexts(SpriteBatch spriteBatch, BitmapFont font, string subtitleKey, ColorRgba black)
    {
        if (this.HasOtherRememberedAccount)
        {
            _continueButton.DrawText(spriteBatch, font);
            _forgetButton.DrawText(spriteBatch, font);
        }

        string identityLine = _identityText.Format(subtitleKey, new TextArg("name", _profileName));
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            identityLine,
            new Vector2(_identityInset.X + 10f, _identityInset.Y + 8f),
            _identityInset.Width - 20f,
            UiPalette.TextWarm,
            black,
            1f);
        _changeNameButton.DrawText(spriteBatch, font);
    }

    private void DrawRevealFocusRing(GeometryBatch geometry)
    {
        if (_form.Focus == ServerJoinFocus.ShowPassword)
        {
            RectangleF eye = _passwordField.RevealBounds;
            MenuButton.DrawFocusRing(geometry, new RectangleF(eye.X + 3f, eye.Y + 3f, eye.Width - 6f, eye.Height - 6f), this.Elapsed);
        }
    }

    /// <inheritdoc/>
    protected override void OnCharacter(char ch)
    {
        if (_busy)
        {
            return;
        }

        if (_form.Mode == ServerJoinMode.ChangeName)
        {
            _ = _nameField.AppendChar(ch);
            return;
        }

        if (_form.Mode is ServerJoinMode.Login or ServerJoinMode.Register)
        {
            _ = _passwordField.AppendChar(ch);
            if (_form.Mode == ServerJoinMode.Register)
            {
                _ = _confirmField.AppendChar(ch);
            }
        }
    }

    /// <inheritdoc/>
    protected override void OnBackspace()
    {
        if (_busy)
        {
            return;
        }

        if (_form.Mode == ServerJoinMode.ChangeName)
        {
            _nameField.Backspace();
            return;
        }

        if (_form.Mode is ServerJoinMode.Login or ServerJoinMode.Register)
        {
            _passwordField.Backspace();
            if (_form.Mode == ServerJoinMode.Register)
            {
                _confirmField.Backspace();
            }
        }
    }

    private void BeginInitialJoin()
    {
        if (_remembered is { } acc && string.Equals(acc.Username, _profileName, StringComparison.OrdinalIgnoreCase))
        {
            _form.ResetForMode(ServerJoinMode.Connecting);
            _busy = true;
            _autoTokenAttempted = true;
            _manualTokenAttempt = false;
            this.SetStatus(GameText.Format("login.status.continuing", new TextArg("name", acc.Username)), isError: false);
            _pendingAuth = this.Flow.Session.LoginWithTokenAsync(_server.Host, _server.Port, acc.Token, _cts.Token);
            return;
        }

        this.BeginProfileProbe();
    }

    private void BeginProfileProbe()
    {
        _form.ResetForMode(ServerJoinMode.Connecting);
        _busy = true;
        this.SetStatus(string.Empty, isError: false);
        _pendingStatus = this.Flow.Session.CheckProfileStatusAsync(_server.Host, _server.Port, _profileName, _cts.Token);
    }

    private void BeginRememberedOtherLogin(RememberedAccount rememberedAccount)
    {
        _profileName = rememberedAccount.Username;
        _form.ProfileName = rememberedAccount.Username;
        _busy = true;
        _autoTokenAttempted = false;
        _manualTokenAttempt = true;
        this.SetStatus(GameText.Format("login.status.continuing", new TextArg("name", rememberedAccount.Username)), isError: false);
        _pendingAuth = this.Flow.Session.LoginWithTokenAsync(rememberedAccount.ServerHost, rememberedAccount.ServerPort, rememberedAccount.Token, _cts.Token);
    }

    private void OpenChangeName(bool canReturn, string statusMessage, bool isError)
    {
        _canReturnFromChangeName = canReturn;
        if (canReturn)
        {
            _modeBeforeChangeName = _form.Mode;
        }

        _form.ResetForMode(ServerJoinMode.ChangeName);
        _form.ProfileName = _profileName;
        _nameField.Text = _profileName;
        this.SyncFocus();
        this.SetStatus(statusMessage, isError);
    }

    private void HandleBack(SceneContext context)
    {
        if (_form.Mode == ServerJoinMode.ChangeName && _canReturnFromChangeName)
        {
            _form.ResetForMode(_modeBeforeChangeName);
            this.SyncFocus();
            this.SetStatus(string.Empty, isError: false);
            return;
        }

        _cts.Cancel();
        ChangeTo(context, () => new ServerSelectScene(this.Flow));
    }

    private void SubmitPrimary()
    {
        if (_form.Mode == ServerJoinMode.ChangeName)
        {
            _form.ProfileName = _nameField.Text;
            _form.MarkSubmitAttempted();
            this.RefreshFeedback();
            if (_form.Validate() is { } nameErr)
            {
                this.SetStatus(GameText.Get(nameErr), isError: true);
                _form.Focus = ServerJoinFocus.Name;
                this.SyncFocus();
                return;
            }

            string normalized = _nameField.Text.Trim();
            UiSettings settings = this.Flow.LoadProfileSettings();
            settings.CharacterName = normalized;
            settings.Save();
            _profileName = normalized;
            _canReturnFromChangeName = false;
            this.BeginInitialJoin();
            return;
        }

        if (_form.Mode is not (ServerJoinMode.Login or ServerJoinMode.Register))
        {
            return;
        }

        _form.ProfileName = _profileName;
        _form.Password = _passwordField.Text;
        _form.Confirm = _confirmField.Text;
        _form.RememberMe = _rememberBox.IsChecked;
        _form.MarkSubmitAttempted();
        this.RefreshFeedback();
        if (_form.Validate() is { } errorKey)
        {
            this.SetStatus(GameText.Get(errorKey), isError: true);
            _form.Focus = _form.VisiblePasswordError() is not null
                ? ServerJoinFocus.Password
                : ServerJoinFocus.Confirm;
            this.SyncFocus();
            return;
        }

        _busy = true;
        _autoTokenAttempted = false;
        _manualTokenAttempt = false;
        if (_form.Mode == ServerJoinMode.Register)
        {
            this.SetStatus(GameText.Get("login.status.registering"), isError: false);
            _pendingAuth = this.Flow.Session.RegisterAsync(_server.Host, _server.Port, _profileName, _form.Password, _cts.Token);
        }
        else
        {
            this.SetStatus(GameText.Get("login.status.signing_in"), isError: false);
            _pendingAuth = this.SignInWithOptionalForgetAsync(_server, _profileName, _form.Password, _form.RememberMe);
        }
    }

    private async Task<AuthenticationOutcome> SignInWithOptionalForgetAsync(GameServer server, string username, string password, bool remember)
    {
        if (!remember && this.Flow.Accounts.LoadForServer(server.Host, server.Port) is { } prior)
        {
            await this.Flow.ForgetAsync(prior).ConfigureAwait(false);
        }

        return await this.Flow.Session.LoginAsync(server.Host, server.Port, username, password, _cts.Token).ConfigureAwait(false);
    }

    private bool CompletePending(SceneContext context)
    {
        if (_pendingRevoke is { IsCompleted: true } revoke)
        {
            _ = revoke.Exception;
            _pendingRevoke = null;
        }

        if (_pendingStatus is { IsCompleted: true } statusTask)
        {
            _pendingStatus = null;
            _busy = false;
            if (statusTask.IsCanceled)
            {
                return false;
            }

            ProfileStatusOutcome outcome;
            try
            {
                outcome = statusTask.GetAwaiter().GetResult();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Console.Error.WriteLine($"[Auth] Profile status failed: {ex.Message}");
                _form.ResetForMode(ServerJoinMode.Error);
                this.SetStatus(GameText.Get("auth.server_unreachable"), isError: true);
                return false;
            }

            if (!outcome.Reachable)
            {
                _form.ResetForMode(ServerJoinMode.Error);
                this.SetStatus(outcome.Message, isError: true);
                return false;
            }

            switch (outcome.Availability)
            {
                case ProfileAvailability.Available:
                    _passwordField.Text = string.Empty;
                    _confirmField.Text = string.Empty;
                    _passwordField.IsRevealed = false;
                    _confirmField.IsRevealed = false;
                    _form.ResetForMode(ServerJoinMode.Register);
                    this.SyncFocus();
                    this.SetStatus(string.Empty, isError: false);
                    return false;

                case ProfileAvailability.Registered:
                    _passwordField.Text = string.Empty;
                    _confirmField.Text = string.Empty;
                    _passwordField.IsRevealed = false;
                    _form.ResetForMode(ServerJoinMode.Login);
                    this.SyncFocus();
                    this.SetStatus(string.Empty, isError: false);
                    return false;

                case ProfileAvailability.ProtocolMismatch:
                    _form.ResetForMode(ServerJoinMode.Error);
                    this.SetStatus(outcome.Message, isError: true);
                    return false;

                case ProfileAvailability.Online:
                case ProfileAvailability.NameTaken:
                case ProfileAvailability.InvalidName:
                case ProfileAvailability.Locked:
                default:
                    this.OpenChangeName(canReturn: false, statusMessage: outcome.Message, isError: true);
                    return false;
            }
        }

        if (_pendingAuth is { IsCompleted: true } authTask)
        {
            _pendingAuth = null;
            bool wasAutoToken = _autoTokenAttempted;
            bool wasManualToken = _manualTokenAttempt;
            _autoTokenAttempted = false;
            _manualTokenAttempt = false;

            if (authTask.IsCanceled)
            {
                _busy = false;
                return false;
            }

            AuthenticationOutcome result;
            try
            {
                result = authTask.GetAwaiter().GetResult();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _busy = false;
                Console.Error.WriteLine($"[Auth] Sign-in failed: {ex.Message}");
                this.SetStatus(GameText.Get("login.status.auth_error"), isError: true);
                if (wasAutoToken)
                {
                    this.BeginProfileProbe();
                }

                return false;
            }

            if (!result.Succeeded)
            {
                if ((wasAutoToken || wasManualToken) && _remembered is { } badToken && result.CredentialsRejected)
                {
                    this.Flow.Accounts.Clear(badToken.ServerHost, badToken.ServerPort);
                    _remembered = null;
                    if (wasAutoToken)
                    {
                        this.BeginProfileProbe();
                        return false;
                    }

                    _busy = false;
                    this.SetStatus(GameText.Get("login.status.remembered_expired"), isError: true);
                    return false;
                }

                _busy = false;
                if (_form.Mode == ServerJoinMode.Register && string.Equals(result.Message, GameText.Get("auth.username_exists"), StringComparison.Ordinal))
                {
                    this.OpenChangeName(canReturn: false, GameText.Format("server_join.error.name_taken", new TextArg("name", _profileName)), isError: true);
                    return false;
                }

                this.SetStatus(result.Message, isError: true);
                return false;
            }

            _passwordField.Text = string.Empty;
            _confirmField.Text = string.Empty;
            _passwordField.IsRevealed = false;
            _confirmField.IsRevealed = false;
            _form.Password = string.Empty;
            _form.Confirm = string.Empty;

            if (wasAutoToken || wasManualToken || !_form.RememberMe)
            {
                this.StartWorldEntry();
                return false;
            }

            _pendingRemember = this.Flow.RememberAsync(_profileName, _server);
            return false;
        }

        if (_pendingRemember is { IsCompleted: true } rememberTask)
        {
            _pendingRemember = null;
            try
            {
                if (!rememberTask.GetAwaiter().GetResult())
                {
                    Console.Error.WriteLine("[Auth] The server did not issue a remember-me token.");
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Console.Error.WriteLine($"[Auth] Could not remember the sign-in: {ex.Message}");
            }

            this.StartWorldEntry();
            return false;
        }

        if (_pendingEnterWorld is { IsCompleted: true } enterTask)
        {
            _pendingEnterWorld = null;
            _busy = false;
            if (enterTask.IsCanceled)
            {
                return false;
            }

            try
            {
                WorldEntryOutcome outcome = enterTask.GetAwaiter().GetResult();
                if (outcome.Succeeded)
                {
                    this.EnteringWorld = true;
                    ChangeTo(context, () => new WorldGameplayScene(this.Flow));
                    return true;
                }

                _ = this.Flow.Session.LogoutAsync();
                if (outcome.NameTaken)
                {
                    this.OpenChangeName(canReturn: false, GameText.Format("server_join.error.name_taken", new TextArg("name", _profileName)), isError: true);
                    return false;
                }

                _form.ResetForMode(ServerJoinMode.Error);
                this.SetStatus(outcome.Message, isError: true);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Console.Error.WriteLine($"[Auth] World entry failed: {ex.Message}");
                _ = this.Flow.Session.LogoutAsync();
                _form.ResetForMode(ServerJoinMode.Error);
                this.SetStatus(GameText.Get("login.status.auth_error"), isError: true);
            }
        }

        return false;
    }

    private void StartWorldEntry()
    {
        _form.ResetForMode(ServerJoinMode.EnteringWorld);
        _busy = true;
        this.SetStatus(string.Empty, isError: false);
        _pendingEnterWorld = this.Flow.EnterWorldFromProfileAsync(_cts.Token);
    }

    private void ToggleReveal()
    {
        _passwordField.ToggleReveal();
        if (_form.Mode == ServerJoinMode.Register)
        {
            _confirmField.IsRevealed = _passwordField.IsRevealed;
        }
    }

    private void SyncFocus()
    {
        _nameField.IsFocused = _form.Mode == ServerJoinMode.ChangeName && _form.Focus == ServerJoinFocus.Name;
        _passwordField.IsFocused = _form.Mode is ServerJoinMode.Login or ServerJoinMode.Register && _form.Focus == ServerJoinFocus.Password;
        _confirmField.IsFocused = _form.Mode == ServerJoinMode.Register && _form.Focus == ServerJoinFocus.Confirm;
        _rememberBox.IsFocused = _form.Mode is ServerJoinMode.Login or ServerJoinMode.Register && _form.Focus == ServerJoinFocus.RememberMe;
        _primaryButton.IsFocused = _form.Focus == ServerJoinFocus.Submit;
    }

    private void RefreshFeedback()
    {
        _form.ProfileName = _form.Mode == ServerJoinMode.ChangeName ? _nameField.Text : _profileName;
        _form.Password = _passwordField.Text;
        _form.Confirm = _confirmField.Text;
        _passwordField.IsCapsLockOn = this.CapsLock.IsOn;
        _confirmField.IsCapsLockOn = this.CapsLock.IsOn;

        if (_form.Mode == ServerJoinMode.ChangeName)
        {
            if (_form.VisibleNameError() is { } nameErr)
            {
                _nameField.SetFeedback(FieldFeedback.Error, GameText.Get(nameErr));
            }
            else
            {
                _nameField.SetFeedback(
                    CharacterNameRules.IsValid(_nameField.Text.Trim()) ? FieldFeedback.Success : FieldFeedback.None,
                    string.Empty);
            }

            return;
        }

        if (_form.VisiblePasswordError() is { } pwdError)
        {
            _passwordField.SetFeedback(FieldFeedback.Error, GameText.Get(pwdError));
        }
        else if (_form.Mode == ServerJoinMode.Register && _form.Password.Length > 0)
        {
            string word = GameText.Get(PasswordStrength.LabelKey(_form.Strength));
            _passwordField.SetFeedback(FieldFeedback.Hint, _strengthText.Format("login.strength.label", new TextArg("level", word)));
        }
        else
        {
            _passwordField.SetFeedback(FieldFeedback.None, string.Empty);
        }

        if (_form.Mode == ServerJoinMode.Register)
        {
            if (_form.VisibleConfirmError() is { } confirmError)
            {
                _confirmField.SetFeedback(FieldFeedback.Error, GameText.Get(confirmError));
            }
            else
            {
                _confirmField.SetFeedback(_form.PasswordsMatch ? FieldFeedback.Success : FieldFeedback.None, GameText.Get("login.passwords_match"));
            }
        }
    }

    private bool ShowsMeter() =>
        _passwordField.Length > 0 && _passwordField.Feedback != FieldFeedback.Error && !_passwordField.ShowsCapsLockWarning;

    private static void DrawStrengthMeter(GeometryBatch geometry, in RectangleF field, PasswordStrengthLevel level)
    {
        const float segW = 34f;
        const float gap = 4f;
        int lit = (int)level;
        ColorRgba color = level switch
        {
            PasswordStrengthLevel.TooShort or PasswordStrengthLevel.Weak => MenuPalette.ErrorText,
            PasswordStrengthLevel.Fair => MenuPalette.WarningText,
            PasswordStrengthLevel.Good or PasswordStrengthLevel.Strong => MenuPalette.SuccessText,
            _ => MenuPalette.SuccessText,
        };
        float x = field.Right - ((segW + gap) * MeterSteps) + gap;
        float y = field.Bottom + 10f;
        for (int i = 0; i < MeterSteps; i++)
        {
            geometry.FillRectangle(new RectangleF(x + (i * (segW + gap)), y, segW, 5f), i < lit ? color : MenuPalette.MeterTrack);
        }
    }
}
