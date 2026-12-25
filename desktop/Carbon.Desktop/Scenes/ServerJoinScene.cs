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
/// Change Name dialog directly over the title scene.
/// </summary>
internal sealed class ServerJoinScene : MenuScene
{
    private static readonly ColorRgba s_backdropScrim = new(6, 10, 18, 96);

    // Tab order of each card. ServerJoinForm owns the order of the fields alone; these add the buttons around them.
    private static readonly ServerJoinFocus[] s_loginRing =
    [
        ServerJoinFocus.Password, ServerJoinFocus.ShowPassword, ServerJoinFocus.RememberMe,
        ServerJoinFocus.Submit, ServerJoinFocus.Back, ServerJoinFocus.ChangeName,
    ];
    private static readonly ServerJoinFocus[] s_loginRememberedRing = [.. s_loginRing, ServerJoinFocus.Continue, ServerJoinFocus.Forget];
    private static readonly ServerJoinFocus[] s_registerRing =
    [
        ServerJoinFocus.Password, ServerJoinFocus.ShowPassword, ServerJoinFocus.Confirm, ServerJoinFocus.RememberMe,
        ServerJoinFocus.Submit, ServerJoinFocus.Back, ServerJoinFocus.ChangeName,
    ];
    private static readonly ServerJoinFocus[] s_registerRememberedRing = [.. s_registerRing, ServerJoinFocus.Continue, ServerJoinFocus.Forget];
    private static readonly ServerJoinFocus[] s_changeNameRing = [ServerJoinFocus.Name, ServerJoinFocus.Submit, ServerJoinFocus.Back];
    private static readonly ServerJoinFocus[] s_errorRing = [ServerJoinFocus.Submit, ServerJoinFocus.Back];
    private static readonly ServerJoinFocus[] s_waitingRing = [ServerJoinFocus.Back];

    private readonly ServerJoinForm _form = new();
    private readonly ServerJoinView _view;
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
    private Task? _pendingLeave;
    private bool _signedIn;
    private string? _fileWarning;
    private string? _refusal;

    public ServerJoinScene(MenuFlow flow)
        : base(nameof(ServerJoinScene), flow, "server_join")
    {
        _server = flow.Target.SelectedServer;
        _remembered = flow.Accounts.LoadForServer(_server.Host, _server.Port);
        _view = new ServerJoinView(_form, _remembered);
    }

    internal ServerJoinMode Mode => _form.Mode;

    internal ServerJoinFocus Focus => _form.Focus;

    internal MenuTextField NameField => _view.NameField;

    internal MenuTextField PasswordField => _view.PasswordField;

    internal MenuTextField ConfirmField => _view.ConfirmField;

    internal RectangleF PrimaryButtonBounds => _view.PrimaryButton.Bounds;

    internal RectangleF BackButtonBounds => _view.BackButton.Bounds;

    internal Task PendingTask =>
        _pendingLeave ?? (Task?)_pendingStatus ?? _pendingAuth ?? _pendingRemember ?? _pendingEnterWorld ?? Task.CompletedTask;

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
        _fileWarning = this.Flow.Notice.Take();
        base.Enter(context);
        this.AttachSounds(_view.ContinueButton, _view.ForgetButton, _view.ChangeNameButton, _view.PrimaryButton, _view.BackButton);

        _server = this.Flow.Target.SelectedServer;
        UiSettings profile = this.Flow.LoadProfileSettings();
        _profileName = CharacterNameRules.IsValid(profile.CharacterName)
            ? profile.CharacterName
            : UiSettings.DefaultCharacterName;
        _remembered = this.Flow.Accounts.LoadForServer(_server.Host, _server.Port);
        if (_remembered is { } acc)
        {
            _view.ContinueButton.Text = GameText.Format("login.continue_as", new TextArg("name", acc.Username));
        }

        _view.ForgetButton.Text = GameText.Get("server_join.clear_saved");
        _view.ChangeNameButton.Text = GameText.Get("server_join.change_name");
        _view.BackButton.Text = GameText.Get("login.back");

