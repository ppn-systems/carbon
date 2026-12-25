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

/// <summary>"Change Name": the hero's name, when it has to be or is wanted another.</summary>
internal sealed class ChangeNameJoinCard : JoinCard
{
    private RectangleF _subtitle;

    public ChangeNameJoinCard(JoinState state, JoinCardFrame frame)
        : base(state, frame)
    {
    }

    public MenuTextField NameField { get; } = new(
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

    public override string Title => GameText.Get("server_join.change_name_header");

    public override float ContentHeight => 190f;

    public override ServerJoinEntry Entry => new(this.NameField.Text, string.Empty, string.Empty, RememberMe: false);

    public override void Place(float panelX, float x, float y, float width)
    {
        _subtitle = new RectangleF(x, y, width, 22f);
        this.NameField.Bounds = new RectangleF(x, y + 50f, width, 38f);
        float half = MathF.Floor((width - 12f) * 0.5f);
        this.Frame.PrimaryButton.Bounds = new RectangleF(x, y + 122f, half, 40f);
        this.Frame.BackButton.Bounds = new RectangleF(x + half + 12f, y + 122f, width - half - 12f, 40f);
    }

    public override void Open() => this.Frame.PrimaryButton.Text = GameText.Get("server_join.continue_name");

    public override void SyncFocus()
    {
        base.SyncFocus();
        this.NameField.IsFocused = this.Form.Focus == ServerJoinFocus.Name;
    }

    public override JoinCardAction Update(in JoinCardInput input)
    {
        bool busy = this.State.Busy;
        if (!busy && input.LeftPressed && this.NameField.Bounds.Contains(input.Pointer))
        {
            this.Form.Focus = ServerJoinFocus.Name;
        }

        this.SyncFocus();
        this.NameField.Update(input.Dt, input.Pointer, leftPressed: false);
        this.Refresh(input.CapsLockOn);

        MenuButton primary = this.Frame.PrimaryButton;
        primary.IsEnabled = !busy;
        primary.IsBusy = busy;
        bool clicked = primary.Update(input.Pointer, input.LeftDown, input.LeftPressed, input.Dt);
        if (busy)
        {
            return JoinCardAction.None;
        }

        if (clicked || (input.Space && this.Form.Focus == ServerJoinFocus.Submit) ||
            (input.Enter && this.Form.Enter(string.Empty) == FormEnterOutcome.Submit))
        {
            return JoinCardAction.Submit;
        }

        this.SyncFocus();
        return JoinCardAction.None;
    }

    public override void Refresh(bool capsLockOn)
    {
        string name = this.NameField.Text;
        if (this.Form.VisibleNameError(name) is { } error)
        {
            this.NameField.SetFeedback(FieldFeedback.Error, GameText.Get(error));
        }
        else
        {
            this.NameField.SetFeedback(CharacterNameRules.IsValid(name.Trim()) ? FieldFeedback.Success : FieldFeedback.None, string.Empty);
        }
    }

    public override void Type(char ch) => _ = this.NameField.AppendChar(ch);

    public override void Backspace() => this.NameField.Backspace();

    public override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        this.NameField.DrawSkin(spriteBatch, skin);
        this.Frame.PrimaryButton.DrawSkin(spriteBatch, skin);
    }

    public override void DrawGeometry(GeometryBatch geometry, BitmapFont font, float elapsed)
    {
        this.NameField.DrawCursorGeometry(geometry, font);
        this.Frame.PrimaryButton.DrawOverlay(geometry);
    }

    public override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        UiText.DrawCenteredText(
            spriteBatch, font, GameText.Get("server_join.change_name_subtitle"), in _subtitle, UiPalette.TextMuted, UiPalette.TextOutline, 0.92f);
        this.NameField.DrawText(spriteBatch, font);
        this.Frame.PrimaryButton.DrawText(spriteBatch, font);
    }
}
