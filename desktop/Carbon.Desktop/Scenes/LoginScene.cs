// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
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
using Carbon.Desktop.Abstractions.Configuration.Servers;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Login screen (ADR-037): username, then password (masked, with a show/hide eye), a "Remember me" checkbox, Login and
/// Back. Tab moves username → password → show password → Remember me → Login; Enter in the username field moves on to
/// the password, elsewhere it sends. Errors show under their field (docs/art/menu-ui.md). "Remember me" keeps a
/// server-issued token, never the password.
/// </summary>
internal sealed class LoginScene : MenuScene
{
    private readonly LoginForm _form = new();
    private readonly MenuTextField _usernameField;
    private readonly MenuTextField _passwordField;
    private readonly MenuCheckbox _rememberBox = new(GameText.Get("login.remember_me")) { Note = GameText.Get("login.remember_note") };
    private readonly MenuButton _continueButton;
    private readonly MenuButton _forgetButton = new(GameText.Get("login.logout"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _submitButton = new(GameText.Get("login.login"), MenuButtonStyle.SecondaryEmerald);
    private readonly MenuButton _registerButton = new(GameText.Get("login.register"), MenuButtonStyle.PrimaryGold);
    private readonly MenuButton _backButton = new(GameText.Get("login.back"), MenuButtonStyle.NeutralSlate);

    private RememberedAccount? _remembered;
    private Task<AuthenticationOutcome>? _pendingAuth;
    private Task<bool>? _pendingRemember;
    private Task<(bool Succeeded, string Message)>? _pendingEnterWorld;
    private Task? _pendingRevoke;
    private bool _tokenLoginAttempted;
    private string _signedInUser = string.Empty;
    private GameServer _signedInServer;
    private RectangleF _card;

    public LoginScene(MenuFlow flow)
        : base("Login", flow, "login")
    {
        _usernameField = new MenuTextField(GameText.Get("login.field.username"), string.Empty, string.Empty, isPassword: false, maxLength: AccountRules.MaxUsername)
        {
            CharacterFilter = AccountRules.IsUsernameChar,
            Icon = MenuFieldIcon.User,
        };
        _passwordField = new MenuTextField(GameText.Get("login.field.password"), GameText.Get("login.hint.password"), string.Empty, isPassword: true, maxLength: AccountRules.MaxPassword)
        {
            Icon = MenuFieldIcon.Lock,
            CapsLockMessage = GameText.Get("login.caps_lock_on"),
        };
        _signedInServer = flow.SelectedServer;
        _remembered = flow.Accounts.LoadForServer(_signedInServer.Host, _signedInServer.Port);
        _continueButton = new MenuButton(
            _remembered is { } acc
                ? GameText.Format("login.continue_as", new TextArg("name", acc.Username))
                : GameText.Get("login.continue"),
            MenuButtonStyle.SecondaryEmerald);
        if (this.IsFormFeedbackPreview)
        {
            // Screenshot preview: a send with no username, then the password typed with caps lock on.
            _passwordField.Text = flow.Options.Password;
            _form.MarkSubmitAttempted();
            _form.Focus = LoginFocus.Password;
            this.CapsLock.ObserveCharacter(char.ToUpperInvariant('a'), shiftDown: false);
            this.RefreshFeedback();
        }

        this.SyncFocus();

        this.AttachSounds(_continueButton, _forgetButton, _submitButton, _registerButton, _backButton);
    }

    /// <summary>Gets the focused control (tests).</summary>
    internal LoginFocus Focus => _form.Focus;

    /// <summary>Gets the password field (tests read its display state).</summary>
    internal MenuTextField PasswordField => _passwordField;

    /// <inheritdoc/>
    protected override string? FooterHint => null;

    /// <inheritdoc/>
    protected override string? Header => GameText.Get("login.header.login");

    private bool Busy => _pendingAuth is not null || _pendingRemember is not null || _pendingEnterWorld is not null;

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height)
    {
        const float panelW = 500f;
        float quickResumeH = _remembered is not null ? 50f : 0f;
        float panelH = 408f + quickResumeH + (this.StatusMessage.Length > 0 ? 48f : 0f);
        float px = MathF.Floor((width - panelW) * 0.5f);
        float py = PanelTop(height, panelH);
        _card = new RectangleF(px, py, panelW, panelH);

        float fx = px + 32f;
        float fw = panelW - 64f;
        float y = py + 76f;
        if (_remembered is not null)
        {
            float forgetW = 128f;
            _continueButton.Bounds = new RectangleF(fx, y, fw - forgetW - 10f, 38f);
            _forgetButton.Bounds = new RectangleF(fx + fw - forgetW, y, forgetW, 38f);
            y += quickResumeH;
        }
        else
        {
            _continueButton.Bounds = default;
            _forgetButton.Bounds = default;
        }

        _usernameField.Bounds = new RectangleF(fx, y + 8f, fw, 38f);
        _passwordField.Bounds = new RectangleF(fx, y + 96f, fw, 38f);
        _rememberBox.Bounds = new RectangleF(fx, y + 164f, fw, 38f);
        _submitButton.Bounds = new RectangleF(fx, y + 226f, fw, 42f);
        float halfW = MathF.Floor((fw - 12f) * 0.5f);
        _backButton.Bounds = new RectangleF(fx, y + 280f, halfW, 34f);
        _registerButton.Bounds = new RectangleF(fx + halfW + 12f, y + 280f, fw - halfW - 12f, 34f);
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
        bool busy = this.Busy;
        bool leftDown = mouse.IsButtonDown(MouseButton.Left);
        bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
        Vector2 mousePos = this.PointerPosition(in mouse);

        if (kb.IsKeyPressed(Key.Escape) && !busy)
        {
            ChangeTo(context, () => new ServerSelectScene(this.Flow));
            return;
        }

        if (kb.IsKeyPressed(Key.Tab))
        {
            _form.Tab(reverse: kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight));
        }

        if (!busy && kb.IsKeyPressed(Key.Space))
        {
            if (_form.Focus == LoginFocus.RememberMe)
            {
                _rememberBox.IsChecked = !_rememberBox.IsChecked;
            }
            else if (_form.Focus == LoginFocus.ShowPassword)
            {
                _passwordField.ToggleReveal();
            }
        }

        if (!busy && leftPressed)
        {
            if (_passwordField.RevealBounds.Contains(mousePos))
            {
                _passwordField.ToggleReveal();
                _form.Focus = LoginFocus.Password;
            }
            else if (_usernameField.Bounds.Contains(mousePos))
            {
                _form.Focus = LoginFocus.Username;
            }
            else if (_passwordField.Bounds.Contains(mousePos))
            {
                _form.Focus = LoginFocus.Password;
            }
        }

        if (!busy && _rememberBox.Update(mousePos, leftPressed, dt))
        {
            _form.Focus = LoginFocus.RememberMe;
        }

        this.SyncFocus();
        _usernameField.Update(dt, mousePos, leftPressed: false);
        _passwordField.Update(dt, mousePos, leftPressed: false);
        this.RefreshFeedback();

        _continueButton.IsEnabled = !busy;
        _continueButton.IsBusy = busy && _tokenLoginAttempted;
        _forgetButton.IsEnabled = !busy;
        _submitButton.IsBusy = busy && !_tokenLoginAttempted;
        _registerButton.IsEnabled = !busy;
        _backButton.IsEnabled = !busy;
        if (_remembered is { } rememberedAccount)
        {
            if (_continueButton.Update(mousePos, leftDown, leftPressed, dt))
            {
                _tokenLoginAttempted = true;
                this.SetStatus(GameText.Format("login.status.continuing", new TextArg("name", rememberedAccount.Username)), isError: false);
                _pendingAuth = this.Flow.Session.LoginWithTokenAsync(rememberedAccount.ServerHost, rememberedAccount.ServerPort, rememberedAccount.Token);
                return;
            }

            if (_forgetButton.Update(mousePos, leftDown, leftPressed, dt))
            {
                _pendingRevoke = this.Flow.ForgetAsync(rememberedAccount);
                _remembered = null;
                this.SetStatus(GameText.Get("login.status.logged_out"), isError: false);
                return;
            }
        }

        if (_backButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            ChangeTo(context, () => new ServerSelectScene(this.Flow));
            return;
        }

        if (_registerButton.Update(mousePos, leftDown, leftPressed, dt))
        {
            ChangeTo(context, () => new RegisterScene(this.Flow));
            return;
        }

        bool clicked = _submitButton.Update(mousePos, leftDown, leftPressed, dt);
        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        bool spaceOnSubmit = kb.IsKeyPressed(Key.Space) && _form.Focus == LoginFocus.Submit;
        if (busy)
        {
            return;
        }

        if (clicked || spaceOnSubmit || (enter && _form.Enter() == FormEnterOutcome.Submit))
        {
            this.BeginLogin();
        }

        this.SyncFocus();
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (_remembered is not null)
        {
            _continueButton.DrawSkin(spriteBatch, skin);
            _forgetButton.DrawSkin(spriteBatch, skin);
        }

        _usernameField.DrawSkin(spriteBatch, skin);
        _passwordField.DrawSkin(spriteBatch, skin);
        _rememberBox.DrawSkin(spriteBatch, skin);
        _submitButton.DrawSkin(spriteBatch, skin);
        _registerButton.DrawSkin(spriteBatch, skin);
        _backButton.DrawSkin(spriteBatch, skin);
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        if (_remembered is not null)
        {
            _continueButton.DrawOverlay(geometry);
            _forgetButton.DrawOverlay(geometry);
        }

        _usernameField.DrawCursorGeometry(geometry, font);
        _passwordField.DrawCursorGeometry(geometry, font);
        if (_form.Focus == LoginFocus.ShowPassword)
        {
            RectangleF eye = _passwordField.RevealBounds;
            MenuButton.DrawFocusRing(geometry, new RectangleF(eye.X + 3f, eye.Y + 3f, eye.Width - 6f, eye.Height - 6f), this.Elapsed);
        }

        _rememberBox.DrawGeometry(geometry);
        _submitButton.DrawOverlay(geometry);
        _registerButton.DrawOverlay(geometry);
        _backButton.DrawOverlay(geometry);
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (_remembered is not null)
        {
            _continueButton.DrawText(spriteBatch, font);
            _forgetButton.DrawText(spriteBatch, font);
        }

        _usernameField.DrawText(spriteBatch, font);
        _passwordField.DrawText(spriteBatch, font);
        _rememberBox.DrawText(spriteBatch, font);
        _submitButton.DrawText(spriteBatch, font);
        _registerButton.DrawText(spriteBatch, font);
        _backButton.DrawText(spriteBatch, font);
    }

