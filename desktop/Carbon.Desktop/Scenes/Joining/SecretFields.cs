// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Menu.Joining;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Joining;

/// <summary>The password of a sign-in, with its confirmation and strength when registering, and the eye that reveals them.</summary>
internal sealed class SecretFields
{
    private readonly JoinState _state;
    private readonly CachedText _strengthText = new();

    public SecretFields(JoinState state) => _state = state ?? throw new ArgumentNullException(nameof(state));

    public MenuTextField Password { get; } = SecretField(GameText.Get("login.field.password"), GameText.Get("login.hint.password"));

    public MenuTextField Confirm { get; } = SecretField(GameText.Get("login.field.confirm"), string.Empty);

    private bool Registers => _state.Display.Step == ServerJoinMode.Register;

    private ServerJoinForm Form => _state.Display.Form;

    /// <summary>Places the fields from <paramref name="y"/> down and returns where the last one starts.</summary>
    public float Place(float x, float y, float width)
    {
        this.Password.Bounds = new RectangleF(x, y, width, 38f);
        this.Confirm.Bounds = default;
        if (this.Registers)
        {
            y += 88f;
            this.Confirm.Bounds = new RectangleF(x, y, width, 38f);
        }

        return y;
    }

    /// <summary>Empties both passwords and hides them again.</summary>
    public void Clear()
    {
        this.Password.Text = string.Empty;
        this.Confirm.Text = string.Empty;
        this.Password.IsRevealed = false;
        this.Confirm.IsRevealed = false;
    }

    public void SyncFocus(ServerJoinFocus focus)
    {
        this.Password.IsFocused = focus == ServerJoinFocus.Password;
        this.Confirm.IsFocused = this.Registers && focus == ServerJoinFocus.Confirm;
    }

    /// <summary>A click on an eye reveals; a click on an eye or a field focuses it.</summary>
    public void Press(Vector2 pointer)
    {
        if (this.Password.RevealBounds.Contains(pointer))
        {
            this.ToggleReveal();
            this.Form.Focus = ServerJoinFocus.Password;
        }
        else if (this.Registers && this.Confirm.RevealBounds.Contains(pointer))
        {
            this.ToggleReveal();
            this.Form.Focus = ServerJoinFocus.Confirm;
        }
        else if (this.Password.Bounds.Contains(pointer))
        {
            this.Form.Focus = ServerJoinFocus.Password;
        }
        else if (this.Registers && this.Confirm.Bounds.Contains(pointer))
        {
            this.Form.Focus = ServerJoinFocus.Confirm;
        }
    }

    public void ToggleReveal()
    {
        this.Password.ToggleReveal();
        if (this.Registers)
        {
            this.Confirm.IsRevealed = this.Password.IsRevealed;
        }
    }

    public void Update(in JoinCardInput input)
    {
        this.Password.Update(input.Dt, input.Pointer, leftPressed: false);
        if (this.Registers)
        {
            this.Confirm.Update(input.Dt, input.Pointer, leftPressed: false);
        }
    }

    public void Refresh(bool capsLockOn)
    {
        string password = this.Password.Text;
        this.Password.IsCapsLockOn = capsLockOn;
        this.Confirm.IsCapsLockOn = capsLockOn;
        if (this.Form.VisiblePasswordError(password) is { } passwordError)
        {
            this.Password.SetFeedback(FieldFeedback.Error, GameText.Get(passwordError));
        }
        else if (this.Registers && password.Length > 0)
        {
            string word = GameText.Get(PasswordStrength.LabelKey(PasswordStrength.Evaluate(password, _state.Name)));
            this.Password.SetFeedback(FieldFeedback.Hint, _strengthText.Format("login.strength.label", new TextArg("level", word)));
        }
        else
        {
            this.Password.SetFeedback(FieldFeedback.None, string.Empty);
        }

        if (!this.Registers)
        {
            return;
        }

        string confirm = this.Confirm.Text;
        if (this.Form.VisibleConfirmError(password, confirm) is { } confirmError)
        {
            this.Confirm.SetFeedback(FieldFeedback.Error, GameText.Get(confirmError));
        }
        else
        {
            this.Confirm.SetFeedback(
                ServerJoinForm.PasswordsMatch(password, confirm) ? FieldFeedback.Success : FieldFeedback.None,
                GameText.Get("login.passwords_match"));
        }
    }

    public void Type(char ch)
    {
        _ = this.Password.AppendChar(ch);
        if (this.Registers)
        {
            _ = this.Confirm.AppendChar(ch);
        }
    }

    public void Backspace()
    {
        this.Password.Backspace();
        if (this.Registers)
        {
            this.Confirm.Backspace();
        }
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        this.Password.DrawSkin(spriteBatch, skin);
        if (this.Registers)
        {
            this.Confirm.DrawSkin(spriteBatch, skin);
        }
    }

    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, float elapsed)
    {
        this.Password.DrawCursorGeometry(geometry, font);
        if (this.Registers)
        {
            this.Confirm.DrawCursorGeometry(geometry, font);
            if (this.ShowsMeter())
            {
                PasswordStrengthMeter.Draw(geometry, this.Password.Bounds, PasswordStrength.Evaluate(this.Password.Text, _state.Name));
            }
        }

        if (this.Form.Focus == ServerJoinFocus.ShowPassword)
        {
            RectangleF eye = this.Password.RevealBounds;
            MenuButton.DrawFocusRing(geometry, new RectangleF(eye.X + 3f, eye.Y + 3f, eye.Width - 6f, eye.Height - 6f), elapsed);
        }
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        this.Password.DrawText(spriteBatch, font);
        if (this.Registers)
        {
            this.Confirm.DrawText(spriteBatch, font);
        }
    }

    private static MenuTextField SecretField(string label, string placeholder) =>
        new(label, placeholder, string.Empty, isPassword: true, maxLength: PasswordRules.MaxLength)
        {
            Icon = MenuFieldIcon.Lock,
            CapsLockMessage = GameText.Get("login.caps_lock_on"),
        };

    private bool ShowsMeter() => this.Password.Length > 0 && this.Password.Feedback != FieldFeedback.Error
        && !this.Password.ShowsCapsLockWarning;
}
