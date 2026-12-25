// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu.Joining;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Joining;

/// <summary>Sign in and register: registering adds the confirm field, the strength meter and its own words.</summary>
internal sealed class SignInJoinCard : JoinCard
{
    private readonly CachedText _strengthText = new();

    public SignInJoinCard(JoinState state, JoinCardFrame frame)
        : base(state, frame)
    {
    }

    public MenuTextField PasswordField { get; } = SecretField(GameText.Get("login.field.password"), GameText.Get("login.hint.password"));

    public MenuTextField ConfirmField { get; } = SecretField(GameText.Get("login.field.confirm"), string.Empty);

    public MenuCheckbox RememberBox { get; } = new(GameText.Get("login.remember_me"))
    {
        IsChecked = true,
        Note = GameText.Get("login.remember_note"),
    };

    public RememberedAccountRow RememberedRow { get; } = new();

    public IdentityStrip Identity { get; } = new();

    private bool Registers => this.State.Display.Step == ServerJoinMode.Register;

    public override string Title => GameText.Get(this.Registers ? "server_join.register_header" : "server_join.login_header");

    public override float ContentHeight =>
        (this.State.OtherAccount is null ? 0f : RememberedAccountRow.Height) + (this.Registers ? 340f : 252f);

    public override ServerJoinEntry Entry =>
        new(this.State.Name, this.PasswordField.Text, this.ConfirmField.Text, this.RememberBox.IsChecked);

    public override void Place(float panelX, float x, float y, float width)
    {
        if (this.State.OtherAccount is null)
        {
            this.RememberedRow.Clear();
        }
        else
        {
            this.RememberedRow.Place(x, y, width);
            y += RememberedAccountRow.Height;
        }

        this.Identity.Place(x, y, width);
        y += 66f;
        this.PasswordField.Bounds = new RectangleF(x, y, width, 38f);
        this.ConfirmField.Bounds = default;
        if (this.Registers)
        {
            y += 88f;
            this.ConfirmField.Bounds = new RectangleF(x, y, width, 38f);
        }

        y += 64f;
        this.RememberBox.Bounds = new RectangleF(x, y, width, 40f);
        y += 54f;
        float half = MathF.Floor((width - 12f) * 0.5f);
        this.Frame.PrimaryButton.Bounds = new RectangleF(x + half + 12f, y, width - half - 12f, 40f);
        this.Frame.BackButton.Bounds = new RectangleF(x, y, half, 40f);
    }

    public override void Open()
    {
        this.Frame.PrimaryButton.Text = GameText.Get(this.Registers ? "server_join.register_enter" : "server_join.login_enter");
        if (this.State.Remembered is { } account)
        {
            this.RememberedRow.ContinueButton.Text = GameText.Format("login.continue_as", new TextArg("name", account.Username));
        }
    }

    /// <summary>Empties both passwords and hides them again.</summary>
    public void ClearSecrets()
    {
        this.PasswordField.Text = string.Empty;
        this.ConfirmField.Text = string.Empty;
        this.PasswordField.IsRevealed = false;
        this.ConfirmField.IsRevealed = false;
    }

    public override void SyncFocus()
    {
        base.SyncFocus();
        ServerJoinFocus focus = this.Form.Focus;
        this.PasswordField.IsFocused = focus == ServerJoinFocus.Password;
        this.ConfirmField.IsFocused = this.Registers && focus == ServerJoinFocus.Confirm;
        this.RememberBox.IsFocused = focus == ServerJoinFocus.RememberMe;
        this.Identity.SyncFocus(focus);
        this.RememberedRow.SyncFocus(focus);
    }

