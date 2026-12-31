// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;
using static Carbon.Desktop.Hud.Settings.SettingsModalLayout;

namespace Carbon.Desktop.Hud.Settings.Pages;

/// <summary>
/// The Controls page: a click on a row waits for its new key (<see cref="KeyCapture"/>), and Reset gives back the
/// defaults.
/// </summary>
internal sealed class SettingsControlsPage(UiSettingsStore store) : SettingsPageView
{
    private readonly SettingsKeyList _list = new();
    private readonly KeyCapture _capture = new();

    /// <summary>Gets the action waiting for a key.</summary>
    public GameAction? Capturing => _capture.Action;

    public override SettingsPage Id => SettingsPage.Controls;

    public override string HeadingKey => "settings.controls_title";

    public override int FocusCount => KeyBindings.ActionCount + 2;

    public override RectangleF RowRect(int index, float ox, float oy) =>
        index < KeyBindings.ActionCount ? GetControlRowRect(ox, oy, (GameAction)index) : GetControlsResetRect(ox, oy);

    public override void CollectStops(HudFocusTargets targets, float ox, float oy)
    {
        for (int i = 0; i <= KeyBindings.ActionCount; i++)
        {
            targets.Add(this.RowRect(i, ox, oy));
        }
    }

    public override SettingsModalAction Click(Vector2 point, float ox, float oy)
    {
        if (GetControlsResetRect(ox, oy).Contains(point))
        {
            _capture.Cancel();
            store.Settings.Keys.Bindings.Reset();
            store.Take(store.Settings.Keys);
            return SettingsModalAction.SettingChanged;
        }

        for (int i = 0; i < KeyBindings.ActionCount; i++)
        {
            if (GetControlRowRect(ox, oy, (GameAction)i).Contains(point))
            {
                _capture.Begin((GameAction)i);
                break;
            }
        }

        return SettingsModalAction.None;
    }

    /// <summary>
    /// Gives one frame of input to a waiting row; while it returns <see langword="true"/> the frame is the row's. A left
    /// click on Reset, Done or, over a world, the cross is not a key: it stops the wait, so the click acts.
    /// </summary>
    public bool Poll(in KeyboardSnapshot keyboard, in MouseSnapshot mouse, Vector2 pointer, int viewportWidth, int viewportHeight, bool inWorld)
    {
        if (_capture.Action is null)
        {
            return false;
        }

        RectangleF panel = this.Panel(viewportWidth, viewportHeight);
        bool onButton = GetControlsResetRect(panel.X, panel.Y).Contains(pointer) ||
            GetDoneButtonRect(panel.X, panel.Y, panel.Width, SettingsPage.Controls).Contains(pointer) ||
            (inWorld && UiWindowFrame.CloseRect(in panel).Contains(pointer));
        if (mouse.IsButtonPressed(MouseButton.Left) && onButton)
        {
            _capture.Cancel();
            return false;
        }

        if (_capture.Update(in keyboard, in mouse, store.Settings.Keys.Bindings))
        {
            store.Take(store.Settings.Keys);
        }

        return true;
    }

    public override void DrawSkin(in SettingsSkinPass pass, float ox, float oy) =>
        _list.DrawSkin(pass.SpriteBatch, pass.Skin, _capture, ox, oy, pass.Mouse);

    public override void DrawText(SpriteBatch spriteBatch, BitmapFont font, float ox, float oy) =>
        _list.DrawText(spriteBatch, font, _capture, ox, oy, UiPalette.TextOutline);

    public override void Leave() => _capture.Cancel();
}
