// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes;

/// <summary>The sign-in card of <see cref="ServerJoinScene"/>: its controls, layout and three drawing passes for each mode.</summary>
internal sealed class ServerJoinView
{
    private const int MeterSteps = 4;

    private readonly MenuTextField _nameField;
    private readonly MenuTextField _passwordField;
    private readonly MenuTextField _confirmField;
    private readonly MenuCheckbox _rememberBox;
    private readonly MenuButton _continueButton;
    private readonly MenuButton _forgetButton = new(GameText.Get("server_join.clear_saved"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _changeNameButton = new(GameText.Get("server_join.change_name"), MenuButtonStyle.NeutralSlate);
    private readonly MenuButton _primaryButton = new(GameText.Get("server_join.login_enter"), MenuButtonStyle.SecondaryEmerald);
    private readonly MenuButton _backButton = new(GameText.Get("login.back"), MenuButtonStyle.NeutralSlate);
    private readonly CachedText _identityText = new();
    private readonly CachedText _strengthText = new();
    private readonly ServerJoinForm _form;

    private RectangleF _card;
    private RectangleF _serverRect;
    private RectangleF _rememberedDivider;
    private RectangleF _identityInset;
    private RectangleF _subtitleRect;
    private bool _hasOtherRememberedAccount; // as of the last layout, which the menu runs before it draws

    public ServerJoinView(ServerJoinForm form, RememberedAccount? remembered)
    {
        _form = form;
        _nameField = new MenuTextField(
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
        _passwordField = new MenuTextField(
            GameText.Get("login.field.password"),
            GameText.Get("login.hint.password"),
            string.Empty,
            isPassword: true,
            maxLength: AccountRules.MaxPassword)
        {
            Icon = MenuFieldIcon.Lock,
            CapsLockMessage = GameText.Get("login.caps_lock_on"),
        };
        _confirmField = new MenuTextField(
            GameText.Get("login.field.confirm"),
            string.Empty,
            string.Empty,
            isPassword: true,
            maxLength: AccountRules.MaxPassword)
        {
            Icon = MenuFieldIcon.Lock,
            CapsLockMessage = GameText.Get("login.caps_lock_on"),
        };
        _rememberBox = new MenuCheckbox(GameText.Get("login.remember_me"))
        {
            IsChecked = true,
            Note = GameText.Get("login.remember_note"),
        };

        _continueButton = new MenuButton(
            remembered is { } acc
                ? GameText.Format("login.continue_as", new TextArg("name", acc.Username))
                : GameText.Get("login.continue"),
            MenuButtonStyle.SecondaryEmerald);
    }

    public MenuTextField NameField => _nameField;

    public MenuTextField PasswordField => _passwordField;

    public MenuTextField ConfirmField => _confirmField;

    public MenuCheckbox RememberBox => _rememberBox;

    public MenuButton ContinueButton => _continueButton;

    public MenuButton ForgetButton => _forgetButton;

    public MenuButton ChangeNameButton => _changeNameButton;

    public MenuButton PrimaryButton => _primaryButton;

    public MenuButton BackButton => _backButton;

    public RectangleF Layout(int width, int height, bool hasStatus, bool hasOtherRememberedAccount)
    {
        const float panelW = 480f;
        const float padX = 32f;
        float fw = panelW - (padX * 2f);
        _hasOtherRememberedAccount = hasOtherRememberedAccount;
        float statusReserve = hasStatus ? 50f : 18f;

        float contentH = this.ComputeContentHeight();
        float panelH = 72f + contentH + statusReserve;
        float px = MathF.Floor((width - panelW) * 0.5f);
        float py = MathF.Max(16f, MathF.Floor((height - panelH) * 0.5f));
        _card = new RectangleF(px, py, panelW, panelH);

        float fx = px + padX;
        float y = py + 72f;
        _serverRect = new RectangleF(fx, y, fw, 20f);
        y += 28f;

        _continueButton.Bounds = default;
        _forgetButton.Bounds = default;
        _rememberedDivider = default;
        _changeNameButton.Bounds = default;
        _identityInset = default;
        _subtitleRect = default;
        _nameField.Bounds = default;
        _passwordField.Bounds = default;
        _confirmField.Bounds = default;
        _rememberBox.Bounds = default;

        switch (_form.Mode)
        {
            case ServerJoinMode.Connecting:
            case ServerJoinMode.EnteringWorld:
                _subtitleRect = new RectangleF(fx, y + 6f, fw, 24f);
                _primaryButton.Bounds = default;
                _backButton.Bounds = new RectangleF(MathF.Floor(px + ((panelW - 180f) * 0.5f)), y + 48f, 180f, 38f);
                break;

            case ServerJoinMode.Error:
                _subtitleRect = new RectangleF(fx, y + 6f, fw, 24f);
                float halfErrW = MathF.Floor((fw - 12f) * 0.5f);
                _primaryButton.Text = GameText.Get("server_join.retry");
                _primaryButton.Bounds = new RectangleF(fx, y + 48f, halfErrW, 40f);
                _backButton.Bounds = new RectangleF(fx + halfErrW + 12f, y + 48f, fw - halfErrW - 12f, 40f);
                break;

            case ServerJoinMode.ChangeName:
                _subtitleRect = new RectangleF(fx, y, fw, 22f);
                y += 50f;
                _nameField.Bounds = new RectangleF(fx, y, fw, 38f);
                y += 72f;
                float halfChangeW = MathF.Floor((fw - 12f) * 0.5f);
                _primaryButton.Text = GameText.Get("server_join.continue_name");
                _primaryButton.Bounds = new RectangleF(fx, y, halfChangeW, 40f);
                _backButton.Bounds = new RectangleF(fx + halfChangeW + 12f, y, fw - halfChangeW - 12f, 40f);
                break;

            case ServerJoinMode.Login:
                if (_hasOtherRememberedAccount)
                {
                    const float forgetW = 110f;
                    _continueButton.Bounds = new RectangleF(fx, y, fw - forgetW - 10f, 36f);
                    _forgetButton.Bounds = new RectangleF(fx + fw - forgetW, y, forgetW, 36f);
                    _rememberedDivider = new RectangleF(fx, _continueButton.Bounds.Bottom + 9f, fw, 1f);
                    y += 54f;
                }

                this.LayoutIdentityStrip(fx, fw, y);
                y += 66f;
                _passwordField.Bounds = new RectangleF(fx, y, fw, 38f);
                y += 64f;
                _rememberBox.Bounds = new RectangleF(fx, y, fw, 40f);
                y += 54f;
                this.LayoutFooterPair(fx, fw, y, GameText.Get("server_join.login_enter"));
                break;

            case ServerJoinMode.Register:
                if (_hasOtherRememberedAccount)
                {
                    const float forgetW = 110f;
                    _continueButton.Bounds = new RectangleF(fx, y, fw - forgetW - 10f, 36f);
                    _forgetButton.Bounds = new RectangleF(fx + fw - forgetW, y, forgetW, 36f);
                    _rememberedDivider = new RectangleF(fx, _continueButton.Bounds.Bottom + 9f, fw, 1f);
                    y += 54f;
                }

                this.LayoutIdentityStrip(fx, fw, y);
                y += 66f;
                _passwordField.Bounds = new RectangleF(fx, y, fw, 38f);
                y += 88f;
                _confirmField.Bounds = new RectangleF(fx, y, fw, 38f);
                y += 64f;
                _rememberBox.Bounds = new RectangleF(fx, y, fw, 40f);
                y += 54f;
                this.LayoutFooterPair(fx, fw, y, GameText.Get("server_join.register_enter"));
                break;

            default:
                break;
        }

        return _card;
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _backButton.DrawSkin(spriteBatch, skin);

        switch (_form.Mode)
        {
            case ServerJoinMode.Error:
                _primaryButton.DrawSkin(spriteBatch, skin);
                break;

            case ServerJoinMode.ChangeName:
                _nameField.DrawSkin(spriteBatch, skin);
                _primaryButton.DrawSkin(spriteBatch, skin);
                break;

            case ServerJoinMode.Login:
                if (_hasOtherRememberedAccount)
                {
                    _continueButton.DrawSkin(spriteBatch, skin);
                    _forgetButton.DrawSkin(spriteBatch, skin);
                }

                skin.DrawInset(spriteBatch, in _identityInset, UiPalette.SlotFill, UiPalette.BorderSubtle);
                _changeNameButton.DrawSkin(spriteBatch, skin);
                _passwordField.DrawSkin(spriteBatch, skin);
                _rememberBox.DrawSkin(spriteBatch, skin);
                _primaryButton.DrawSkin(spriteBatch, skin);
                break;

            case ServerJoinMode.Register:
                if (_hasOtherRememberedAccount)
                {
                    _continueButton.DrawSkin(spriteBatch, skin);
                    _forgetButton.DrawSkin(spriteBatch, skin);
                }

                skin.DrawInset(spriteBatch, in _identityInset, UiPalette.SlotFill, UiPalette.BorderSubtle);
                _changeNameButton.DrawSkin(spriteBatch, skin);
                _passwordField.DrawSkin(spriteBatch, skin);
                _confirmField.DrawSkin(spriteBatch, skin);
                _rememberBox.DrawSkin(spriteBatch, skin);
                _primaryButton.DrawSkin(spriteBatch, skin);
                break;

            case ServerJoinMode.Connecting:
            case ServerJoinMode.EnteringWorld:
            default:
                break;
        }
    }

    public void DrawGeometry(GeometryBatch geometry, BitmapFont font, float elapsed)
    {
        _backButton.DrawOverlay(geometry);

        switch (_form.Mode)
        {
            case ServerJoinMode.Error:
                _primaryButton.DrawOverlay(geometry);
                break;

            case ServerJoinMode.ChangeName:
                _nameField.DrawCursorGeometry(geometry, font);
                _primaryButton.DrawOverlay(geometry);
                break;

            case ServerJoinMode.Login:
                if (_hasOtherRememberedAccount)
                {
                    _continueButton.DrawOverlay(geometry);
                    _forgetButton.DrawOverlay(geometry);
                    geometry.FillRectangle(in _rememberedDivider, MenuPalette.Divider);
                }

                _changeNameButton.DrawOverlay(geometry);
                _passwordField.DrawCursorGeometry(geometry, font);
                this.DrawRevealFocusRing(geometry, elapsed);
                _rememberBox.DrawGeometry(geometry);
                _primaryButton.DrawOverlay(geometry);
                break;

            case ServerJoinMode.Register:
                if (_hasOtherRememberedAccount)
                {
                    _continueButton.DrawOverlay(geometry);
                    _forgetButton.DrawOverlay(geometry);
                    geometry.FillRectangle(in _rememberedDivider, MenuPalette.Divider);
                }

                _changeNameButton.DrawOverlay(geometry);
                _passwordField.DrawCursorGeometry(geometry, font);
                _confirmField.DrawCursorGeometry(geometry, font);
                if (this.ShowsMeter())
                {
                    DrawStrengthMeter(geometry, _passwordField.Bounds, _form.Strength);
                }

                this.DrawRevealFocusRing(geometry, elapsed);
                _rememberBox.DrawGeometry(geometry);
                _primaryButton.DrawOverlay(geometry);
                break;

            case ServerJoinMode.Connecting:
            case ServerJoinMode.EnteringWorld:
            default:
                break;
        }
    }

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, GameServer server, string profileName)
    {
        ColorRgba black = UiPalette.TextOutline;
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, ServerSelectScene.DisplayName(server), in _serverRect, UiPalette.TextMuted, black, 0.92f);

        _backButton.DrawText(spriteBatch, font);

        switch (_form.Mode)
        {
            case ServerJoinMode.Connecting:
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("server_join.connecting"), in _subtitleRect, UiPalette.TextWarm, black, 1f);
                break;

            case ServerJoinMode.EnteringWorld:
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("server_join.entering_world"), in _subtitleRect, UiPalette.TextWarm, black, 1f);
                break;

            case ServerJoinMode.Error:
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("server_join.error.connection_failed"), in _subtitleRect, MenuPalette.ErrorText, black, 1f);
                _primaryButton.DrawText(spriteBatch, font);
                break;

