// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
    public SignInJoinCard(JoinState state, JoinCardFrame frame)
        : base(state, frame) => this.Secrets = new SecretFields(state);

    public SecretFields Secrets { get; }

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
        new(this.State.Name, this.Secrets.Password.Text, this.Secrets.Confirm.Text, this.RememberBox.IsChecked);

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
        y = this.Secrets.Place(x, y, width);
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

    public override void SyncFocus()
    {
        base.SyncFocus();
        ServerJoinFocus focus = this.Form.Focus;
        this.Secrets.SyncFocus(focus);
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
        this.Secrets.Update(in input);
        this.Refresh(input.CapsLockOn);
        JoinCardAction asked = this.Identity.Update(in input, this.Form.Focus, busy);
        if (asked == JoinCardAction.None && this.State.OtherAccount is not null)
        {
            asked = this.RememberedRow.Update(in input, this.Form.Focus, busy, this.State.InFlight == JoinInFlight.ContinueAs);
        }

        return asked == JoinCardAction.None ? this.Send(in input, busy) : asked;
    }

    public override void Refresh(bool capsLockOn) => this.Secrets.Refresh(capsLockOn);

    public override void Type(char ch) => this.Secrets.Type(ch);

    public override void Backspace() => this.Secrets.Backspace();

    public override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (this.State.OtherAccount is not null)
        {
            this.RememberedRow.DrawSkins(spriteBatch, skin);
        }

        this.Identity.DrawSkins(spriteBatch, skin);
        this.Secrets.DrawSkins(spriteBatch, skin);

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
        this.Secrets.DrawGeometry(geometry, font, elapsed);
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
        this.Secrets.DrawTexts(spriteBatch, font);

        this.RememberBox.DrawText(spriteBatch, font);
        this.Frame.PrimaryButton.DrawText(spriteBatch, font);
    }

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
            this.Secrets.ToggleReveal();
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
            this.Secrets.Press(input.Pointer);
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
            (input.Enter && this.Form.Enter(this.Secrets.Confirm.Text) == FormEnterOutcome.Submit))
        {
            return JoinCardAction.Submit;
        }

        this.SyncFocus();
        return JoinCardAction.None;
    }
}
