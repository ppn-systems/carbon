// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Identity.Passwords;

namespace Carbon.Desktop.Ui.Menu.Forms;

/// <summary>
/// The step, focus and "reward early, punish late" validation rules of in-world multiplayer profile authentication
/// (ADR-075): Register, Login, and Change Name. The typed values stay in their fields and are passed in.
/// </summary>
internal sealed class ServerJoinForm
{
    private ServerJoinMode _mode = ServerJoinMode.Connecting;
    private ServerJoinFocus _focus = ServerJoinFocus.Password;
    private bool _nameTouched;
    private bool _passwordTouched;
    private bool _confirmTouched;

    public ServerJoinMode Mode => _mode;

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

    /// <summary>Gets whether a confirmation has been typed that is the password.</summary>
    public static bool PasswordsMatch(string password, string confirm) =>
        confirm.Length > 0 && string.Equals(password, confirm, StringComparison.Ordinal);

    /// <summary>Switches mode and resets transient field validation and focus cleanly.</summary>
    public void ResetForMode(ServerJoinMode mode)
    {
        _mode = mode;
        this.SubmitAttempted = false;
        _nameTouched = false;
        _passwordTouched = false;
        _confirmTouched = false;
        _focus = mode switch
        {
            ServerJoinMode.ChangeName => ServerJoinFocus.Name,
            // Enter on a failed connection retries, so Retry has the focus when the card appears.
            ServerJoinMode.Error => ServerJoinFocus.Submit,
            ServerJoinMode.Connecting or ServerJoinMode.Register or ServerJoinMode.Login or ServerJoinMode.EnteringWorld or _ => ServerJoinFocus.Password,
        };
    }

    /// <summary>Moves to the confirm password box in Register mode when still empty; otherwise submits.</summary>
    public FormEnterOutcome Enter(string confirm)
    {
        if (_mode == ServerJoinMode.Register &&
            this.Focus is ServerJoinFocus.Password or ServerJoinFocus.ShowPassword &&
            confirm.Length == 0)
        {
            this.Focus = ServerJoinFocus.Confirm;
            return FormEnterOutcome.MovedFocus;
        }

        return FormEnterOutcome.Submit;
    }

    public void MarkSubmitAttempted() => this.SubmitAttempted = true;

    public string? VisibleNameError(string name)
    {
        if (_mode != ServerJoinMode.ChangeName)
        {
            return null;
        }

        string trimmed = name.Trim();
        if (trimmed.Length == 0 && !this.SubmitAttempted)
        {
            return null;
        }

        return _nameTouched || this.SubmitAttempted ? AccountRules.CharacterNameError(trimmed) : null;
    }

    public string? VisiblePasswordError(string password)
    {
        if (_mode == ServerJoinMode.Login)
        {
            if (password.Length == 0)
            {
                return this.SubmitAttempted ? "login.error.password_required" : null;
            }

            return password.Length > PasswordRules.MaxLength && (_passwordTouched || this.SubmitAttempted)
                ? "login.error.password_length"
                : null;
        }

        if (_mode == ServerJoinMode.Register)
        {
            if (password.Length == 0 && !this.SubmitAttempted)
            {
                return null;
            }

            return _passwordTouched || this.SubmitAttempted ? RegisterPasswordError(password) : null;
        }

        return null;
    }

    public string? VisibleConfirmError(string password, string confirm)
    {
        if (_mode != ServerJoinMode.Register)
        {
            return null;
        }

        if (confirm.Length == 0)
        {
            return this.SubmitAttempted && password.Length > 0 ? "login.error.confirm_required" : null;
        }

        if (string.Equals(password, confirm, StringComparison.Ordinal))
        {
            return null;
        }

        bool stillTyping = password.StartsWith(confirm, StringComparison.Ordinal) && !_confirmTouched && !this.SubmitAttempted;
        return stillTyping ? null : "login.error.password_mismatch";
    }

    /// <summary>Returns what keeps <paramref name="entry"/> from being sent, or <see langword="null"/>.</summary>
    public string? Validate(in ServerJoinEntry entry) => _mode switch
    {
        ServerJoinMode.Login => ValidateLogin(entry.Password),
        ServerJoinMode.Register => ValidateRegister(entry.Password, entry.Confirm),
        ServerJoinMode.ChangeName => AccountRules.CharacterNameError(entry.Name.Trim()),
        ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld or ServerJoinMode.Error or _ => null,
    };

    /// <summary>Puts the focus on the field that keeps a refused <paramref name="entry"/> from being sent.</summary>
    public void FocusRefused(in ServerJoinEntry entry) =>
        this.Focus = _mode == ServerJoinMode.ChangeName ? ServerJoinFocus.Name
            : this.VisiblePasswordError(entry.Password) is not null ? ServerJoinFocus.Password
            : ServerJoinFocus.Confirm;

    private static string? ValidateLogin(string password)
    {
        if (password.Length == 0)
        {
            return "auth.credentials_required";
        }

        return password.Length > PasswordRules.MaxLength ? "login.error.password_length" : null;
    }

    private static string? ValidateRegister(string password, string confirm)
    {
        if (RegisterPasswordError(password) is { } pwdError)
        {
            return pwdError;
        }

        return string.Equals(password, confirm, StringComparison.Ordinal)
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