    /// <inheritdoc/>
    protected override void OnCharacter(char ch)
    {
        if (this.Busy)
        {
            return;
        }

        _ = _usernameField.AppendChar(ch);
        _ = _passwordField.AppendChar(ch);
    }

    /// <inheritdoc/>
    protected override void OnBackspace()
    {
        _usernameField.Backspace();
        _passwordField.Backspace();
    }

    private void SyncFocus()
    {
        _usernameField.IsFocused = _form.Focus == LoginFocus.Username;
        _passwordField.IsFocused = _form.Focus == LoginFocus.Password;
        _rememberBox.IsFocused = _form.Focus == LoginFocus.RememberMe;
        _submitButton.IsFocused = _form.Focus == LoginFocus.Submit;
    }

    /// <summary>Copies the fields into the form and shows each field's current error (or the caps-lock warning).</summary>
    private void RefreshFeedback()
    {
        _form.Username = _usernameField.Text;
        _form.Password = _passwordField.Text;
        _passwordField.IsCapsLockOn = this.CapsLock.IsOn;
        SetError(_usernameField, _form.VisibleUsernameError());
        SetError(_passwordField, _form.VisiblePasswordError());
    }

    private static void SetError(MenuTextField field, string? errorKey) =>
        field.SetFeedback(errorKey is null ? FieldFeedback.None : FieldFeedback.Error, errorKey is null ? string.Empty : GameText.Get(errorKey));

