// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity;
using System;
using Carbon.Desktop.Ui.Menu.Widgets;

namespace Carbon.Desktop.Ui.Menu.Forms;

/// <summary>
/// Pure form state and "reward early, punish late" validation rules for in-world multiplayer
/// profile authentication (ADR-075): Register, Login, and Change Name.
/// </summary>
internal sealed class ServerJoinForm
{
    public static readonly ServerJoinFocus[] LoginTabOrder =
    [
        ServerJoinFocus.Password,
        ServerJoinFocus.ShowPassword,
        ServerJoinFocus.RememberMe,
        ServerJoinFocus.Submit,
    ];

    public static readonly ServerJoinFocus[] RegisterTabOrder =
    [
        ServerJoinFocus.Password,
        ServerJoinFocus.ShowPassword,
        ServerJoinFocus.Confirm,
        ServerJoinFocus.RememberMe,
        ServerJoinFocus.Submit,
    ];

    public static readonly ServerJoinFocus[] ChangeNameTabOrder =
    [
        ServerJoinFocus.Name,
        ServerJoinFocus.Submit,
    ];

    private ServerJoinMode _mode = ServerJoinMode.Connecting;
    private ServerJoinFocus _focus = ServerJoinFocus.Password;
    private bool _nameTouched;
    private bool _passwordTouched;
    private bool _confirmTouched;

    public ServerJoinMode Mode => _mode;

    public string ProfileName { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string Confirm { get; set; } = string.Empty;

    public bool RememberMe { get; set; } = true;

    public bool SubmitAttempted { get; private set; }

    public ServerJoinFocus Focus
    {
        get => _focus;
        set
        {
            if (value != _focus)
            {
                this.Blur(_focus);
                _focus = value;
            }
        }
    }

    public PasswordStrengthLevel Strength => PasswordStrength.Evaluate(this.Password, this.ProfileName);

    public bool PasswordsMatch => this.Confirm.Length > 0 && string.Equals(this.Password, this.Confirm, StringComparison.Ordinal);

    /// <summary>Switches mode and resets transient field validation and focus cleanly.</summary>
    public void ResetForMode(ServerJoinMode mode)
    {
        _mode = mode;
        this.SubmitAttempted = false;
        _nameTouched = false;
        _passwordTouched = false;
        _confirmTouched = false;
        _focus = mode == ServerJoinMode.ChangeName ? ServerJoinFocus.Name : ServerJoinFocus.Password;
    }

    /// <summary>Moves focus along the active mode's tab ring, wrapping around.</summary>
    public void Tab(bool reverse)
    {
        ServerJoinFocus[] ring = _mode switch
        {
            ServerJoinMode.Register => RegisterTabOrder,
            ServerJoinMode.Login => LoginTabOrder,
            ServerJoinMode.Connecting or ServerJoinMode.ChangeName or ServerJoinMode.EnteringWorld or ServerJoinMode.Error or _ => ChangeNameTabOrder,
        };
        this.Focus = FocusRing.Next(ring, this.Focus, reverse);
    }

    /// <summary>Moves to the confirm password box in Register mode when still empty; otherwise submits.</summary>
    public FormEnterOutcome Enter()
    {
        if (_mode == ServerJoinMode.Register &&
            this.Focus is ServerJoinFocus.Password or ServerJoinFocus.ShowPassword &&
            this.Confirm.Length == 0)
        {
            this.Focus = ServerJoinFocus.Confirm;
            return FormEnterOutcome.MovedFocus;
        }

        return FormEnterOutcome.Submit;
    }

    public void MarkSubmitAttempted() => this.SubmitAttempted = true;

    public string? VisibleNameError()
    {
        if (_mode != ServerJoinMode.ChangeName)
        {
            return null;
        }

        string trimmed = this.ProfileName.Trim();
        if (trimmed.Length == 0 && !this.SubmitAttempted)
        {
            return null;
        }

        return _nameTouched || this.SubmitAttempted ? AccountRules.CharacterNameError(trimmed) : null;
    }

    public string? VisiblePasswordError()
    {
        if (_mode == ServerJoinMode.Login)
        {
            if (this.Password.Length == 0)
            {
                return this.SubmitAttempted ? "login.error.password_required" : null;
            }

            return this.Password.Length > PasswordRules.MaxLength && (_passwordTouched || this.SubmitAttempted)
                ? "login.error.password_length"
                : null;
        }

        if (_mode == ServerJoinMode.Register)
        {
            if (this.Password.Length == 0 && !this.SubmitAttempted)
            {
                return null;
            }

            return _passwordTouched || this.SubmitAttempted ? RegisterPasswordError(this.Password) : null;
        }

        return null;
    }

    public string? VisibleConfirmError()
    {
        if (_mode != ServerJoinMode.Register)
        {
            return null;
        }

        if (this.Confirm.Length == 0)
        {
            return this.SubmitAttempted && this.Password.Length > 0 ? "login.error.confirm_required" : null;
        }

        if (string.Equals(this.Password, this.Confirm, StringComparison.Ordinal))
        {
            return null;
        }

        bool stillTyping = this.Password.StartsWith(this.Confirm, StringComparison.Ordinal) && !_confirmTouched && !this.SubmitAttempted;
        return stillTyping ? null : "login.error.password_mismatch";
    }

    public string? Validate() => _mode switch
    {
        ServerJoinMode.Login => this.ValidateLogin(),
        ServerJoinMode.Register => this.ValidateRegister(),
        ServerJoinMode.ChangeName => AccountRules.CharacterNameError(this.ProfileName.Trim()),
        ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld or ServerJoinMode.Error or _ => null,
    };

    private string? ValidateLogin()
    {
        if (this.Password.Length == 0)
        {
            return "auth.credentials_required";
        }

        return this.Password.Length > PasswordRules.MaxLength ? "login.error.password_length" : null;
    }

    private string? ValidateRegister()
    {
        if (RegisterPasswordError(this.Password) is { } pwdError)
        {
            return pwdError;
        }

        return string.Equals(this.Password, this.Confirm, StringComparison.Ordinal)
            ? null
            : "login.error.password_mismatch";
    }

    private static string? RegisterPasswordError(string password) =>
        password.Length is < PasswordRules.MinLength or > PasswordRules.MaxLength
            ? "login.error.password_length"
            : null;

    private void Blur(ServerJoinFocus left)
    {
        switch (left)
        {
            case ServerJoinFocus.Name:
                _nameTouched = true;
                break;
            case ServerJoinFocus.Password:
                _passwordTouched = true;
                break;
            case ServerJoinFocus.Confirm:
                _confirmTouched = true;
                break;
            case ServerJoinFocus.ShowPassword:
            case ServerJoinFocus.RememberMe:
            case ServerJoinFocus.Submit:
            case ServerJoinFocus.ChangeName:
            case ServerJoinFocus.Continue:
            case ServerJoinFocus.Forget:
            case ServerJoinFocus.Back:
            default:
                break;
        }
    }
}
