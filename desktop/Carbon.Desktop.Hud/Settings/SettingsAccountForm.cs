// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// The Account page of the settings (ADR-127): three masked fields, one request at a time and one line that says what came of it.
/// The passwords live only in the field buffers and are dropped when the page is left or the request is taken.
/// </summary>
public sealed class SettingsAccountForm
{
    private const int Current = 0;
    private const int New = 1;
    private const int Repeat = 2;
    /// <summary>The keyboard stops of the page before Done: the three fields and the two buttons.</summary>
    internal const int StopCount = 5;

    private readonly MenuTextField[] _fields =
    [
        new(string.Empty, string.Empty, isPassword: true, maxLength: PasswordRules.MaxLength),
        new(string.Empty, string.Empty, isPassword: true, maxLength: PasswordRules.MaxLength),
        new(string.Empty, string.Empty, isPassword: true, maxLength: PasswordRules.MaxLength),
    ];

    private SettingsAccountRequest? _request;

    /// <summary>Gets whether one of the fields has the keyboard.</summary>
    public bool IsFocused => _fields[Current].IsFocused || _fields[New].IsFocused || _fields[Repeat].IsFocused;

    /// <summary>Gets whether a request waits for its answer; the buttons do nothing meanwhile.</summary>
    public bool IsBusy { get; private set; }

    /// <summary>Gets the text key of the status line.</summary>
    public string StatusKey { get; private set; } = "account.hint";

    /// <summary>Gets whether the status line reports a refusal.</summary>
    public bool IsError { get; private set; }

    internal static RectangleF StopRect(float ox, float oy, int index) => index switch
    {
        < 3 => GetAccountFieldRect(ox, oy, index),
        3 => GetAccountChangeRect(ox, oy),
        _ => GetAccountSignOutOthersRect(ox, oy),
    };

    /// <summary>Takes the request a button left, once.</summary>
    public bool TryTakeRequest(out SettingsAccountRequest request)
    {
        request = _request.GetValueOrDefault();
        bool taken = _request.HasValue;
        _request = null;
        return taken;
    }

    /// <summary>Ends the pending request with what came of it.</summary>
    public void Complete(string statusKey, bool isError)
    {
        this.IsBusy = false;
        this.StatusKey = statusKey;
        this.IsError = isError;
    }

    /// <summary>
    /// Drops every typed password, the focus and the status line. A request already sent stays pending; one not yet
    /// taken is dropped with its passwords.
    /// </summary>
    public void Clear()
    {
        if (_request.HasValue)
        {
            _request = null;
            this.IsBusy = false;
        }

        foreach (MenuTextField field in _fields)
        {
            Wipe(field);
            field.IsFocused = false;
            field.IsRevealed = false;
        }

        this.StatusKey = this.IsBusy ? "account.working" : "account.hint";
        this.IsError = false;
    }

    /// <summary>Types into the focused field.</summary>
    public void AppendChar(char ch)
    {
        foreach (MenuTextField field in _fields)
        {
            _ = field.AppendChar(ch);
        }
    }

    /// <summary>Removes the last character of the focused field.</summary>
    public void Backspace()
    {
        foreach (MenuTextField field in _fields)
        {
            field.Backspace();
        }
    }

    /// <summary>Moves the keyboard to the next field, or the previous one; leaves the fields after the last one.</summary>
    public void CycleFocus(bool backwards)
    {
        for (int i = 0; i < _fields.Length; i++)
        {
            if (!_fields[i].IsFocused)
            {
                continue;
            }

            _fields[i].IsFocused = false;
            int next = backwards ? i - 1 : i + 1;
            if (next >= 0 && next < _fields.Length)
            {
                _fields[next].IsFocused = true;
            }

            return;
        }
    }

    /// <summary>Handles Enter in a field: the next field, or the change from the last one.</summary>
    /// <returns>Whether a request was made.</returns>
    public bool Submit()
    {
        if (_fields[Repeat].IsFocused)
        {
            return this.RequestChange();
        }

        this.CycleFocus(backwards: false);
        return false;
    }

    /// <summary>Asks for a password change when the fields allow one; otherwise the status line says why not.</summary>
    public bool RequestChange()
    {
        if (this.IsBusy)
        {
            return false;
        }

        string current = _fields[Current].Text;
        string next = _fields[New].Text;
        string? refusal =
            current.Length == 0 ? "account.fill_current" :
            !PasswordRules.IsAllowedLength(next) ? "account.invalid_new" :
            !string.Equals(next, _fields[Repeat].Text, StringComparison.Ordinal) ? "account.mismatch" :
            !PasswordRules.IsDifferent(current, next) ? "account.same_password" :
            null;
        return this.Request(refusal, current, next);
    }