        _autoTokenAttempted = false;
        _manualTokenAttempt = false;
        _canReturnFromChangeName = false;
        if (!this.Flow.Leaving.IsCompleted)
        {
            _form.ResetForMode(ServerJoinMode.Connecting);
            _busy = true;
            _pendingLeave = this.Flow.Leaving;
            return;
        }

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
    protected override RectangleF Layout(int width, int height) =>
        _view.Layout(width, height, this.StatusMessage.Length > 0, this.HasOtherRememberedAccount);

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin) => _view.DrawSkins(spriteBatch, skin);

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font) => _view.DrawGeometry(geometry, font, this.Elapsed);

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font) => _view.DrawTexts(spriteBatch, font, _server, _profileName);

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

        bool waiting = _form.Mode is ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld;
        if (kb.IsKeyPressed(Key.Escape) && (!busy || waiting))
        {
            this.HandleBack(context);
            return;
        }

        // Enter on a failed connection retries, so Retry has the focus when the card appears.
        if (_form.Mode == ServerJoinMode.Error && _form.Focus is not (ServerJoinFocus.Submit or ServerJoinFocus.Back))
        {
            _form.Focus = ServerJoinFocus.Submit;
        }

        if (kb.IsKeyPressed(Key.Tab) && (!busy || waiting))
        {
            _form.Focus = FocusRing.Next(this.TabRing(), _form.Focus, reverse: kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight));
        }

        bool enter = kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter);
        bool space = kb.IsKeyPressed(Key.Space);
        bool activate = enter || space;
        _view.SyncFocus();

        _view.BackButton.IsEnabled = !busy || waiting;
        if (_view.BackButton.Update(mousePos, leftDown, leftPressed, dt) ||
            (activate && _view.BackButton.IsEnabled && _form.Focus == ServerJoinFocus.Back))
        {
            this.HandleBack(context);
            return;
        }

        if (waiting)
        {
            return;
        }

        if (_form.Mode == ServerJoinMode.Error)
        {
            _view.PrimaryButton.IsEnabled = !busy;
            bool retry = activate && _form.Focus == ServerJoinFocus.Submit;
            if (!busy && (_view.PrimaryButton.Update(mousePos, leftDown, leftPressed, dt) || retry))
            {
                this.BeginInitialJoin();
            }

            return;
        }

        if (!busy && activate && _form.Mode is ServerJoinMode.Login or ServerJoinMode.Register)
        {
            if (_form.Focus == ServerJoinFocus.RememberMe && space)
            {
                _view.RememberBox.IsChecked = !_view.RememberBox.IsChecked;
            }
            else if (_form.Focus == ServerJoinFocus.ShowPassword)
            {
                _view.ToggleReveal();
                return;
            }
        }

        if (!busy && leftPressed)
        {
            if (_form.Mode is ServerJoinMode.Login or ServerJoinMode.Register)
            {
                if (_view.PasswordField.RevealBounds.Contains(mousePos))
                {
                    _view.ToggleReveal();
                    _form.Focus = ServerJoinFocus.Password;
                }
                else if (_form.Mode == ServerJoinMode.Register && _view.ConfirmField.RevealBounds.Contains(mousePos))
                {
                    _view.ToggleReveal();
                    _form.Focus = ServerJoinFocus.Confirm;
                }
                else if (_view.PasswordField.Bounds.Contains(mousePos))
                {
                    _form.Focus = ServerJoinFocus.Password;
                }
                else if (_form.Mode == ServerJoinMode.Register && _view.ConfirmField.Bounds.Contains(mousePos))
                {
                    _form.Focus = ServerJoinFocus.Confirm;
                }
            }
            else if (_form.Mode == ServerJoinMode.ChangeName && _view.NameField.Bounds.Contains(mousePos))
            {
                _form.Focus = ServerJoinFocus.Name;
            }
        }

        if (!busy && _form.Mode is ServerJoinMode.Login or ServerJoinMode.Register && _view.RememberBox.Update(mousePos, leftPressed, dt))
        {
            _form.Focus = ServerJoinFocus.RememberMe;
        }

        _view.SyncFocus();
        if (_form.Mode == ServerJoinMode.ChangeName)
        {
            _view.NameField.Update(dt, mousePos, leftPressed: false);
        }
        else
        {
            _view.PasswordField.Update(dt, mousePos, leftPressed: false);
            if (_form.Mode == ServerJoinMode.Register)
            {
                _view.ConfirmField.Update(dt, mousePos, leftPressed: false);
            }
        }

        _view.RefreshFeedback(_profileName, this.CapsLock.IsOn);

        if (_form.Mode is ServerJoinMode.Login or ServerJoinMode.Register)
        {
            _view.ChangeNameButton.IsEnabled = !busy;
            if (!busy && (_view.ChangeNameButton.Update(mousePos, leftDown, leftPressed, dt) || (activate && _form.Focus == ServerJoinFocus.ChangeName)))
            {
                this.OpenChangeName(canReturn: true, statusMessage: string.Empty, isError: false);
                return;
            }

            if (this.HasOtherRememberedAccount && _remembered is { } rememberedAccount)
            {
                _view.ContinueButton.IsEnabled = !busy;
                _view.ContinueButton.IsBusy = busy && _manualTokenAttempt;
                _view.ForgetButton.IsEnabled = !busy;
                if (!busy && (_view.ContinueButton.Update(mousePos, leftDown, leftPressed, dt) || (activate && _form.Focus == ServerJoinFocus.Continue)))
                {
                    this.BeginRememberedOtherLogin(rememberedAccount);
                    return;
                }

                if (!busy && (_view.ForgetButton.Update(mousePos, leftDown, leftPressed, dt) || (activate && _form.Focus == ServerJoinFocus.Forget)))
                {
                    _form.Focus = ServerJoinFocus.Password;
                    _pendingRevoke = this.Flow.SignIns.ForgetAsync(rememberedAccount);
                    if (this.Flow.Notice.Take() is { } notRemoved)
                    {
                        // Still in the file, so still offered.
                        this.SetStatus(notRemoved, isError: true);
                        return;
                    }

                    _remembered = null;
                    this.SetStatus(GameText.Get("login.status.logged_out"), isError: false);
                    return;
                }
            }
        }

        _view.PrimaryButton.IsEnabled = !busy;
        _view.PrimaryButton.IsBusy = busy && !_manualTokenAttempt;
        bool clicked = _view.PrimaryButton.Update(mousePos, leftDown, leftPressed, dt);
        bool spaceOnSubmit = space && _form.Focus == ServerJoinFocus.Submit;
        if (busy)
        {
            return;
        }

        if (clicked || spaceOnSubmit || (enter && _form.Enter() == FormEnterOutcome.Submit))
        {
            this.SubmitPrimary();
        }

        _view.SyncFocus();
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
            _ = _view.NameField.AppendChar(ch);
            return;
        }

        if (_form.Mode is ServerJoinMode.Login or ServerJoinMode.Register)
        {
            _ = _view.PasswordField.AppendChar(ch);
            if (_form.Mode == ServerJoinMode.Register)
            {
                _ = _view.ConfirmField.AppendChar(ch);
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
            _view.NameField.Backspace();
            return;
        }

        if (_form.Mode is ServerJoinMode.Login or ServerJoinMode.Register)
        {
            _view.PasswordField.Backspace();
            if (_form.Mode == ServerJoinMode.Register)
            {
                _view.ConfirmField.Backspace();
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

        if (IsDefaultName(_profileName))
        {
            this.AskForName();
            return;
        }

        this.BeginProfileProbe();
    }

    // Everybody starts with the same name: registering it, or being asked for its owner's password, helps nobody.
    private static bool IsDefaultName(string name) => string.Equals(name, UiSettings.DefaultCharacterName, StringComparison.OrdinalIgnoreCase);

    private void AskForName()
    {
        _busy = false;
        this.OpenChangeName(canReturn: false, GameText.Get("server_join.choose_name"), isError: true);
        _view.NameField.Text = string.Empty;
    }

    private ServerJoinFocus[] TabRing() => _form.Mode switch
    {
        ServerJoinMode.Login => this.HasOtherRememberedAccount ? s_loginRememberedRing : s_loginRing,
        ServerJoinMode.Register => this.HasOtherRememberedAccount ? s_registerRememberedRing : s_registerRing,
        ServerJoinMode.ChangeName => s_changeNameRing,
        ServerJoinMode.Error => s_errorRing,
        ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld or _ => s_waitingRing,
    };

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
        _view.NameField.Text = _profileName;
        _view.SyncFocus();
        this.SetStatus(statusMessage, isError);
    }

    private void HandleBack(SceneContext context)
    {
        if (_form.Mode == ServerJoinMode.ChangeName && _canReturnFromChangeName)
        {
            _form.ResetForMode(_modeBeforeChangeName);
            _view.SyncFocus();
            this.SetStatus(string.Empty, isError: false);
            return;
        }

        if (_cts.IsCancellationRequested)
        {
            return;
        }

        _cts.Cancel();
        Task? entering = (Task?)_pendingAuth ?? (Task?)_pendingRemember ?? _pendingEnterWorld;
        if (entering is not null || _signedIn)
        {
            this.Flow.EndSignIn(entering ?? Task.CompletedTask);
        }

        ChangeTo(context, () => new ServerSelectScene(this.Flow));
    }

    private void SubmitPrimary()
    {
        if (_form.Mode == ServerJoinMode.ChangeName)
        {
            _form.ProfileName = _view.NameField.Text;
            _form.MarkSubmitAttempted();
            _view.RefreshFeedback(_profileName, this.CapsLock.IsOn);
            if (_form.Validate() is { } nameErr)
            {
                this.SetStatus(GameText.Get(nameErr), isError: true);
                _form.Focus = ServerJoinFocus.Name;
                _view.SyncFocus();
                return;
            }

            string normalized = _view.NameField.Text.Trim();
            if (IsDefaultName(normalized))
            {
                this.AskForName();
                return;
            }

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
        _form.Password = _view.PasswordField.Text;
        _form.Confirm = _view.ConfirmField.Text;
        _form.RememberMe = _view.RememberBox.IsChecked;
        _form.MarkSubmitAttempted();
        _view.RefreshFeedback(_profileName, this.CapsLock.IsOn);
        if (_form.Validate() is { } errorKey)
        {
            this.SetStatus(GameText.Get(errorKey), isError: true);
            _form.Focus = _form.VisiblePasswordError() is not null
                ? ServerJoinFocus.Password
                : ServerJoinFocus.Confirm;
            _view.SyncFocus();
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
            _pendingAuth = this.Flow.Session.LoginAsync(_server.Host, _server.Port, _profileName, _form.Password, _cts.Token);
        }
    }

    private bool CompletePending(SceneContext context)
    {
        if (_pendingRevoke is { IsCompleted: true } revoke)
        {
            _ = revoke.Exception;
            _pendingRevoke = null;
        }

        // A screen already left acts on nothing that still arrives.
        if (_cts.IsCancellationRequested)
        {
            return false;
        }

        if (_pendingLeave is { IsCompleted: true })
        {
            _pendingLeave = null;
            this.BeginInitialJoin();
            return false;
        }

        if (_pendingStatus is { IsCompleted: true } statusTask)
        {
            _pendingStatus = null;
            _busy = false;
            string? refusal = _refusal;
            _refusal = null;
            if (statusTask.IsCanceled)
            {
                this.Fail(GameText.Get("auth.server_unreachable"));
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
                    _view.PasswordField.Text = string.Empty;
                    _view.ConfirmField.Text = string.Empty;
                    _view.PasswordField.IsRevealed = false;
                    _view.ConfirmField.IsRevealed = false;
                    _form.ResetForMode(ServerJoinMode.Register);
                    _view.SyncFocus();
                    this.ShowCardNotice(refusal);
                    return false;

                case ProfileAvailability.Registered:
                    _view.PasswordField.Text = string.Empty;
                    _view.ConfirmField.Text = string.Empty;
                    _view.PasswordField.IsRevealed = false;
                    _form.ResetForMode(ServerJoinMode.Login);
                    _view.SyncFocus();
                    this.ShowCardNotice(refusal);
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
                this.Fail(GameText.Get("login.status.auth_error"));
                return false;
            }

            AuthenticationOutcome result;
            try
            {
                result = authTask.GetAwaiter().GetResult();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                Console.Error.WriteLine($"[Auth] Sign-in failed: {ex.Message}");
                this.Fail(GameText.Get("login.status.auth_error"));
                if (wasAutoToken)
                {
                    this.BeginProfileProbe();
                }
                else if (wasManualToken)
                {
                    this.ProbeAfterRefusal(GameText.Get("login.status.auth_error"));
                }

                return false;
            }

            if (!result.Succeeded)
            {
                if ((wasAutoToken || wasManualToken) && _remembered is { } badToken && result.CredentialsRejected)
                {
                    // Not tried again on this visit, whether or not the file could be written.
                    _ = this.Flow.SignIns.TryClearRemembered(badToken);
                    _fileWarning = this.Flow.Notice.Take();
                    _remembered = null;
                    if (wasAutoToken)
                    {
                        this.BeginProfileProbe();
                        return false;
                    }

                    this.ProbeAfterRefusal(GameText.Get("login.status.remembered_expired"));
                    return false;
                }

                if (wasManualToken)
                {
                    this.ProbeAfterRefusal(SignInWording.Of(in result));
                    return false;
                }

                _busy = false;
                if (_form.Mode is ServerJoinMode.Connecting)
                {
                    this.Fail(SignInWording.Of(in result));
                    return false;
                }

                if (_form.Mode == ServerJoinMode.Register && result.Status == AuthenticationStatus.AccountExists)
                {
                    this.OpenChangeName(canReturn: false, GameText.Format("server_join.error.name_taken", new TextArg("name", _profileName)), isError: true);
                    return false;
                }

                this.SetStatus(SignInWording.Of(in result), isError: true);
                return false;
            }

            _signedIn = true;
            // A password sign-in without "Remember me" ends the stored one, now that the password has proven right.
            if (!wasAutoToken && !wasManualToken && _form.Mode == ServerJoinMode.Login && !_form.RememberMe)
            {
                _pendingRevoke = this.Flow.SignIns.ForgetSignInAsync(_server);
                _remembered = null;
            }

            _view.PasswordField.Text = string.Empty;
            _view.ConfirmField.Text = string.Empty;
            _view.PasswordField.IsRevealed = false;
            _view.ConfirmField.IsRevealed = false;
            _form.Password = string.Empty;
            _form.Confirm = string.Empty;

            if (wasAutoToken || wasManualToken || !_form.RememberMe)
            {
                this.StartWorldEntry();
                return false;
            }

            _pendingRemember = this.Flow.SignIns.RememberAsync(_profileName, _server);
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
                _ = this.Flow.Session.LogoutAsync();
                this.Fail(GameText.Get("login.status.auth_error"));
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

    // A failure with no card of its own gets the one with Retry and Back.
    private void Fail(string message)
    {
        _busy = false;
        if (_form.Mode is ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld)
        {
            _form.ResetForMode(ServerJoinMode.Error);
        }

        this.SetStatus(message, isError: true);
    }

    // "Continue as" changed the name, so the card for it (sign in or register) is asked of the server again.
    private void ProbeAfterRefusal(string refusal)
    {
        _refusal = refusal;
        this.BeginProfileProbe();
    }

    private void ShowCardNotice(string? refusal)
    {
        string? notice = refusal ?? _fileWarning;
        this.SetStatus(notice ?? string.Empty, isError: notice is not null);
    }

    private void StartWorldEntry()
    {
        _form.ResetForMode(ServerJoinMode.EnteringWorld);
        _busy = true;
        this.SetStatus(string.Empty, isError: false);
        _pendingEnterWorld = this.Flow.Hero.EnterAsync(_cts.Token);
    }
}