    private void BeginLogin()
    {
        _form.Username = _usernameField.Text;
        _form.Password = _passwordField.Text;
        _form.RememberMe = _rememberBox.IsChecked;
        _form.MarkSubmitAttempted();
        this.RefreshFeedback();
        if (_form.Validate() is { } errorKey)
        {
            // The fields already say what is wrong; a banner would repeat it.
            this.SetStatus(_form.IsShownInline(errorKey) ? string.Empty : GameText.Get(errorKey), isError: true);
            _form.Focus = _form.VisibleUsernameError() is not null ? LoginFocus.Username : LoginFocus.Password;
            this.SyncFocus();
            return;
        }

        GameServer server = this.Flow.SelectedServer;
        _signedInUser = _form.Username.Trim();
        _signedInServer = server;
        _tokenLoginAttempted = false;
        this.SetStatus(GameText.Get("login.status.signing_in"), isError: false);
        _pendingAuth = this.SignInAsync(server, _signedInUser, _form.Password, _form.RememberMe);
    }

    /// <summary>
    /// Signs in. Without "Remember me", any previously remembered account for this server is forgotten first.
    /// </summary>
    private async Task<AuthenticationOutcome> SignInAsync(GameServer server, string username, string password, bool remember)
    {
        if (!remember && this.Flow.Accounts.LoadForServer(server.Host, server.Port) is { } prior)
        {
            await this.Flow.ForgetAsync(prior).ConfigureAwait(false);
        }

        return await this.Flow.Session.LoginAsync(server.Host, server.Port, username, password).ConfigureAwait(false);
    }