    public override JoinCardAction Update(in JoinCardInput input)
    {
        bool busy = this.State.Busy;
        if (!busy && this.PressFocused(in input))
        {
            return JoinCardAction.None;
        }

        this.PressPointed(in input, busy);
        this.SyncFocus();
        this.PasswordField.Update(input.Dt, input.Pointer, leftPressed: false);
        if (this.Registers)
        {
            this.ConfirmField.Update(input.Dt, input.Pointer, leftPressed: false);
        }

        this.Refresh(input.CapsLockOn);
        JoinCardAction asked = this.Identity.Update(in input, this.Form.Focus, busy);
        if (asked == JoinCardAction.None && this.State.OtherAccount is not null)
        {
            asked = this.RememberedRow.Update(in input, this.Form.Focus, busy, this.State.InFlight == JoinInFlight.ContinueAs);
        }

        return asked == JoinCardAction.None ? this.Send(in input, busy) : asked;
    }

    public override void Refresh(bool capsLockOn)
    {
        string password = this.PasswordField.Text;
        this.PasswordField.IsCapsLockOn = capsLockOn;
        this.ConfirmField.IsCapsLockOn = capsLockOn;
        if (this.Form.VisiblePasswordError(password) is { } passwordError)
        {
            this.PasswordField.SetFeedback(FieldFeedback.Error, GameText.Get(passwordError));
        }
        else if (this.Registers && password.Length > 0)
        {
            string word = GameText.Get(PasswordStrength.LabelKey(PasswordStrength.Evaluate(password, this.State.Name)));
            this.PasswordField.SetFeedback(FieldFeedback.Hint, _strengthText.Format("login.strength.label", new TextArg("level", word)));
        }
        else
        {
            this.PasswordField.SetFeedback(FieldFeedback.None, string.Empty);
        }

        if (!this.Registers)
        {
            return;
        }

        string confirm = this.ConfirmField.Text;
        if (this.Form.VisibleConfirmError(password, confirm) is { } confirmError)
        {
            this.ConfirmField.SetFeedback(FieldFeedback.Error, GameText.Get(confirmError));
        }
        else
        {
            this.ConfirmField.SetFeedback(
                ServerJoinForm.PasswordsMatch(password, confirm) ? FieldFeedback.Success : FieldFeedback.None,
                GameText.Get("login.passwords_match"));
        }
    }

    public override void Type(char ch)
    {
        _ = this.PasswordField.AppendChar(ch);
        if (this.Registers)
        {
            _ = this.ConfirmField.AppendChar(ch);
        }
    }

    public override void Backspace()
    {
        this.PasswordField.Backspace();
        if (this.Registers)
        {
            this.ConfirmField.Backspace();
        }
    }

    public override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (this.State.OtherAccount is not null)
        {
            this.RememberedRow.DrawSkins(spriteBatch, skin);
        }

        this.Identity.DrawSkins(spriteBatch, skin);
        this.PasswordField.DrawSkin(spriteBatch, skin);
        if (this.Registers)
        {
            this.ConfirmField.DrawSkin(spriteBatch, skin);
        }

