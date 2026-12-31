// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Settings.Pages;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Nalix.Abstractions.Primitives;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The Account page of the Esc menu (ADR-127): the form's rules, its keyboard and what reaches the server.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    [Fact]
    public void AccountPage_ThreeFieldsAndEnter_SendsTheChangeAndWipesTheFields()
    {
        this.AnswerPasswordChange(new PasswordChangeOutcome(PasswordChangeCode.Ok));
        this.OpenAccountPage();

        this.FillAccount("old-secret", "new-secret", "new-secret");
        this.PressAndSettle(Key.Enter);

        _ = _session.Received(1).ChangePasswordAsync("old-secret", "new-secret", null, Arg.Any<CancellationToken>());
        SettingsAccountForm form = _scene.HudRenderer!.SettingsWindow.AccountForm;
        form.StatusKey.Should().Be("account.password_changed");
        form.IsError.Should().BeFalse();
        form.IsFocused.Should().BeFalse();
        form.RequestSignOutOthers().Should().BeFalse("the current password was wiped with the request");
        form.StatusKey.Should().Be("account.fill_current");
    }

    [Theory]
    [InlineData("", "new-secret", "new-secret", "account.fill_current")]
    [InlineData("old-secret", "12345", "12345", "account.invalid_new")]
    [InlineData("old-secret", "new-secret", "new-secreT", "account.mismatch")]
    [InlineData("old-secret", "old-secret", "old-secret", "account.same_password")]
    public void AccountPage_ARefusedChange_SendsNothingAndSaysWhy(string current, string next, string repeat, string status)
    {
        this.OpenAccountPage();
        this.FillAccount(current, next, repeat);

        this.ClickAccount(SettingsAccountForm.StopRect(this.AccountOrigin().X, this.AccountOrigin().Y, 3));

        _scene.HudRenderer!.SettingsWindow.AccountForm.StatusKey.Should().Be(status);
        _scene.HudRenderer!.SettingsWindow.AccountForm.IsError.Should().BeTrue();
        _ = _session.DidNotReceiveWithAnyArgs().ChangePasswordAsync(default!, default!, default, default);
    }

    [Fact]
    public void AccountPage_SignOutOtherDevices_SendsAnEmptyNewPasswordAndAsksOnceAtATime()
    {
        TaskCompletionSource<PasswordChangeOutcome> answer = new();
        _session.ChangePasswordAsync(default!, default!, default, default).ReturnsForAnyArgs(answer.Task);
        this.OpenAccountPage();
        (float ox, float oy) = this.AccountOrigin();
        this.FillAccount("old-secret", string.Empty, string.Empty);

        this.ClickAccount(SettingsAccountForm.StopRect(ox, oy, 4));
        this.ClickAccount(SettingsAccountForm.StopRect(ox, oy, 4));

        _ = _session.Received(1).ChangePasswordAsync("old-secret", string.Empty, null, Arg.Any<CancellationToken>());
        _scene.HudRenderer!.SettingsWindow.AccountForm.IsBusy.Should().BeTrue();

        answer.SetResult(new PasswordChangeOutcome(PasswordChangeCode.WrongPassword));
        SpinWait.SpinUntil(
            () =>
            {
                this.Frame(); // the answer comes back on a pool thread
                return !_scene.HudRenderer!.SettingsWindow.AccountForm.IsBusy;
            },
            Eventually.Limit);

        _scene.HudRenderer!.SettingsWindow.AccountForm.IsBusy.Should().BeFalse();
        _scene.HudRenderer!.SettingsWindow.AccountForm.StatusKey.Should().Be("account.wrong_password");
    }

    [Fact]
    public void AccountPage_ARememberedAccount_KeepsTheNewToken()
    {
        RememberedAccount saved = new("kestrel", "127.0.0.1", 7777, new Bytes32(new byte[32]), ManualClock.DefaultStart.AddDays(7));
        byte[] fresh = new byte[32];
        fresh[0] = 7;
        RememberTokenGrant grant = new(new Bytes32(fresh), ManualClock.DefaultStart.AddDays(30));
        _flow.Servers.Accounts.LoadForServer("127.0.0.1", 7777).Returns(saved);
        this.AnswerPasswordChange(new PasswordChangeOutcome(PasswordChangeCode.Ok, grant));
        this.OpenAccountPage();

        this.FillAccount("old-secret", "new-secret", "new-secret");
        this.PressAndSettle(Key.Enter);

        _ = _session.Received(1).ChangePasswordAsync("old-secret", "new-secret", "kestrel", Arg.Any<CancellationToken>());
        _flow.Servers.Accounts.Received(1).Save(saved with { Token = grant.Token, ExpiresAtUtc = grant.ExpiresAtUtc });
    }

    [Fact]
    public void AccountPage_TypingAndEscape_KeepsHotkeysOffThenForgetsThePasswords()
    {
        this.OpenAccountPage();
        (float ox, float oy) = this.AccountOrigin();
        this.ClickAccount(SettingsAccountForm.StopRect(ox, oy, 0));

        this.Press(Key.E);
        this.Release();
        _scene.HudRenderer!.SettingsWindow.IsOpen.Should().BeTrue("a letter typed into a field is not a hotkey");
        this.Hud.IsCapturingText.Should().BeTrue();
        this.TypeText("secret");

        this.Press(Key.Escape);
        this.Release();

        this.Hud.IsCapturingText.Should().BeFalse();
        _scene.HudRenderer!.SettingsWindow.AccountForm.RequestSignOutOthers().Should().BeFalse();
        _scene.HudRenderer!.SettingsWindow.AccountForm.StatusKey.Should().Be("account.fill_current");
    }

    [Fact]
    public void AccountPage_ClosingTheMenu_ForgetsThePasswords()
    {
        this.OpenAccountPage();
        this.FillAccount("old-secret", "new-secret", "new-secret");

        _scene.HudRenderer!.State.Windows.Close(_scene.HudRenderer!.SettingsWindow);

        _scene.HudRenderer!.SettingsWindow.AccountForm.RequestSignOutOthers().Should().BeFalse();
    }

    [Theory]
    [InlineData("death")]
    [InlineData("another window")]
    [InlineData("settings closed")]
    [InlineData("page")]
    public void AccountPage_LeftAnyWay_KeepsNoTypedPasswordAndNoFocus(string way)
    {
        this.OpenAccountPage();
        (float ox, float oy) = this.AccountOrigin();
        this.FillAccount("old-secret", "new-secret", "new-secret");
        this.ClickAccount(SettingsAccountForm.StopRect(ox, oy, 2));
        _scene.HudRenderer!.SettingsWindow.AccountForm.IsFocused.Should().BeTrue();

        switch (way)
        {
            case "death":
                _scene.HudRenderer!.State.Windows.CloseAll();
                break;
            case "another window":
                _scene.HudRenderer!.State.Windows.Open(_scene.HudRenderer!.ForgeWindow);
                break;
            case "settings closed":
                _scene.HudRenderer!.State.Windows.Close(_scene.HudRenderer!.SettingsWindow);
                break;
            default:
                this.ClickAccount(SettingsModalLayout.GetDoneButtonRect(ox, oy, SettingsModalLayout.OptionsPanelW, SettingsPage.Account));
                break;
        }

        _scene.HudRenderer!.SettingsWindow.AccountForm.IsFocused.Should().BeFalse();
        _scene.HudRenderer!.SettingsWindow.AccountForm.RequestSignOutOthers().Should().BeFalse("the current password is gone");
        _scene.HudRenderer!.SettingsWindow.AccountForm.StatusKey.Should().Be("account.fill_current");
    }

    [Fact]
    public void EscMenu_Singleplayer_HasNoAccountPage()
    {
        this.Hud.IsOwnWorld = true;
        this.Press(Key.Escape);
        this.Release();

        this.ClickAccount(SettingsRects.MenuAccount(1280, 720));

        _scene.HudRenderer!.SettingsWindow.Widget.CurrentPage.Should().NotBe(SettingsPage.Account);
    }

    private void AnswerPasswordChange(PasswordChangeOutcome outcome) =>
        _session.ChangePasswordAsync(default!, default!, default, default).ReturnsForAnyArgs(Task.FromResult(outcome));

    private void OpenAccountPage()
    {
        this.Press(Key.Escape);
        this.Release();
        this.ClickAccount(SettingsRects.MenuAccount(1280, 720));
        _scene.HudRenderer!.SettingsWindow.Widget.CurrentPage.Should().Be(SettingsPage.Account);
    }

    private (float X, float Y) AccountOrigin()
    {
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Account, 1280, 720);
        return (ox, oy);
    }

    private void ClickAccount(RectangleF rect)
    {
        this.Click(MouseButton.Left, new Vector2(rect.X + 8f, rect.Y + (rect.Height * 0.5f)));
        this.Release();
    }

    private void FillAccount(string current, string next, string repeat)
    {
        (float ox, float oy) = this.AccountOrigin();
        string[] values = [current, next, repeat];
        for (int i = 0; i < values.Length; i++)
        {
            this.ClickAccount(SettingsAccountForm.StopRect(ox, oy, i));
            this.TypeText(values[i]);
        }
    }

    private void TypeText(string text)
    {
        foreach (char ch in text)
        {
            _input.CharacterReceived += Raise.Event<Action<char>>(ch);
        }
    }

    private void Release()
    {
        _keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
        _mouse = new MouseSnapshot(_mouse.Position, _mouse.Position, Vector2.Zero, new bool[8], new bool[8]);
        this.Frame();
    }
}