            case ServerJoinMode.ChangeName:
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get("server_join.change_name_subtitle"), in _subtitleRect, UiPalette.TextMuted, black, 0.92f);
                _nameField.DrawText(spriteBatch, font);
                _primaryButton.DrawText(spriteBatch, font);
                break;

            case ServerJoinMode.Login:
                this.DrawIdentityAndRememberedTexts(spriteBatch, font, "server_join.login_subtitle", profileName, black);
                _passwordField.DrawText(spriteBatch, font);
                _rememberBox.DrawText(spriteBatch, font);
                _primaryButton.DrawText(spriteBatch, font);
                break;

            case ServerJoinMode.Register:
                this.DrawIdentityAndRememberedTexts(spriteBatch, font, "server_join.register_subtitle", profileName, black);
                _passwordField.DrawText(spriteBatch, font);
                _confirmField.DrawText(spriteBatch, font);
                _rememberBox.DrawText(spriteBatch, font);
                _primaryButton.DrawText(spriteBatch, font);
                break;

            default:
                break;
        }
    }

    public void SyncFocus()
    {
        _nameField.IsFocused = _form.Mode == ServerJoinMode.ChangeName && _form.Focus == ServerJoinFocus.Name;
        _passwordField.IsFocused = _form.Mode is ServerJoinMode.Login or ServerJoinMode.Register && _form.Focus == ServerJoinFocus.Password;
        _confirmField.IsFocused = _form.Mode == ServerJoinMode.Register && _form.Focus == ServerJoinFocus.Confirm;
        _rememberBox.IsFocused = _form.Mode is ServerJoinMode.Login or ServerJoinMode.Register && _form.Focus == ServerJoinFocus.RememberMe;
        _primaryButton.IsFocused = _form.Focus == ServerJoinFocus.Submit;
        _changeNameButton.IsFocused = _form.Focus == ServerJoinFocus.ChangeName;
        _continueButton.IsFocused = _form.Focus == ServerJoinFocus.Continue;
        _forgetButton.IsFocused = _form.Focus == ServerJoinFocus.Forget;
        _backButton.IsFocused = _form.Focus == ServerJoinFocus.Back;
    }

    public void ToggleReveal()
    {
        _passwordField.ToggleReveal();
        if (_form.Mode == ServerJoinMode.Register)
        {
            _confirmField.IsRevealed = _passwordField.IsRevealed;
        }
    }

    public void RefreshFeedback(string profileName, bool capsLockOn)
    {
        _form.ProfileName = _form.Mode == ServerJoinMode.ChangeName ? _nameField.Text : profileName;
        _form.Password = _passwordField.Text;
        _form.Confirm = _confirmField.Text;
        _passwordField.IsCapsLockOn = capsLockOn;
        _confirmField.IsCapsLockOn = capsLockOn;

        if (_form.Mode == ServerJoinMode.ChangeName)
        {
            if (_form.VisibleNameError() is { } nameErr)
            {
                _nameField.SetFeedback(FieldFeedback.Error, GameText.Get(nameErr));
            }
            else
            {
                _nameField.SetFeedback(
                    CharacterNameRules.IsValid(_nameField.Text.Trim()) ? FieldFeedback.Success : FieldFeedback.None,
                    string.Empty);
            }

            return;
        }

        if (_form.VisiblePasswordError() is { } pwdError)
        {
            _passwordField.SetFeedback(FieldFeedback.Error, GameText.Get(pwdError));
        }
        else if (_form.Mode == ServerJoinMode.Register && _form.Password.Length > 0)
        {
            string word = GameText.Get(PasswordStrength.LabelKey(_form.Strength));
            _passwordField.SetFeedback(FieldFeedback.Hint, _strengthText.Format("login.strength.label", new TextArg("level", word)));
        }
        else
        {
            _passwordField.SetFeedback(FieldFeedback.None, string.Empty);
        }

        if (_form.Mode == ServerJoinMode.Register)
        {
            if (_form.VisibleConfirmError() is { } confirmError)
            {
                _confirmField.SetFeedback(FieldFeedback.Error, GameText.Get(confirmError));
            }
            else
            {
                _confirmField.SetFeedback(_form.PasswordsMatch ? FieldFeedback.Success : FieldFeedback.None, GameText.Get("login.passwords_match"));
            }
        }
    }

    private float ComputeContentHeight() => _form.Mode switch
    {
        ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld => 116f,
        ServerJoinMode.Error => 118f,
        ServerJoinMode.ChangeName => 190f,
        ServerJoinMode.Login => (_hasOtherRememberedAccount ? 54f : 0f) + 252f,
        ServerJoinMode.Register => (_hasOtherRememberedAccount ? 54f : 0f) + 340f,
        _ => 116f,
    };

    private void LayoutIdentityStrip(float fx, float fw, float y)
    {
        const float changeW = 104f;
        _identityInset = new RectangleF(fx, y, fw - changeW - 10f, 34f);
        _changeNameButton.Bounds = new RectangleF(fx + fw - changeW, y, changeW, 34f);
    }

    private void LayoutFooterPair(float fx, float fw, float y, string primaryLabel)
    {
        float halfW = MathF.Floor((fw - 12f) * 0.5f);
        _primaryButton.Text = primaryLabel;
        _primaryButton.Bounds = new RectangleF(fx + halfW + 12f, y, fw - halfW - 12f, 40f);
        _backButton.Bounds = new RectangleF(fx, y, halfW, 40f);
    }

    private void DrawIdentityAndRememberedTexts(SpriteBatch spriteBatch, BitmapFont font, string subtitleKey, string profileName, ColorRgba black)
    {
        if (_hasOtherRememberedAccount)
        {
            _continueButton.DrawText(spriteBatch, font);
            _forgetButton.DrawText(spriteBatch, font);
        }

        string identityLine = _identityText.Format(subtitleKey, new TextArg("name", profileName));
        NineSliceUiSkin.DrawTruncatedOutlinedString(
            spriteBatch,
            font,
            identityLine,
            new Vector2(_identityInset.X + 10f, _identityInset.Y + 8f),
            _identityInset.Width - 20f,
            UiPalette.TextWarm,
            black,
            1f);
        _changeNameButton.DrawText(spriteBatch, font);
    }

    private void DrawRevealFocusRing(GeometryBatch geometry, float elapsed)
    {
        if (_form.Focus == ServerJoinFocus.ShowPassword)
        {
            RectangleF eye = _passwordField.RevealBounds;
            MenuButton.DrawFocusRing(geometry, new RectangleF(eye.X + 3f, eye.Y + 3f, eye.Width - 6f, eye.Height - 6f), elapsed);
        }
    }

    private bool ShowsMeter() =>
        _passwordField.Length > 0 && _passwordField.Feedback != FieldFeedback.Error && !_passwordField.ShowsCapsLockWarning;

    private static void DrawStrengthMeter(GeometryBatch geometry, in RectangleF field, PasswordStrengthLevel level)
    {
        const float segW = 34f;
        const float gap = 4f;
        int lit = (int)level;
        ColorRgba color = level switch
        {
            PasswordStrengthLevel.TooShort or PasswordStrengthLevel.Weak => MenuPalette.ErrorText,
            PasswordStrengthLevel.Fair => MenuPalette.WarningText,
            PasswordStrengthLevel.Good or PasswordStrengthLevel.Strong => MenuPalette.SuccessText,
            _ => MenuPalette.SuccessText,
        };
        float x = field.Right - ((segW + gap) * MeterSteps) + gap;
        float y = field.Bottom + 10f;
        for (int i = 0; i < MeterSteps; i++)
        {
            geometry.FillRectangle(new RectangleF(x + (i * (segW + gap)), y, segW, 5f), i < lit ? color : MenuPalette.MeterTrack);
        }
    }
}