    /// <summary>Finishes sign-in and the remember-me step; returns whether the scene changed.</summary>
    private bool CompletePending(SceneContext context)
    {
        if (_pendingRevoke is { IsCompleted: true } revoke)
        {
            if (revoke.Exception is { } ex)
            {
                _ = ex;
            }

            _pendingRevoke = null;
        }

        if (_pendingAuth is { IsCompleted: true } auth)
        {
            _pendingAuth = null;
            bool wasTokenAttempt = _tokenLoginAttempted;
            _tokenLoginAttempted = false;
            AuthenticationOutcome result;
            try
            {
                result = auth.GetAwaiter().GetResult();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Console.Error.WriteLine($"[Auth] Sign-in failed: {ex.Message}");
                this.SetStatus(GameText.Get("login.status.auth_error"), isError: true);
                return false;
            }

            if (!result.Succeeded)
            {
                if (wasTokenAttempt && _remembered is { } badToken && result.CredentialsRejected)
                {
                    this.Flow.Accounts.Clear(badToken.ServerHost, badToken.ServerPort);
                    _remembered = null;
                    this.SetStatus(GameText.Get("login.status.remembered_expired"), isError: true);
                    return false;
                }

                this.SetStatus(result.Message, isError: true);
                return false;
            }

            if (wasTokenAttempt)
            {
                this.SetStatus(GameText.Get("login.status.entering_world"), isError: false);
                _pendingEnterWorld = this.Flow.EnterWorldWithProfileAsync();
                return false;
            }

            // The password was needed only for this sign-in; clear the field and hide it again.
            _passwordField.Text = string.Empty;
            _passwordField.IsRevealed = false;
            _form.Password = string.Empty;
            if (!_form.RememberMe)
            {
                this.SetStatus(GameText.Get("login.status.entering_world"), isError: false);
                _pendingEnterWorld = this.Flow.EnterWorldWithProfileAsync();
                return false;
            }

            _pendingRemember = this.Flow.RememberAsync(_signedInUser, _signedInServer);
        }

        if (_pendingRemember is { IsCompleted: true } remember)
        {
            _pendingRemember = null;
            try
            {
                if (!remember.GetAwaiter().GetResult())
                {
                    Console.Error.WriteLine("[Auth] The server did not issue a remember-me token.");
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Signed in all the same; the player is asked for the password next time.
                Console.Error.WriteLine($"[Auth] Could not remember the sign-in: {ex.Message}");
            }

            this.SetStatus(GameText.Get("login.status.entering_world"), isError: false);
            _pendingEnterWorld = this.Flow.EnterWorldWithProfileAsync();
            return false;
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

                _ = this.Flow.Session.LogoutAsync();
                this.SetStatus(msg, isError: true);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Console.Error.WriteLine($"[Auth] World entry failed: {ex.Message}");
                _ = this.Flow.Session.LogoutAsync();
                this.SetStatus(GameText.Get("login.status.auth_error"), isError: true);
            }
        }

        return false;
    }
}