        this.RememberBox.DrawSkin(spriteBatch, skin);
        this.Frame.PrimaryButton.DrawSkin(spriteBatch, skin);
    }

    public override void DrawGeometry(GeometryBatch geometry, BitmapFont font, float elapsed)
    {
        if (this.State.OtherAccount is not null)
        {
            this.RememberedRow.DrawGeometry(geometry);
        }

        this.Identity.DrawGeometry(geometry);
        this.PasswordField.DrawCursorGeometry(geometry, font);
        if (this.Registers)
        {
            this.ConfirmField.DrawCursorGeometry(geometry, font);
            if (this.ShowsMeter())
            {
                PasswordStrengthMeter.Draw(
                    geometry, this.PasswordField.Bounds, PasswordStrength.Evaluate(this.PasswordField.Text, this.State.Name));
            }
        }

        this.DrawRevealFocusRing(geometry, elapsed);
        this.RememberBox.DrawGeometry(geometry);
        this.Frame.PrimaryButton.DrawOverlay(geometry);
    }

    public override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (this.State.OtherAccount is not null)
        {
            this.RememberedRow.DrawTexts(spriteBatch, font);
        }

        string subtitle = this.Registers ? "server_join.register_subtitle" : "server_join.login_subtitle";
        this.Identity.DrawTexts(spriteBatch, font, subtitle, this.State.Name);
        this.PasswordField.DrawText(spriteBatch, font);
        if (this.Registers)
        {
            this.ConfirmField.DrawText(spriteBatch, font);
        }

        this.RememberBox.DrawText(spriteBatch, font);
        this.Frame.PrimaryButton.DrawText(spriteBatch, font);
    }

    private static MenuTextField SecretField(string label, string placeholder) =>
        new(label, placeholder, string.Empty, isPassword: true, maxLength: PasswordRules.MaxLength)
        {
            Icon = MenuFieldIcon.Lock,
            CapsLockMessage = GameText.Get("login.caps_lock_on"),
        };

    // Enter or Space on "Remember me" or the eye. Returns whether the eye took the frame.
    private bool PressFocused(in JoinCardInput input)
    {
        if (!input.Activate)
        {
            return false;
        }

        if (this.Form.Focus == ServerJoinFocus.RememberMe && input.Space)
        {
            this.RememberBox.IsChecked = !this.RememberBox.IsChecked;
        }
        else if (this.Form.Focus == ServerJoinFocus.ShowPassword)
        {
            this.ToggleReveal();
            return true;
        }

        return false;
    }

    private void PressPointed(in JoinCardInput input, bool busy)
    {
        if (busy)
        {
            return;
        }

        if (input.LeftPressed)
        {
            if (this.PasswordField.RevealBounds.Contains(input.Pointer))
            {
                this.ToggleReveal();
                this.Form.Focus = ServerJoinFocus.Password;
            }
            else if (this.Registers && this.ConfirmField.RevealBounds.Contains(input.Pointer))
            {
                this.ToggleReveal();
                this.Form.Focus = ServerJoinFocus.Confirm;
            }
            else if (this.PasswordField.Bounds.Contains(input.Pointer))
            {
                this.Form.Focus = ServerJoinFocus.Password;
            }
            else if (this.Registers && this.ConfirmField.Bounds.Contains(input.Pointer))
            {
                this.Form.Focus = ServerJoinFocus.Confirm;
            }
        }

        if (this.RememberBox.Update(input.Pointer, input.LeftPressed, input.Dt))
        {
            this.Form.Focus = ServerJoinFocus.RememberMe;
        }
    }

    private JoinCardAction Send(in JoinCardInput input, bool busy)
    {
        MenuButton primary = this.Frame.PrimaryButton;
        primary.IsEnabled = !busy;
        primary.IsBusy = busy && this.State.InFlight != JoinInFlight.ContinueAs;
        bool clicked = primary.Update(input.Pointer, input.LeftDown, input.LeftPressed, input.Dt);
        if (busy)
        {
            return JoinCardAction.None;
        }

        if (clicked || (input.Space && this.Form.Focus == ServerJoinFocus.Submit) ||
            (input.Enter && this.Form.Enter(this.ConfirmField.Text) == FormEnterOutcome.Submit))
        {
            return JoinCardAction.Submit;
        }

        this.SyncFocus();
        return JoinCardAction.None;
    }

    private void ToggleReveal()
    {
        this.PasswordField.ToggleReveal();
        if (this.Registers)
        {
            this.ConfirmField.IsRevealed = this.PasswordField.IsRevealed;
        }
    }

    private bool ShowsMeter() => this.PasswordField.Length > 0 && this.PasswordField.Feedback != FieldFeedback.Error
        && !this.PasswordField.ShowsCapsLockWarning;

    private void DrawRevealFocusRing(GeometryBatch geometry, float elapsed)
    {
        if (this.Form.Focus == ServerJoinFocus.ShowPassword)
        {
            RectangleF eye = this.PasswordField.RevealBounds;
            MenuButton.DrawFocusRing(geometry, new RectangleF(eye.X + 3f, eye.Y + 3f, eye.Width - 6f, eye.Height - 6f), elapsed);
        }
    }
}
