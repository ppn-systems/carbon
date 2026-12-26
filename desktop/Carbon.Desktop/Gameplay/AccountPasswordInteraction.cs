// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;

namespace Carbon.Desktop.Gameplay;

/// <summary>Sends what the settings' Account page asks for and tells the player what came of it (ADR-127).</summary>
internal sealed class AccountPasswordInteraction(SettingsWindow window, Func<string, string, Task<PasswordChangeCode?>> send, Action<string, bool> notify)
{
    private Task<PasswordChangeCode?>? _pending;
    private bool _signOutOnly;

    public AccountPasswordInteraction(HudOverlayRenderer hud, MenuFlow flow)
        : this(
            hud.SettingsWindow,
            flow.SignIns.ChangePasswordAsync,
            (text, isError) => hud.PushNotification(text, isError ? NoticeTone.Warning : NoticeTone.Info))
    {
    }

    /// <summary>Runs once per frame: the keys of the form, a new request and the answer of the last one.</summary>
    public void Update(in DesktopInputFrame input, float dt)
    {
        SettingsAccountForm form = window.AccountForm;
        if (window.IsCapturingText)
        {
            form.Tick(dt);
            if (input.ChatTabPressed)
            {
                form.CycleFocus(input.ShiftHeld);
            }

            if (input.ConfirmPressed)
            {
                _ = form.Submit();
            }
        }

        this.Sync();
    }

    /// <summary>Sends a waiting request and reports a finished one.</summary>
    public void Sync()
    {
        SettingsAccountForm form = window.AccountForm;
        if (form.TryTakeRequest(out SettingsAccountRequest request))
        {
            _signOutOnly = request.NewPassword.Length == 0;
            _pending = send(request.CurrentPassword, request.NewPassword);
        }

        if (_pending is not { IsCompleted: true } done)
        {
            return;
        }

        _pending = null;
        PasswordChangeCode? code = done.IsCompletedSuccessfully ? done.Result : null;
        string key = StatusKey(code, _signOutOnly);
        bool isError = code != PasswordChangeCode.Ok;
        form.Complete(key, isError);
        if (!window.IsOpen)
        {
            notify(GameText.Get(key), isError);
        }
    }

    internal static string StatusKey(PasswordChangeCode? code, bool signOutOnly) => code switch
    {
        PasswordChangeCode.Ok => signOutOnly ? "account.others_signed_out" : "account.password_changed",
        PasswordChangeCode.WrongPassword => "account.wrong_password",
        PasswordChangeCode.InvalidNewPassword => "account.invalid_new",
        PasswordChangeCode.SamePassword => "account.same_password",
        PasswordChangeCode.TooManyTries => "account.too_many_tries",
        PasswordChangeCode.Unavailable => "account.unavailable",
        null or _ => "account.no_answer",
    };
}