    /// <summary>Asks to sign out other devices; needs only the current password.</summary>
    public bool RequestSignOutOthers()
    {
        if (this.IsBusy)
        {
            return false;
        }

        string current = _fields[Current].Text;
        return this.Request(current.Length == 0 ? "account.fill_current" : null, current, string.Empty);
    }

    internal void Tick(float dt)
    {
        foreach (MenuTextField field in _fields)
        {
            field.Update(dt, new Vector2(-1f, -1f), leftPressed: false);
        }
    }

    internal bool HandleClick(Vector2 mouse, float ox, float oy)
    {
        this.Layout(ox, oy);
        foreach (MenuTextField field in _fields)
        {
            if (field.RevealBounds.Contains(mouse))
            {
                field.ToggleReveal();
                return false;
            }

            field.IsFocused = field.Bounds.Contains(mouse);
        }

        if (GetAccountChangeRect(ox, oy).Contains(mouse))
        {
            return this.RequestChange();
        }

        return GetAccountSignOutOthersRect(ox, oy).Contains(mouse) && this.RequestSignOutOthers();
    }

    internal void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, float ox, float oy, Vector2? mouse)
    {
        this.Layout(ox, oy);
        foreach (MenuTextField field in _fields)
        {
            field.DrawSkin(spriteBatch, skin);
        }

        RectangleF change = GetAccountChangeRect(ox, oy);
        bool hoverChange = mouse.HasValue && change.Contains(mouse.Value);
        skin.DrawButton(spriteBatch, in change, hoverChange ? UiPalette.ConfirmHoverFill : UiPalette.ConfirmFill, UiPalette.ConfirmBorder);
        DrawButton(spriteBatch, skin, GetAccountSignOutOthersRect(ox, oy), mouse);
    }

    internal void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        foreach (MenuTextField field in _fields)
        {
            field.DrawCursorGeometry(geometry, font);
        }
    }

    internal void DrawText(SpriteBatch spriteBatch, BitmapFont font, float ox, float oy)
    {
        _fields[Current].Label = GameText.Get("account.current_password");
        _fields[New].Label = GameText.Get("account.new_password");
        _fields[Repeat].Label = GameText.Get("account.repeat_password");
        foreach (MenuTextField field in _fields)
        {
            field.DrawText(spriteBatch, font);
        }

        RectangleF change = GetAccountChangeRect(ox, oy);
        RectangleF others = GetAccountSignOutOthersRect(ox, oy);
        NineSliceUiSkin.DrawCenteredTruncatedText(
            spriteBatch, font, GameText.Get("account.change_password"), in change, change.Width - 16f, UiPalette.TextPrimary, UiPalette.TextOutline, 1f);
        NineSliceUiSkin.DrawCenteredTruncatedText(
            spriteBatch, font, GameText.Get("account.sign_out_others"), in others, others.Width - 16f, UiPalette.TextPrimary, UiPalette.TextOutline, 1f);
        RectangleF status = GetAccountStatusRect(ox, oy);
        NineSliceUiSkin.DrawCenteredTruncatedText(
            spriteBatch, font, GameText.Get(this.StatusKey), in status, status.Width, this.IsError ? MenuPalette.ErrorText : UiPalette.TextMuted,
            UiPalette.TextOutline, 1f);
    }

    private bool Request(string? refusal, string current, string next)
    {
        if (refusal is not null)
        {
            this.StatusKey = refusal;
            this.IsError = true;
            return false;
        }

        foreach (MenuTextField field in _fields)
        {
            Wipe(field);
            field.IsFocused = false;
        }

        _request = new SettingsAccountRequest(current, next);
        this.IsBusy = true;
        this.StatusKey = "account.working";
        this.IsError = false;
        return true;
    }

    // Reading the text afterwards replaces the copy the field cached.
    private static void Wipe(MenuTextField field)
    {
        field.Text = string.Empty;
        _ = field.Text;
    }

    private void Layout(float ox, float oy)
    {
        for (int i = 0; i < _fields.Length; i++)
        {
            _fields[i].Bounds = GetAccountFieldRect(ox, oy, i);
        }
    }

    private static void DrawButton(SpriteBatch spriteBatch, NineSliceUiSkin skin, RectangleF rect, Vector2? mouse)
    {
        bool hover = mouse.HasValue && rect.Contains(mouse.Value);
        skin.DrawButton(spriteBatch, in rect, hover ? UiPalette.SlotHoverFill : UiPalette.CardFill, hover ? UiPalette.BorderActive : UiPalette.BorderOuter);
    }
}
